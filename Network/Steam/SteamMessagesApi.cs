using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace MultiplayerDeck.Network
{
    // The game ships an older Steamworks.NET binding. Ask the running Steam client
    // for the versioned interface without replacing the game's native libraries.
    internal sealed class SteamMessagesApi
    {
        internal const int Channel = 0x4d44;
        internal const int MaxMessage = 512 * 1024;
        private readonly IntPtr api;
        private readonly SendMessage send;
        private readonly ReceiveMessages receive;
        private readonly Session accept;
        private readonly CloseChannel close;
        private readonly SessionInfo info;
        private readonly Dictionary<ulong, float> restartAfter = new Dictionary<ulong, float>();

        [StructLayout(LayoutKind.Explicit, Size = 136)]
        private struct Identity
        {
            [FieldOffset(0)] public int Type;
            [FieldOffset(4)] public int Size;
            [FieldOffset(8)] public ulong User;
            public Identity(ulong user) : this() { Type = 16; Size = 8; User = user; }
        }

        // Prefix of SteamNetworkingMessage_t on the game's Windows x64 ABI.
        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            public IntPtr Data;
            public int Size;
            public uint Connection;
            public Identity Peer;
            public long ConnectionUserData, ReceivedAt, Number;
            public IntPtr FreeData, Release;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate EResult SendMessage(IntPtr self, ref Identity peer, [In] byte[] data, uint size, int flags, int channel);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int ReceiveMessages(IntPtr self, int channel, out IntPtr message, int maximum);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool Session(IntPtr self, ref Identity peer);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool CloseChannel(IntPtr self, ref Identity peer, int channel);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SessionInfo(IntPtr self, ref Identity peer, ref ConnectionInfo connectionInfo, IntPtr status);
        // SteamNetConnectionInfo_t (Windows x64). The SDK reserves the tail for future fields.
        [StructLayout(LayoutKind.Explicit, Size = 696)]
        private struct ConnectionInfo
        {
            [FieldOffset(172)] public uint RelayPop;
            [FieldOffset(180)] public int EndReason;
        }
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void ReleaseMessage(IntPtr message);

        internal SteamMessagesApi()
        {
            if (IntPtr.Size != 8) throw new PlatformNotSupportedException("SteamNetworkingMessages requires the 64-bit game");
            api = SteamClient.GetISteamGenericInterface(SteamAPI.GetHSteamUser(), SteamAPI.GetHSteamPipe(), "SteamNetworkingMessages002");
            if (api == IntPtr.Zero) throw new NotSupportedException("Steam client did not expose SteamNetworkingMessages002");
            var table = Marshal.ReadIntPtr(api);
            send = Bind<SendMessage>(table, 0);
            receive = Bind<ReceiveMessages>(table, 1);
            accept = Bind<Session>(table, 2);
            close = Bind<CloseChannel>(table, 4);
            info = Bind<SessionInfo>(table, 5);
        }

        private static T Bind<T>(IntPtr table, int slot) where T : class =>
            (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, IntPtr.Size * slot), typeof(T));

        internal EResult Send(ulong user, byte[] bytes, bool control)
        {
            var peer = new Identity(user);
            // Query the failure before AutoRestartBrokenSession resets its diagnostic state.
            int flags = control ? 9 : 8;
            var result = send(api, ref peer, bytes, (uint)bytes.Length, flags, Channel);
            if (result != EResult.k_EResultNoConnection && result != EResult.k_EResultConnectFailed) return result;
            float now = Time.realtimeSinceStartup;
            if (restartAfter.TryGetValue(user, out float deadline) && now < deadline) return result;
            restartAfter[user] = now + 1;
            string failedState = State(user);
            var retry = send(api, ref peer, bytes, (uint)bytes.Length, flags | 32, Channel);
            Debug.LogWarning("[SteamMessages] restarting peer=" + user + " cause=" + result +
                " state=" + failedState + " retry=" + retry);
            return retry;
        }

        internal void Accept(ulong user) { var peer = new Identity(user); accept(api, ref peer); }
        internal void Close(ulong user)
        {
            var peer = new Identity(user);
            close(api, ref peer, Channel);
            restartAfter.Remove(user);
        }
        internal string State(ulong user)
        {
            var peer = new Identity(user);
            var details = new ConnectionInfo();
            int state = info(api, ref peer, ref details, IntPtr.Zero);
            return state + " endReason=" + details.EndReason + " relayPOP=" + details.RelayPop;
        }

        internal bool Receive(out ulong user, out byte[] bytes)
        {
            user = 0;
            bytes = null;
            if (receive(api, Channel, out var pointer, 1) <= 0) return false;
            var message = Marshal.PtrToStructure<Message>(pointer);
            try
            {
                if (message.Peer.Type == 16 && message.Peer.Size == 8 && message.Size > 0 && message.Size <= MaxMessage)
                {
                    user = message.Peer.User;
                    bytes = new byte[message.Size];
                    Marshal.Copy(message.Data, bytes, 0, message.Size);
                }
            }
            finally { Marshal.GetDelegateForFunctionPointer<ReleaseMessage>(message.Release)(pointer); }
            return true;
        }
    }
}
