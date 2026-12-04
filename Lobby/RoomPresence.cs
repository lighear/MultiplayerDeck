using System.Collections.Generic;
using System.Linq;
using System.IO;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    internal sealed class RoomHeartbeat : NetworkMessage
    {
        public override void Serialize(BinaryWriter writer) { }
        public override void Deserialize(BinaryReader reader) { }
        public override void Handle(RemotePlayer sender) => RoomPresence.Heard(sender);
    }

    internal static class RoomPresence
    {
        private sealed class Peer
        {
            internal string Name;
            internal float LastSeen;
            internal bool Silent;
        }

        private static ILobby room;
        private static readonly Dictionary<ulong, Peer> peers = new Dictionary<ulong, Peer>();
        private static readonly Dictionary<ulong, string> notices = new Dictionary<ulong, string>();
        private static float nextPulse, lastTick;
        internal static bool Visible => notices.Count != 0;
        internal static string Description => string.Join("、", notices.Values);
        internal static void Dismiss()
        {
            notices.Clear();
        }

        internal static void Heard(RemotePlayer player)
        {
            if (room != TogetherManager.ActiveLobby || player == null || !peers.TryGetValue(player.steamUser.m_SteamID, out var peer)) return;
            peer.LastSeen = Time.realtimeSinceStartup;
            if (peer.Silent) notices.Remove(player.steamUser.m_SteamID);
            peer.Silent = false;
        }

        internal static void Closed(string reason)
        {
            notices.Clear();
            notices[0] = reason;
        }

        internal static void Left(ulong id, string name)
        {
            if (TogetherManager.currentUser?.steamUser.m_SteamID == id) return;
            RoomDeparture.MemberLeft(id);
            if (RoomDeparture.Started) notices[id] = Loc.Format("MD_RoomPresence_Left", name);
            else notices.Remove(id);
            peers.Remove(id);
        }

        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (room != TogetherManager.ActiveLobby)
            {
                room = TogetherManager.ActiveLobby;
                peers.Clear();
                if (room != null) Dismiss();
                nextPulse = 0;
            }
            if (room == null || TogetherManager.currentUser == null) return;
            if (now - lastTick > 10f)
                foreach (var peer in peers.Values) peer.LastSeen = now;
            lastTick = now;
            if (now < nextPulse) return;
            nextPulse = now + 2f;
            foreach (var id in peers.Keys.Where(id => !TogetherManager.players.Any(p => p.steamUser.m_SteamID == id)).ToArray())
            {
                Left(id, peers[id].Name);
            }
            foreach (var member in TogetherManager.players)
            {
                if (member.IsUser(TogetherManager.currentUser.steamUser)) continue;
                ulong id = member.steamUser.m_SteamID;
                if (!peers.TryGetValue(id, out var peer))
                {
                    peers[id] = new Peer { Name = member.userName, LastSeen = now };
                    continue;
                }
                if (!peer.Silent && now - peer.LastSeen >= 30f)
                {
                    peer.Silent = true;
                    notices[id] = Loc.Format("MD_RoomPresence_TimedOut", peer.Name);
                }
            }
            if (peers.Count != 0) MessageDispatcher.Send(new RoomHeartbeat());
        }
    }
}
