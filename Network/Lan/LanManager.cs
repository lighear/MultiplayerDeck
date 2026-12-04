using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Steamworks;
using UnityEngine;

namespace MultiplayerDeck.Network
{
    public partial class LanManager : ILobbyService
    {
        public const int DefaultPort = 24567;
        public const int MaxPlayers = 4;
        private const int MaxUdpPayload = 50000; // large payload for LAN (fits most maps in single packet)
        private const float FragmentTimeout = 10f; // seconds before stale fragments are cleaned

        private UdpClient _udpClient;
        private float joinDeadline, retryAt;
        public bool Connecting => _running && !IsActive && !IsHost;
        public string Status { get; private set; }
        public int Port => (_udpClient?.Client.LocalEndPoint as IPEndPoint)?.Port ?? DefaultPort;
        private bool _running;
        private Queue<Packet> _packetQueue = new Queue<Packet>();

        // Fragmentation
        private static int _nextFragmentGroupId = 1;
        private Dictionary<ulong, Dictionary<int, PendingFragment>> _pendingFragments = new Dictionary<ulong, Dictionary<int, PendingFragment>>();
        private float _lastFragmentCleanupTime;

        private class PendingFragment
        {
            public int TotalFragments;
            public int ReceivedCount;
            public byte[][] Fragments;
            public float LastReceivedTime;
        }

        // Player management
        private Dictionary<ulong, IPEndPoint> _playerEndpoints = new Dictionary<ulong, IPEndPoint>();
        private Dictionary<ulong, RemotePlayer> _players = new Dictionary<ulong, RemotePlayer>();
        private ulong _localPlayerId;
        private string _localPlayerName;
        private int _nextPlayerId = 2; // 1 = host, 2+ = clients

        // State
        public bool IsHost { get; private set; }
        public bool IsActive { get; set; }
        public bool IsConnected
        {
            get { return _running && IsActive; }
        }

        // Lobby
        public LanLobby Lobby { get; private set; }

        // Discovery results
        public List<LanLobbyInfo> DiscoveredLobbies = new List<LanLobbyInfo>();

        // Public properties
        public ulong LocalPlayerId
        {
            get { return _localPlayerId; }
        }

        public string LocalPlayerName
        {
            get { return _localPlayerName; }
        }

        public int PlayerCount
        {
            get { return _players.Count; }
        }

        public List<RemotePlayer> GetPlayers()
        {
            return new List<RemotePlayer>(_players.Values);
        }

        public RemotePlayer GetPlayer(ulong id)
        {
            RemotePlayer player;
            if (_players.TryGetValue(id, out player))
            {
                return player;
            }
            return null;
        }

        // ==================== Transport API ====================

        public void GetPacket(Packet packet)
        {
            CleanupStaleFragments();

            if (_packetQueue.Count > 0)
            {
                Packet p = _packetQueue.Dequeue();
                packet.Set(p.GetPlayer(), p.GetData());
            }
            else
            {
                packet.Clear();
            }
        }

        public void SendPacket(byte[] data)
        {
            if (!_running)
            {
                return;
            }

            byte[] wrapped = WrapDataPacket(_localPlayerId, data);

            // Fragment large packets to avoid UDP MTU issues
            if (wrapped.Length > MaxUdpPayload)
            {
                SendFragmented(wrapped);
                return;
            }

            SendRaw(wrapped);
        }

        private void SendRaw(byte[] data)
        {
            if (IsHost)
            {
                foreach (KeyValuePair<ulong, IPEndPoint> kvp in _playerEndpoints)
                {
                    if (kvp.Key != _localPlayerId)
                    {
                        try { _udpClient.Send(data, data.Length, kvp.Value); }
                        catch (Exception ex) { Debug.LogError("[LanManager] Send error to " + kvp.Key + ": " + ex.Message); }
                    }
                }
            }
            else
            {
                IPEndPoint hostEp;
                if (_playerEndpoints.TryGetValue(1, out hostEp))
                {
                    try { _udpClient.Send(data, data.Length, hostEp); }
                    catch (Exception ex) { Debug.LogError("[LanManager] Send error: " + ex.Message); }
                }
            }
        }

