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
        internal string Reason, Queue, Battle;
        internal AllyCastTarget[] Members;
        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(Reason);
            writer.Write(Queue ?? "");
            writer.Write(Battle ?? "");
            writer.Write(Members?.Length ?? 0);
            if (Members == null) return;
            foreach (var member in Members)
            {
                writer.Write(member.Key ?? "");
                writer.Write(member.Name ?? "");
                writer.Write(member.HP);
                writer.Write(member.MaxHP);
                writer.Write(member.Recovery);
            }
        }
        public override void Deserialize(BinaryReader reader)
        {
            if (reader.BaseStream.Position == reader.BaseStream.Length) return;
            Reason = reader.ReadString();
            Queue = reader.ReadString();
            Battle = reader.ReadString();
            int count = reader.ReadInt32();
            if (count < 0 || count > 128) throw new InvalidDataException();
            Members = new AllyCastTarget[count];
            for (int i = 0; i < count; i++)
                Members[i] = new AllyCastTarget { Key = reader.ReadString(), Name = reader.ReadString(), HP = reader.ReadInt32(),
                    MaxHP = reader.ReadInt32(), Recovery = reader.ReadInt32(), CasterSlot = -1 };
        }
        public override void Handle(RemotePlayer sender) => RoomPresence.Heard(sender, this);
    }

    internal static class RoomPresence
    {
        private sealed class Peer
        {
            internal string Name;
            internal float LastSeen;
            internal float LastReport;
            internal bool Silent;
            internal RoomHeartbeat Status;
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

        internal static RoomHeartbeat Recent(ulong id) =>
            room == TogetherManager.ActiveLobby && peers.TryGetValue(id, out var peer) &&
            Time.realtimeSinceStartup - peer.LastReport < 7f ? peer.Status : null;

        internal static AllyCastTarget[] HealthRows(ulong player)
        {
            var status = Recent(player);
            return status != null && status.Battle == BattlePartyStatusMessage.CurrentBattle ? status.Members : null;
        }

        internal static void Heard(RemotePlayer player, RoomHeartbeat status)
        {
            if (room != TogetherManager.ActiveLobby || player == null || !peers.TryGetValue(player.steamUser.m_SteamID, out var peer)) return;
            peer.LastReport = peer.LastSeen = Time.realtimeSinceStartup;
            peer.Status = status;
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
            if (peers.Count != 0)
            {
                var battle = BattleSystem.instance;
                string id = BattlePartyStatusMessage.CurrentBattle;
                MessageDispatcher.Send(new RoomHeartbeat {
                    Reason = battle != null ? "Battle" : FieldBattleLaunch.LocationReason(),
                    Queue = battle?.MainQueueData?.Key, Battle = id,
                    Members = id == null ? null : battle.AllyTeam.Chars.Where(c => c?.Info != null).Select(c =>
                        new AllyCastTarget { Key = c.Info.KeyData, Name = c.Info.Name, HP = c.HP,
                            MaxHP = c.GetStat.maxhp, Recovery = c.Recovery }).ToArray()
                });
            }
        }
    }
}
