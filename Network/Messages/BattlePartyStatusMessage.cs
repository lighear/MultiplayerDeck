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

    internal class BattlePartyStatus
    {
        public int Mana, Hand, Barrier;
        public Investigator[] Members;

        internal class Investigator
        {
            public string Name;
            public int Hp, MaxHp, Recovery, Barrier;
            public bool Dead;
            public string[] Buffs;
        }

        internal static BattlePartyStatus Capture(BattleTeam team) => new BattlePartyStatus {
            Mana = team.AP, Hand = team.Skills.Count, Barrier = team.partybarrier.BarrierHP,
            Members = team.Chars.Where(c => c != null && c.Info != null).Select(c => new Investigator {
                Name = c.Info.Name, Hp = c.HP, MaxHp = c.GetStat.maxhp, Recovery = c.Recovery,
                Barrier = c.BarrierHP, Dead = c.IsDead,
                Buffs = c.Buffs.Where(b => b?.BuffData != null && !b.IsHide && !b.DestroyBuff && b.StackNum > 0)
                    .Select(DescribeBuff).ToArray()
            }).ToArray()
        };

        private static string DescribeBuff(Buff buff)
        {
            var times = buff.StackInfo.Select(s => s.RemainTime).ToArray();
            string duration = buff.TimeUseless || times.All(t => t <= 0) ? "" : "（" +
                string.Join("、", times.GroupBy(t => t).Select(g =>
                    (g.Key > 0 ? g.Key + "回合" : "无期限") + (g.Count() > 1 ? " ×" + g.Count() : ""))) + "）";
            return buff.BuffData.Name + " ×" + buff.StackNum + duration;
        }
    }
}
