using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace MultiplayerDeck.Network.Messages
{
    public class BattlePartyStatusMessage : NetworkMessage
    {
        internal ulong Recipient;
        internal string Battle, Request;
        internal int Sequence;
        internal BattlePartyStatus Status;

        internal static string CurrentBattle
        {
            get
            {
                var opening = BattleSyncManager.Instance.battleStartDeckManager;
                return opening.Active && opening.deckReceived ? opening.BattleId : null;
            }
        }

        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(Recipient);
            writer.Write(Battle);
            writer.Write(Request);
            writer.Write(Sequence);
            writer.Write(Status != null);
            if (Status != null) writer.Write(JsonConvert.SerializeObject(Status));
        }

        public override void Deserialize(BinaryReader reader)
        {
            Recipient = reader.ReadUInt64();
            Battle = reader.ReadString();
            Request = reader.ReadString();
            Sequence = reader.ReadInt32();
            if (reader.ReadBoolean()) Status = JsonConvert.DeserializeObject<BattlePartyStatus>(reader.ReadString());
        }

        public override void Handle(RemotePlayer sender)
        {
            if (TogetherManager.currentUser?.steamUser.m_SteamID != Recipient || sender == null ||
                !TogetherManager.players.Any(p => p.IsUser(sender.steamUser)) || Battle != CurrentBattle ||
                !Guid.TryParseExact(Request, "N", out _)) return;
            if (Status != null) MultiplayerDeckMainUI.ReceiveBattleParty(sender, this);
            else MessageDispatcher.Send(new BattlePartyStatusMessage {
                Recipient = sender.steamUser.m_SteamID, Battle = Battle, Request = Request, Sequence = Sequence,
                Status = BattlePartyStatus.Capture(BattleSystem.instance.AllyTeam)
            });
        }
    }

    public sealed class ProphecyNotice : NetworkMessage
    {
        private string battle;
        private bool choosing;
        private static string activeBattle;
        private static bool announced;
        private static float next;
        private static readonly System.Collections.Generic.Dictionary<ulong, float> seen = new System.Collections.Generic.Dictionary<ulong, float>();

        internal static void Tick()
        {
            string id = BattlePartyStatusMessage.CurrentBattle;
            if (activeBattle != id) { seen.Clear(); announced = false; activeBattle = id; }
            if (id == null) return;
            bool open = SharedProphecy.Choosing;
            float now = UnityEngine.Time.unscaledTime;
            if (open == announced && (!open || now < next)) return;
            announced = open;
            next = now + 1f;
            MessageDispatcher.Send(new ProphecyNotice { battle = id, choosing = open });
        }

        internal static string Names => string.Join("、", TogetherManager.players.Where(p =>
            seen.TryGetValue(p.steamUser.m_SteamID, out float until) && until > UnityEngine.Time.unscaledTime).Select(p => p.userName));

        public override void Serialize(BinaryWriter w) { w.Write(battle); w.Write(choosing); }
        public override void Deserialize(BinaryReader r) { battle = r.ReadString(); choosing = r.ReadBoolean(); }
        public override void Handle(RemotePlayer sender)
        {
            if (sender == null || battle != BattlePartyStatusMessage.CurrentBattle) return;
            seen[sender.steamUser.m_SteamID] = choosing ? UnityEngine.Time.unscaledTime + 3f : 0;
        }
    }

    internal class BattlePartyStatus
    {
        public int Mana, MaxMana, Hand;
        public Investigator[] Members;
        public HandCard[] Cards;
        internal class HandCard { public string Key, Name, Owner; public int Cost; }

        internal class Investigator
        {
            public string Key, Name;
            public int Hp, MaxHp, Recovery;
            public bool Dead;

        }

        internal static BattlePartyStatus Capture(BattleTeam team) => new BattlePartyStatus {
            Mana = team.AP, MaxMana = team.MAXAP, Hand = team.Skills.Count,
            Members = team.Chars.Where(c => c != null && c.Info != null).Select(c => new Investigator {
                Key = c.Info.KeyData, Name = c.Info.Name,
                Hp = c.HP, MaxHp = c.GetStat.maxhp, Recovery = c.Recovery,
                Dead = c.IsDead
            }).ToArray(),
            Cards = team.Skills.Where(s => s?.MySkill != null).Select(s => new HandCard {
                Key = string.IsNullOrEmpty(s.MySkill.KeyID) ? s.MySkill.Key : s.MySkill.KeyID,
                Name = s.MySkill.Name, Owner = s.Master?.IsLucyNoC == true || s.Master?.Info?.KeyData == null && s.MySkill.User == "Lucy" ? "Lucy" : s.Master?.Info?.KeyData, Cost = s.AP_OverloadViewOnly
            }).ToArray()
        };
    }
}