using System;
using System.Collections.Generic;
using System.Linq;
using Steamworks;
using UnityEngine;

namespace MultiplayerDeck.Network
{
    public class SteamIntegration : ILobbyService
    {
        private const int HeaderSize = sizeof(ulong) * 2;
        private static readonly int combatRequestId = MessageHash.Compute(typeof(Messages.EnemyCombatRequest).FullName);
        private readonly Dictionary<ulong, SteamMessageLink> links = new Dictionary<ulong, SteamMessageLink>();
        private SteamMessagesApi api;
        private ulong room, owner;
        private float nextInit, nextAccept;
        private int remainingReads;

        public static RemotePlayer GetPlayer(CSteamID steamID) => TogetherManager.players.FirstOrDefault(p => p.IsUser(steamID));
        public RemotePlayer MakeCurrentUser() => new RemotePlayer(SteamUser.GetSteamID());
        internal const string LobbyModKey = "MD_mod";
        internal const string LobbyModValue = "MultiplayerDeck";
        private CallResult<LobbyCreated_t> createResult;
        private CallResult<LobbyMatchList_t> searchResult;

        public void CreateLobby()
        {
            if (createResult == null) createResult = CallResult<LobbyCreated_t>.Create((result, failed) =>
            {
                if (!failed && result.m_eResult == EResult.k_EResultOK) SteamCallbacks.onLobbyCreated(result);
                else Debug.LogWarning("[Steam] Lobby creation failed: " + result.m_eResult);
            });
            if (!createResult.IsActive()) createResult.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, 4));
        }
        public void SetLobbyPrivate(bool priv) => SteamMatchmaking.SetLobbyType(TogetherManager.currentLobby.GetID(), (ELobbyType)(priv ? 1 : 2));
        public void GetLobbies()
        {
            if (searchResult == null) searchResult = CallResult<LobbyMatchList_t>.Create((result, failed) =>
            {
                if (!failed) SteamCallbacks.onLobbyMatchList(result);
            });
            SteamMatchmaking.AddRequestLobbyListStringFilter(LobbyModKey, LobbyModValue, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            searchResult.Set(SteamMatchmaking.RequestLobbyList());
        }

        internal void CloseRoom()
        {
            foreach (var peer in links.Keys) api?.Close(peer);
            links.Clear();
            room = owner = 0;
            nextInit = nextAccept = 0;
        }

        private bool OpenRoom()
        {
            var lobby = TogetherManager.currentLobby;
            if (lobby == null) return false;
            if (room != lobby.steamID.m_SteamID || owner != lobby.ownerID.m_SteamID)
            {
                CloseRoom();
                room = lobby.steamID.m_SteamID;
                owner = lobby.ownerID.m_SteamID;
                SteamMatchmaking.SetLobbyMemberData(lobby.steamID, "MD_transport", "messages/1");
            }
            if (api == null && Time.realtimeSinceStartup >= nextInit)
            {
                nextInit = Time.realtimeSinceStartup + 10;
                try { api = new SteamMessagesApi(); }
                catch (Exception ex) { Debug.LogError("[SteamMessages] room=" + room + " " + ex.Message); }
            }
            return api != null;
        }

        private SteamMessageLink Link(ulong peer)
        {
            if (!links.TryGetValue(peer, out var link))
            {
                api.Accept(peer);
                links.Add(peer, link = new SteamMessageLink(room, peer, api.Send, Time.realtimeSinceStartup));
            }
            return link;
        }

        internal void Depart(ulong peer)
        {
            if (links.Remove(peer)) api.Close(peer);
        }

        private string DescribePeer(ulong peer)
        {
            string protocol = SteamMatchmaking.GetLobbyMemberData(new CSteamID(room), new CSteamID(peer), "MD_transport");
            return api.State(peer) + " remoteProtocol=" + (string.IsNullOrEmpty(protocol) ? "unknown" : protocol);
        }

        internal void Pump()
        {
            remainingReads = 128;
            if (TogetherManager.currentLobby == null) { if (room != 0) CloseRoom(); return; }
            if (!OpenRoom()) return;
            float now = Time.realtimeSinceStartup;
            ulong local = TogetherManager.currentUser.steamUser.m_SteamID;
            if (now >= nextAccept)
            {
                nextAccept = now + 1;
                foreach (var peer in links.Keys.Where(id => GetPlayer(new CSteamID(id)) == null).ToArray()) Depart(peer);
                foreach (var member in TogetherManager.players)
                {
                    ulong id = member.steamUser.m_SteamID;
                    if (id == local || (local != owner && id != owner)) continue;
                    Link(id);
                    api.Accept(id);
                }
            }
            foreach (var link in links.Values) link.Tick(now, DescribePeer);
        }

        public void GetPacket(Packet packet)
        {
            packet.Clear();
            if (api == null || room == 0 || TogetherManager.currentLobby?.steamID.m_SteamID != room) return;
            ulong local = TogetherManager.currentUser.steamUser.m_SteamID;
            while (remainingReads > 0 && api.Receive(out ulong from, out byte[] bytes))
            {
                remainingReads--;
                if (from == local || (local != owner && from != owner) || GetPlayer(new CSteamID(from)) == null) continue;
                var frame = Link(from).Receive(bytes, Time.realtimeSinceStartup);
                if (frame == null || frame.Length < HeaderSize + sizeof(int) || BitConverter.ToUInt64(frame, 0) != room) continue;
                ulong origin = BitConverter.ToUInt64(frame, sizeof(ulong));
                if (origin == local || (local == owner && origin != from)) continue;
                var sender = GetPlayer(new CSteamID(origin));
                if (sender == null) continue;
                if (local == owner && BitConverter.ToInt32(frame, HeaderSize) != combatRequestId) Broadcast(frame, origin);
                var data = new byte[frame.Length - HeaderSize];
                Buffer.BlockCopy(frame, HeaderSize, data, 0, data.Length);
                packet.Set(sender, data);
                return;
            }
        }

        public void SendPacket(byte[] data) => SendPacketTo(data, 0);

        internal void SendPacketTo(byte[] data, ulong recipient)
        {
            if (!OpenRoom()) return;
            var local = TogetherManager.currentUser.steamUser.m_SteamID;
            var frame = new byte[HeaderSize + data.Length];
            Buffer.BlockCopy(BitConverter.GetBytes(room), 0, frame, 0, 8);
            Buffer.BlockCopy(BitConverter.GetBytes(local), 0, frame, 8, 8);
            Buffer.BlockCopy(data, 0, frame, HeaderSize, data.Length);
            if (local != owner) SendTo(owner, frame);
            else if (recipient == 0) Broadcast(frame, local);
            else if (recipient != local && GetPlayer(new CSteamID(recipient)) != null) SendTo(recipient, frame);
        }

        private void Broadcast(byte[] frame, ulong origin)
        {
            foreach (var player in TogetherManager.players)
            {
                ulong id = player.steamUser.m_SteamID;
                if (id != owner && id != origin) SendTo(id, frame);
            }
        }

        private void SendTo(ulong id, byte[] frame)
        {
            var link = Link(id);
            link.Queue(frame);
            link.Flush(Time.realtimeSinceStartup);
        }

        public void MessageUser(RemotePlayer player) => SteamFriends.ActivateGameOverlayToUser("Chat", player.steamUser);
    }
}
