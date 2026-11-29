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
        private static ulong owner;
        private static readonly Dictionary<ulong, Peer> peers = new Dictionary<ulong, Peer>();
        private static readonly Dictionary<ulong, string> notices = new Dictionary<ulong, string>();
        private static bool lostAuthority;
        private static float nextPulse, lastTick;
        internal static bool Visible => notices.Count != 0;
        internal static string Description => string.Join("、", notices.Values);
        internal static bool CanWait => room != null && peers.Values.Any(p => p.Silent);
        internal static void ShowSilentPeers()
        {
            foreach (var pair in peers.Where(p => p.Value.Silent))
                notices[pair.Key] = pair.Value.Name + " 仍未恢复连接";
        }
        internal static bool ContinueSolo => room == null || TogetherManager.players.Count < 2 || CanWait ||
            (lostAuthority && BattleSystem.instance != null);

        internal static void Dismiss()
        {
            notices.Clear();
            lostAuthority = false;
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
            lostAuthority = true;
        }

        internal static void Left(ulong id, string name)
        {
            if (TogetherManager.currentUser?.steamUser.m_SteamID == id) return;
            notices[id] = name + " 已离开房间";
            if (id == owner) lostAuthority = true;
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
                owner = room?.ownerID.m_SteamID ?? 0;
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
            owner = room.ownerID.m_SteamID;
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
                    notices[id] = peer.Name + " 已超过 30 秒没有响应";
                }
            }
            if (peers.Count != 0) MessageDispatcher.Send(new RoomHeartbeat());
        }
    }
}
