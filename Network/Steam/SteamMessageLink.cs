using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace MultiplayerDeck.Network
{
    // One instance per physical host/peer link. Both ends may initiate. Welcome
    // echoes the sender's nonce so a delayed Ready from a previous room visit cannot open the link.
    internal sealed class SteamMessageLink
    {
        private enum Kind : byte { Hello = 1, Welcome, Ready, Ping, Pong, Data }
        private const byte Version = 1;
        private const int Header = 26, Chunk = 240 * 1024, MaxFrame = 4 * 1024 * 1024;
        private readonly ulong room, user, nonce = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);
        private readonly Func<ulong, byte[], bool, EResult> send;
        private readonly Queue<byte[]> pending = new Queue<byte[]>();
        private ulong remote;
        private bool ready, overflow;
        private int queuedBytes, sendOffset, receiveOffset;
        private byte[] assembling;
        private float nextControl, nextDiagnostic, nextFlush, receivedAt, started, rtt = -1;
        private EResult lastError;
        private string phase = "Hello";

        internal SteamMessageLink(ulong room, ulong user, Func<ulong, byte[], bool, EResult> send, float now)
        {
            this.room = room;
            this.user = user;
            this.send = send;
            started = receivedAt = now;
            nextDiagnostic = now + 6;
            Log("opening");
        }

        private void Log(string detail) => Debug.Log("[SteamMessages] room=" + room + " peer=" + user + " " + detail);

        internal void Queue(byte[] frame)
        {
            if (overflow) return;
            if (frame.Length > MaxFrame || pending.Count >= 8192 || queuedBytes + frame.Length > 16 * 1024 * 1024)
            {
                // Stop this link in order. Other members can still receive their broadcasts.
                overflow = true;
                Log("outbound limit exceeded, queuedBytes=" + queuedBytes + " frame=" + frame.Length + " rejoin required");
                pending.Clear();
                queuedBytes = 0;
                return;
            }
            pending.Enqueue(frame);
            queuedBytes += frame.Length;
        }

        private byte[] Envelope(Kind kind, int extra)
        {
            var bytes = new byte[Header + extra];
            bytes[0] = Version;
            bytes[1] = (byte)kind;
            Write(bytes, 2, room);
            Write(bytes, 10, nonce);
            Write(bytes, 18, kind == Kind.Hello ? 0 : remote);
            return bytes;
        }

        private static void Write(byte[] bytes, int at, ulong value) =>
            Buffer.BlockCopy(BitConverter.GetBytes(value), 0, bytes, at, 8);

        private bool Send(byte[] bytes, bool control)
        {
            var result = send(user, bytes, control);
            if (result != EResult.k_EResultOK && result != lastError) Log("send=" + result + " phase=" + phase);
            lastError = result;
            return result == EResult.k_EResultOK;
        }

        private bool Control(Kind kind, int probe = 0)
        {
            var frame = Envelope(kind, sizeof(int));
            Buffer.BlockCopy(BitConverter.GetBytes(probe), 0, frame, Header, 4);
            return Send(frame, true);
        }

        internal void Tick(float now, Func<ulong, string> state)
        {
            if (overflow) return;
            if (now >= nextControl)
            {
                nextControl = now + (ready ? 2 : 3);
                if (!ready || now - receivedAt >= 10) Control(Kind.Hello);
                if (ready) Control(Kind.Ping, Environment.TickCount);
            }
            if (now >= nextDiagnostic)
            {
                Log("phase=" + phase + " state=" + state(user) + " rttMs=" + (int)rtt +
                    " lastRxSec=" + (int)(now - receivedAt) + " queuedBytes=" + queuedBytes + " send=" + lastError);
                nextDiagnostic = now + (ready && now - receivedAt < 10 ? 30 : 6);
            }
            Flush(now);
        }

        internal void Flush(float now)
        {
            if (overflow || !ready || now < nextFlush) return;
            for (int sent = 0; sent < 64 && pending.Count > 0; sent++)
            {
                var data = pending.Peek();
                int size = Math.Min(Chunk, data.Length - sendOffset);
                var frame = Envelope(Kind.Data, 8 + size);
                Buffer.BlockCopy(BitConverter.GetBytes(data.Length), 0, frame, Header, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(sendOffset), 0, frame, Header + 4, 4);
                Buffer.BlockCopy(data, sendOffset, frame, Header + 8, size);
                if (!Send(frame, false)) { nextFlush = now + .1f; return; }
                sendOffset += size;
                if (sendOffset == data.Length)
                {
                    queuedBytes -= pending.Dequeue().Length;
                    sendOffset = 0;
                }
            }
        }

        internal byte[] Receive(byte[] bytes, float now)
        {
            if (overflow || bytes == null || bytes.Length < Header + 4 || BitConverter.ToUInt64(bytes, 2) != room) return null;
            if (bytes[0] != Version)
            {
                if (phase != "version mismatch") Log("incompatible protocol " + bytes[0]);
                phase = "version mismatch";
                return null;
            }
            var kind = (Kind)bytes[1];
            ulong source = BitConverter.ToUInt64(bytes, 10), target = BitConverter.ToUInt64(bytes, 18);
            if (source == 0 || (kind != Kind.Hello && target != nonce) ||
                (kind != Kind.Data && bytes.Length != Header + 4)) return null;
            if (kind == Kind.Hello || kind == Kind.Welcome)
            {
                if (remote != source)
                {
                    if (remote != 0) Log("remote session changed");
                    remote = source;
                    ready = false;
                    assembling = null;
                    receiveOffset = sendOffset = 0;
                    phase = "Welcome";
                }
                receivedAt = now;
                if (kind == Kind.Hello) Control(Kind.Welcome);
                else if (Control(Kind.Ready)) Established(now);
                return null;
            }
            if (source != remote) return null;
            receivedAt = now;
            if (kind == Kind.Ready) { Established(now); return null; }
            // An addressed frame also proves the peer saw our Welcome. This covers
            // a reconnect between Ready and the first application packet.
            if (!ready && (kind == Kind.Ping || kind == Kind.Data)) Established(now);
            if (!ready) return null;
            int value = BitConverter.ToInt32(bytes, Header);
            if (kind == Kind.Ping) Control(Kind.Pong, value);
            else if (kind == Kind.Pong)
            {
                int elapsed = unchecked(Environment.TickCount - value);
                if (elapsed >= 0 && elapsed <= 60000) rtt = elapsed;
            }
            else if (kind == Kind.Data && bytes.Length > Header + 8 && value > 0 && value <= MaxFrame)
            {
                int offset = BitConverter.ToInt32(bytes, Header + 4);
                int count = bytes.Length - Header - 8;
                if (offset < 0 || offset >= value || count != Math.Min(Chunk, value - offset)) return null;
                if (offset == 0) { assembling = new byte[value]; receiveOffset = 0; }
                if (assembling == null || assembling.Length != value || offset != receiveOffset) return null;
                Buffer.BlockCopy(bytes, Header + 8, assembling, offset, count);
                receiveOffset += count;
                if (receiveOffset == value)
                {
                    var complete = assembling;
                    assembling = null;
                    return complete;
                }
            }
            return null;
        }

        private void Established(float now)
        {
            if (ready) return;
            ready = true;
            phase = "Ready";
            Log("Ready after " + (int)((now - started) * 1000) + "ms");
        }
    }
}
