using System;
using System.IO;
using System.Text;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace MultiplayerDeck.Network
{
    public partial class LanManager
    {
        private UdpClient discovery;
        private float discoveryDeadline;
        public bool Searching => discovery != null;

        public void DiscoverLobbies() => DiscoverLobbies(DefaultPort);

        public void DiscoverLobbies(int port)
        {
            discovery?.Close();
            DiscoveredLobbies.Clear();
            discovery = new UdpClient(0, AddressFamily.InterNetwork);
            try
            {
                discovery.EnableBroadcast = true;
                discovery.Send(new byte[] { 5 }, 1, new IPEndPoint(IPAddress.Broadcast, port));
                discoveryDeadline = Time.unscaledTime + 2f;
                Status = null;
            }
            catch { discovery.Close(); discovery = null; throw; }
        }

        private void PollDiscovery()
        {
            if (discovery == null) return;
            try
            {
                while (discovery.Available > 0)
                {
                    var sender = new IPEndPoint(IPAddress.Any, 0);
                    var data = discovery.Receive(ref sender);
                    if (data.Length > 1 && data[0] == 6)
                        ParseLobbyAnnounce(data, sender);
                }
                if (Time.unscaledTime < discoveryDeadline) return;
                if (DiscoveredLobbies.Count == 0) Status = Loc.Text("MD_LanDiscovery_NoneFound");
            }
            catch (SocketException ex) { Status = ex.Message; }
            discovery.Close();
            discovery = null;
        }
        private void ParseLobbyAnnounce(byte[] data, IPEndPoint sender)
        {
            try
            {
                MemoryStream ms = new MemoryStream(data, 1, data.Length - 1);
                using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                {
                    ushort nameLen = br.ReadUInt16();
                    string name = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                    byte playerCount = br.ReadByte();
                    byte maxPlayers = br.ReadByte();

                    DiscoveredLobbies.Add(new LanLobbyInfo
                    {
                        Name = name,
                        IpAddress = sender.Address.ToString(),
                        PlayerCount = playerCount,
                        Port = sender.Port
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[LanManager] Failed to parse lobby announce: " + ex.Message);
            }
        }

        private void HandleDiscover(IPEndPoint sender)
        {
            if (!IsHost || !Lobby.Joinable)
            {
                return;
            }

            try
            {
                MemoryStream ms = new MemoryStream();
                byte[] announceData;
                using (BinaryWriter bw = new BinaryWriter(ms, Encoding.UTF8))
                {
                    bw.Write((byte)6); // LobbyAnnounce
                    byte[] nameBytes = Encoding.UTF8.GetBytes(_localPlayerName);
                    bw.Write((ushort)nameBytes.Length);
                    bw.Write(nameBytes);
                    bw.Write((byte)PlayerCount);
                    bw.Write((byte)MaxPlayers);
                    bw.Flush();
                    announceData = ms.ToArray();
                }

                _udpClient.Send(announceData, announceData.Length, sender);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[LanManager] HandleDiscover error: " + ex.Message);
            }
        }
    }
}