        private void SendFragmented(byte[] data)
        {
            int groupId = Interlocked.Increment(ref _nextFragmentGroupId);
            int totalFragments = (data.Length + MaxUdpPayload - 1) / MaxUdpPayload;

            for (int i = 0; i < totalFragments; i++)
            {
                int offset = i * MaxUdpPayload;
                int chunkSize = Math.Min(MaxUdpPayload, data.Length - offset);

                // Fragment header: [type=7][senderId:8][groupId:4][totalFrags:4][fragIndex:4][chunkData...]
                byte[] fragment = new byte[1 + 8 + 4 + 4 + 4 + chunkSize];
                fragment[0] = 7; // MessageType.Fragment
                Buffer.BlockCopy(BitConverter.GetBytes(_localPlayerId), 0, fragment, 1, 8);
                Buffer.BlockCopy(BitConverter.GetBytes(groupId), 0, fragment, 9, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(totalFragments), 0, fragment, 13, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(i), 0, fragment, 17, 4);
                Buffer.BlockCopy(data, offset, fragment, 21, chunkSize);

                SendRaw(fragment);
            }
        }

        private static byte[] WrapDataPacket(ulong senderId, byte[] data)
        {
            byte[] wrapped = new byte[1 + 8 + data.Length];
            wrapped[0] = 0; // MessageType.Data
            byte[] idBytes = BitConverter.GetBytes(senderId);
            Buffer.BlockCopy(idBytes, 0, wrapped, 1, 8);
            Buffer.BlockCopy(data, 0, wrapped, 9, data.Length);
            return wrapped;
        }

        // ==================== Receive Loop ====================

        public void Pump()
        {
            PollDiscovery();
            for (int i = 0; i < 128 && _running && _udpClient.Available > 0; i++)
            {
                try
                {
                    IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _udpClient.Receive(ref ep);

                    if (data == null || data.Length == 0)
                    {
                        continue;
                    }

                    byte msgType = data[0];

                    if (!IsHost && (!_playerEndpoints.TryGetValue(1, out var host) || !host.Equals(ep))) continue;
                    if (IsHost && msgType != 1 && msgType != 5 && (data.Length < 9 || !_playerEndpoints.TryGetValue(BitConverter.ToUInt64(data, 1), out var peer) || !peer.Equals(ep))) continue;
                    switch (msgType)
                    {
                        case 0: // Data
                            HandleDataPacket(data, ep);
                            break;
                        case 1: // Connect (host receives)
                            HandleConnect(data, ep);
                            break;
                        case 2: // Welcome (client receives)
                            if (Connecting) HandleWelcome(data, ep);
                            break;
                        case 3: // PlayerJoined
                            if (!IsHost) HandlePlayerJoined(data);
                            break;
                        case 4: // PlayerLeft
                            HandlePlayerLeft(data);
                            break;
                        case 5: // Discover (host receives)
                            HandleDiscover(ep);
                            break;
                        case 7: // Fragment
                            HandleFragment(data, ep);
                            break;
                        case 8: // Join refused by a running room
                            if (Connecting) { Disconnect(); Status = Loc.Text("MD_LanManager_Started"); }
                            break;
                        case 9: // Graceful host departure during preparation
                            if (!IsHost && IsActive && !RoomDeparture.Started) AcceptHandoff(data);
                            break;
                        // 6 = LobbyAnnounce, handled by DiscoverLobbies
                    }
                }
                catch (SocketException)
                {
                    if (_running)
                    {
                        Debug.LogWarning("[LanManager] Socket error in receive loop");
                    }
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (_running)
                    {
                        Debug.LogError("[LanManager] Receive error: " + ex.Message);
                    }
                }
            }
            if (Connecting && Time.unscaledTime > joinDeadline)
            {
                Disconnect();
                Status = Loc.Text("MD_LanManager_Timeout");
            }
            if (Connecting && Time.unscaledTime >= retryAt)
            {
                retryAt = Time.unscaledTime + 1f;
                SendConnectRequest();
            }
        }

