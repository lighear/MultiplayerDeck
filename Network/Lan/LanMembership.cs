using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace MultiplayerDeck.Network
{
    public partial class LanManager
    {
        public void HostLobby(int port, string playerName)
        {
            if (_running)
            {
                Disconnect();
            }

            var socket = new UdpClient(port, AddressFamily.InterNetwork);
            _localPlayerId = 1;
            Status = null;
            _localPlayerName = playerName;
            IsHost = true;
            IsActive = true;

            Lobby = new LanLobby(this);

            _udpClient = socket;
            _udpClient.Client.ReceiveBufferSize = 1024 * 1024;
            _udpClient.EnableBroadcast = true;
            _running = true;

            // Add self
            RemotePlayer selfPlayer = new RemotePlayer(_localPlayerId, _localPlayerName);
            _players[_localPlayerId] = selfPlayer;

            // Setup global state
            TogetherManager.lanLobby = Lobby;
            TogetherManager.currentUser = selfPlayer;
            TogetherManager.players = new List<RemotePlayer> { selfPlayer };

            Debug.Log("[LanManager] Hosting on port " + port + " as '" + playerName + "'");
        }

        public void JoinLobby(string ip, int port, string playerName)
        {
            if (_running)
            {
                Disconnect();
            }

            _localPlayerName = playerName;
            Status = null;
            IsHost = false;

            _udpClient = new UdpClient(0, AddressFamily.InterNetwork); // ephemeral port
            _udpClient.Client.ReceiveBufferSize = 1024 * 1024;
            _udpClient.EnableBroadcast = true;
            _running = true;

            IPEndPoint hostEp = new IPEndPoint(IPAddress.Parse(ip), port);
            _playerEndpoints[1] = hostEp; // host is always ID 1

            joinDeadline = Time.unscaledTime + 30f;
            retryAt = Time.unscaledTime + 1f;
            // Send connect request
            SendConnectRequest();

            Debug.Log("[LanManager] Connecting to " + ip + ":" + port + " as '" + playerName + "'");
        }

        private void SendConnectRequest()
        {
            MemoryStream ms = new MemoryStream();
            byte[] sendData;
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.UTF8))
            {
                bw.Write((byte)1); // MessageType.Connect
                byte[] nameBytes = Encoding.UTF8.GetBytes(_localPlayerName);
                bw.Write((ushort)nameBytes.Length);
                bw.Write(nameBytes);
                bw.Flush();
                sendData = ms.ToArray();
            }

            IPEndPoint hostEp;
            if (_playerEndpoints.TryGetValue(1, out hostEp))
            {
                try
                {
                    _udpClient.Send(sendData, sendData.Length, hostEp);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[LanManager] Failed to send connect: " + ex.Message);
                }
            }
        }

        internal void LeaveRoom()
        {
            if (!IsHost || Lobby == null || !Lobby.Joinable || _playerEndpoints.Count == 0) { Disconnect(); return; }
            // Keep the elected peer's existing UDP socket. The other peers already
            // have working endpoints on this LAN and retain their player IDs.
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((byte)9);
                writer.Write(_playerEndpoints.Keys.Min());
                writer.Write((byte)_playerEndpoints.Count);
                foreach (var peer in _playerEndpoints)
                {
                    writer.Write(peer.Key);
                    writer.Write(_players[peer.Key].userName);
                    writer.Write(peer.Value.Address.GetAddressBytes());
                    writer.Write((ushort)peer.Value.Port);
                }
                var handoff = stream.ToArray();
                SendRaw(handoff);
                SendRaw(handoff); // Duplicate handoffs from the former host are ignored.
            }
            Disconnect(true);
        }

        private void AcceptHandoff(byte[] data)
        {
            using (var reader = new BinaryReader(new MemoryStream(data, 1, data.Length - 1)))
            {
                ulong successor = reader.ReadUInt64();
                int count = reader.ReadByte();
                if (count < 1 || count >= MaxPlayers) return;
                var endpoints = new Dictionary<ulong, IPEndPoint>();
                var roster = new Dictionary<ulong, RemotePlayer>();
                for (int i = 0; i < count; i++)
                {
                    ulong id = reader.ReadUInt64();
                    string name = reader.ReadString();
                    var address = new IPAddress(reader.ReadBytes(4));
                    endpoints.Add(id, new IPEndPoint(address, reader.ReadUInt16()));
                    roster.Add(id == successor ? 1 : id, new RemotePlayer(id == successor ? 1 : id, name));
                }
                if (!endpoints.ContainsKey(_localPlayerId) || !endpoints.ContainsKey(successor)) return;
                IsHost = successor == _localPlayerId;
                _nextPlayerId = checked((int)endpoints.Keys.Max() + 1);
                _players = roster;
                _playerEndpoints.Clear();
                if (IsHost)
                {
                    _localPlayerId = 1;
                    foreach (var peer in endpoints.Where(p => p.Key != successor)) _playerEndpoints.Add(peer.Key, peer.Value);
                }
                else _playerEndpoints.Add(1, endpoints[successor]);
                _packetQueue.Clear();
                _pendingFragments.Clear();
                TogetherManager.lanLobby = Lobby = new LanLobby(this);
                TogetherManager.currentUser = _players[_localPlayerId];
                TogetherManager.players = GetPlayers();
                VoteManager.Instance.AbortAllVotes();
                VoteManager.Instance.SyncPlayersWithLobby();
            }
        }

        public void Disconnect() => Disconnect(false);

        private void Disconnect(bool handedOff)
        {
            if (!_running)
            {
                return;
            }

            // Send leave notification if client
            if (!IsHost && IsActive)
            {
                try
                {
                    MemoryStream ms = new MemoryStream();
                    byte[] leaveData;
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write((byte)4); // MessageType.PlayerLeft
                        bw.Write(_localPlayerId);
                        bw.Flush();
                        leaveData = ms.ToArray();
                    }
                    IPEndPoint hostEp;
                    if (_playerEndpoints.TryGetValue(1, out hostEp))
                    {
                        _udpClient.Send(leaveData, leaveData.Length, hostEp);
                    }
                }
                catch
                {
                    // best effort
                }
            }

            // Send leave notifications to all clients if host
            if (IsHost && IsActive && !handedOff)
            {
                try
                {
                    MemoryStream ms = new MemoryStream();
                    byte[] leaveData;
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write((byte)4); // PlayerLeft
                        bw.Write(_localPlayerId);
                        bw.Flush();
                        leaveData = ms.ToArray();
                    }
                    foreach (KeyValuePair<ulong, IPEndPoint> kvp in _playerEndpoints)
                    {
                        if (kvp.Key != _localPlayerId)
                        {
                            try { _udpClient.Send(leaveData, leaveData.Length, kvp.Value); }
                            catch { }
                        }
                    }
                }
                catch
                {
                    // best effort
                }
            }

            _running = false;

            // Close socket
            try
            {
                _udpClient?.Close();
            }
            catch { }
            _udpClient = null;

            // Clean up
            _pendingFragments.Clear();
            _players.Clear();
            _playerEndpoints.Clear();
            _packetQueue.Clear();
            IsActive = false;
            IsHost = false;

            // Cleanup global state
            if (Lobby != null && TogetherManager.lanLobby == Lobby)
            {
                TogetherManager.lanLobby = null;
                MultiLucySkelController.CleanupAllRemotePlayers();
                TogetherManager.players.Clear();
                TogetherManager.currentUser = null;
                VoteManager.Instance.AbortAllVotes();
            }

            Lobby = null;
            Debug.Log("[LanManager] Disconnected");
        }

        private void HandleConnect(byte[] data, IPEndPoint sender)
        {
            if (!IsHost)
            {
                return;
            }

            var known = _playerEndpoints.FirstOrDefault(pair => pair.Value.Equals(sender));
            if (known.Key == 0 && !Lobby.Joinable)
            {
                _udpClient.Send(new byte[] { 8 }, 1, sender);
                return;
            }
            if (known.Key == 0 && PlayerCount >= MaxPlayers)
            {
                Debug.LogWarning("[LanManager] Connection rejected: lobby full");
                return;
            }

            try
            {
                MemoryStream ms = new MemoryStream(data, 1, data.Length - 1);
                string playerName;
                using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                {
                    ushort nameLen = br.ReadUInt16();
                    playerName = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                }

                ulong newId = known.Key != 0 ? known.Key : (ulong)_nextPlayerId++;

                _playerEndpoints[newId] = sender;
                RemotePlayer newPlayer = new RemotePlayer(newId, playerName);
                _players[newId] = newPlayer;

                // Send Welcome to new client
                MemoryStream welcomeMs = new MemoryStream();
                byte[] welcomeData;
                using (BinaryWriter welcomeBw = new BinaryWriter(welcomeMs, Encoding.UTF8))
                {
                    welcomeBw.Write((byte)2); // Welcome
                    welcomeBw.Write(newId);
                    byte[] hostNameBytes = Encoding.UTF8.GetBytes(_localPlayerName);
                    welcomeBw.Write((ushort)hostNameBytes.Length);
                    welcomeBw.Write(hostNameBytes);

                    // Write existing players (excluding the new player)
                    int otherCount = _players.Count - 1;
                    welcomeBw.Write((byte)otherCount);
                    foreach (KeyValuePair<ulong, RemotePlayer> kvp in _players)
                    {
                        if (kvp.Key != newId)
                        {
                            welcomeBw.Write(kvp.Key);
                            byte[] pNameBytes = Encoding.UTF8.GetBytes(kvp.Value.userName);
                            welcomeBw.Write((ushort)pNameBytes.Length);
                            welcomeBw.Write(pNameBytes);
                        }
                    }
                    welcomeBw.Flush();
                    welcomeData = welcomeMs.ToArray();
                }
                _udpClient.Send(welcomeData, welcomeData.Length, sender);

                if (known.Key != 0) return;
                // Broadcast PlayerJoined to all other clients
                MemoryStream joinMs = new MemoryStream();
                byte[] joinData;
                using (BinaryWriter joinBw = new BinaryWriter(joinMs, Encoding.UTF8))
                {
                    joinBw.Write((byte)3); // PlayerJoined
                    joinBw.Write(newId);
                    byte[] pNameBytes = Encoding.UTF8.GetBytes(playerName);
                    joinBw.Write((ushort)pNameBytes.Length);
                    joinBw.Write(pNameBytes);
                    joinBw.Flush();
                    joinData = joinMs.ToArray();
                }
                foreach (KeyValuePair<ulong, IPEndPoint> kvp in _playerEndpoints)
                {
                    if (kvp.Key != _localPlayerId && kvp.Key != newId)
                    {
                        try
                        {
                            _udpClient.Send(joinData, joinData.Length, kvp.Value);
                        }
                        catch { }
                    }
                }

                // Update global player list
                TogetherManager.players = GetPlayers();
                VoteManager.Instance.SyncPlayersWithLobby();

                Debug.Log("[LanManager] Player joined: '" + playerName + "' (ID: " + newId + ")");
            }
            catch (Exception ex)
            {
                Debug.LogError("[LanManager] HandleConnect error: " + ex.Message);
            }
        }

        private void HandleWelcome(byte[] data, IPEndPoint hostEp)
        {
            try
            {
                MemoryStream ms = new MemoryStream(data, 1, data.Length - 1);
                using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                {
                    _localPlayerId = br.ReadUInt64();
                    ushort hostNameLen = br.ReadUInt16();
                    string hostName = Encoding.UTF8.GetString(br.ReadBytes(hostNameLen));

                    byte otherCount = br.ReadByte();

                    // Add host
                    RemotePlayer hostPlayer = new RemotePlayer(1, hostName);
                    _players[1] = hostPlayer;

                    // Add myself
                    RemotePlayer selfPlayer = new RemotePlayer(_localPlayerId, _localPlayerName);
                    _players[_localPlayerId] = selfPlayer;

                    // Add other existing players
                    for (int i = 0; i < otherCount; i++)
                    {
                        ulong pid = br.ReadUInt64();
                        ushort nLen = br.ReadUInt16();
                        string pname = Encoding.UTF8.GetString(br.ReadBytes(nLen));

                        if (pid != _localPlayerId && pid != 1)
                        {
                            _players[pid] = new RemotePlayer(pid, pname);
                            // Also store endpoint for potential direct communication
                            _playerEndpoints[pid] = hostEp; // relay via host
                        }
                    }
                }

                IsActive = true;
                Lobby = new LanLobby(this);

                // Setup global state
                TogetherManager.lanLobby = Lobby;
                TogetherManager.currentUser = _players[_localPlayerId];
                TogetherManager.players = GetPlayers();
                VoteManager.Instance.SyncPlayersWithLobby();

                Debug.Log("[LanManager] Connected! My ID: " + _localPlayerId + ", Players: " + _players.Count);
            }
            catch (Exception ex)
            {
                Debug.LogError("[LanManager] HandleWelcome error: " + ex.Message);
            }
        }

        private void HandlePlayerJoined(byte[] data)
        {
            try
            {
                MemoryStream ms = new MemoryStream(data, 1, data.Length - 1);
                ulong id;
                string name;
                using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                {
                    id = br.ReadUInt64();
                    ushort nameLen = br.ReadUInt16();
                    name = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                }

                _players[id] = new RemotePlayer(id, name);
                TogetherManager.players = GetPlayers();
                VoteManager.Instance.SyncPlayersWithLobby();

                Debug.Log("[LanManager] Remote player joined: '" + name + "'");
            }
            catch (Exception ex)
            {
                Debug.LogError("[LanManager] HandlePlayerJoined error: " + ex.Message);
            }
        }

        private void HandlePlayerLeft(byte[] data)
        {
            if (data.Length < 9)
            {
                return;
            }

            ulong id = BitConverter.ToUInt64(data, 1);

            if (!IsHost && id == 1) { RoomPresence.Closed(Loc.Text("MD_LanMembership_ClosedLan")); Disconnect(); Status = Loc.Text("MD_LanMembership_Closed"); return; }
            if (_players.ContainsKey(id))
            {
                string name = _players[id].userName;
                RoomPresence.Left(id, name);
                Debug.Log("[LanManager] Player left: '" + name + "' (ID: " + id + ")");

                if (IsHost) SendRaw(data);
                MultiLucySkelController.CleanupRemotePlayer(id);
                _players.Remove(id);
                _playerEndpoints.Remove(id);
                TogetherManager.players = GetPlayers();
                VoteManager.Instance.SyncPlayersWithLobby();
            }
        }
    }
}