        private void HandleFragment(byte[] data, IPEndPoint sender)
        {
            if (data.Length < 21) return;
            // Fragment format: [7][senderId:8][groupId:4][totalFrags:4][fragIndex:4][chunkData...]

            ulong senderId = BitConverter.ToUInt64(data, 1);
            int groupId = BitConverter.ToInt32(data, 9);
            int totalFrags = BitConverter.ToInt32(data, 13);
            int fragIndex = BitConverter.ToInt32(data, 17);

            if (fragIndex < 0 || fragIndex >= totalFrags || totalFrags > 256) return;

            int chunkSize = data.Length - 21;
            byte[] chunk = new byte[chunkSize];
            Buffer.BlockCopy(data, 21, chunk, 0, chunkSize);

            if (!_pendingFragments.ContainsKey(senderId))
                _pendingFragments[senderId] = new Dictionary<int, PendingFragment>();

            var senderFrags = _pendingFragments[senderId];

            PendingFragment pending;
            if (!senderFrags.TryGetValue(groupId, out pending))
            {
                pending = new PendingFragment
                {
                    TotalFragments = totalFrags,
                    ReceivedCount = 0,
                    Fragments = new byte[totalFrags][],
                    LastReceivedTime = Time.time
                };
                senderFrags[groupId] = pending;
            }

            if (pending.TotalFragments != totalFrags) return; // mismatch
            pending.LastReceivedTime = Time.time;

            if (pending.Fragments[fragIndex] != null) return; // duplicate

            if (IsHost)
                foreach (var peer in _playerEndpoints.Where(p => p.Key != senderId && p.Key != _localPlayerId))
                    _udpClient.Send(data, data.Length, peer.Value);
            pending.Fragments[fragIndex] = chunk;
            pending.ReceivedCount++;

            // Check if all fragments received
            if (pending.ReceivedCount == totalFrags)
            {
                // Reassemble
                int totalSize = 0;
                for (int i = 0; i < totalFrags; i++)
                    totalSize += pending.Fragments[i].Length;

                byte[] reassembled = new byte[totalSize];
                int pos = 0;
                for (int i = 0; i < totalFrags; i++)
                {
                    Buffer.BlockCopy(pending.Fragments[i], 0, reassembled, pos, pending.Fragments[i].Length);
                    pos += pending.Fragments[i].Length;
                }

                senderFrags.Remove(groupId);

                // Process the reassembled data (same as HandleDataPacket)
                if (reassembled.Length >= 9 && reassembled[0] == 0)
                {
                    ulong originalSender = BitConverter.ToUInt64(reassembled, 1);
                    byte[] gameData = new byte[reassembled.Length - 9];
                    Buffer.BlockCopy(reassembled, 9, gameData, 0, gameData.Length);

                    RemotePlayer player;
                    if (!_players.TryGetValue(originalSender, out player))
                        player = new RemotePlayer(originalSender, "Player" + originalSender);

                    _packetQueue.Enqueue(new Packet(player, gameData));
                }
            }
        }

        private void CleanupStaleFragments()
        {
            float now = Time.time;
            if (now - _lastFragmentCleanupTime < 5f) return;
            _lastFragmentCleanupTime = now;

            List<ulong> emptySenders = new List<ulong>();
            foreach (var senderKvp in _pendingFragments)
            {
                List<int> staleGroups = new List<int>();
                foreach (var fragKvp in senderKvp.Value)
                {
                    if (now - fragKvp.Value.LastReceivedTime > FragmentTimeout)
                        staleGroups.Add(fragKvp.Key);
                }
                foreach (int gid in staleGroups)
                    senderKvp.Value.Remove(gid);
                if (senderKvp.Value.Count == 0)
                    emptySenders.Add(senderKvp.Key);
            }
            foreach (ulong sid in emptySenders)
                _pendingFragments.Remove(sid);
        }

        private void HandleDataPacket(byte[] data, IPEndPoint sender)
        {
            if (data.Length < 9)
            {
                return;
            }

            ulong senderId = BitConverter.ToUInt64(data, 1);
            byte[] gameData = new byte[data.Length - 9];
            Buffer.BlockCopy(data, 9, gameData, 0, gameData.Length);

            if (IsHost)
            {
                // Relay to all OTHER clients
                foreach (KeyValuePair<ulong, IPEndPoint> kvp in _playerEndpoints)
                {
                    if (kvp.Key != _localPlayerId && kvp.Key != senderId)
                    {
                        try
                        {
                            _udpClient.Send(data, data.Length, kvp.Value);
                        }
                        catch { }
                    }
                }
            }

            // Enqueue for local processing
            RemotePlayer player;
            if (!_players.TryGetValue(senderId, out player))
            {
                // Unknown sender - create a temporary player entry
                player = new RemotePlayer(senderId, "Player" + senderId);
            }

            _packetQueue.Enqueue(new Packet(player, gameData));
        }
    }
}
