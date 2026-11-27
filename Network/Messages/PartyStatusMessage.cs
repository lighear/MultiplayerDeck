using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace MultiplayerDeck.Network.Messages
{
    public class PartyStatusMessage : NetworkMessage
    {
        internal ulong Recipient;
        internal string Request;
        internal PartyMemberStatus[] Members;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Recipient); w.Write(Request); w.Write(Members != null);
            if (Members != null) w.Write(JsonConvert.SerializeObject(Members));
        }
        public override void Deserialize(BinaryReader r)
        {
            Recipient = r.ReadUInt64(); Request = r.ReadString();
            if (r.ReadBoolean()) Members = JsonConvert.DeserializeObject<PartyMemberStatus[]>(r.ReadString()) ?? Array.Empty<PartyMemberStatus>();
        }
        public override void Handle(RemotePlayer sender)
        {
            if (TogetherManager.ActiveLobby == null || TogetherManager.currentUser?.steamUser.m_SteamID != Recipient ||
                sender == null || !TogetherManager.players.Any(p => p.IsUser(sender.steamUser)) || !Guid.TryParseExact(Request, "N", out _)) return;
            if (Members != null) MultiplayerDeckMainUI.ReceivePartyStatus(sender, this);
            else MessageDispatcher.Send(new PartyStatusMessage {
                Recipient = sender.steamUser.m_SteamID, Request = Request,
                Members = PlayData.TSavedata?.Party?.Where(c => c != null).Select(PartyMemberStatus.Capture).ToArray() ?? Array.Empty<PartyMemberStatus>()
            });
        }
    }

    public class PartyMemberStatus
    {
        public string Key, Name, FixedSkill;
        public int Level, Hp, MaxHp;
        public float Attack, Healing, Defense, Hit, Dodge, Critical;
        public string[] Equipment, Skills, Buffs;

        internal static PartyMemberStatus Capture(Character c)
        {
            var stat = c.get_stat;
            var actor = BattleSystem.instance?.AllyTeam?.Chars?.FirstOrDefault(a => a != null && a.Info == c);
            var buffs = actor != null ? actor.Buffs : c.Buffs_Field;
            return new PartyMemberStatus {
                Key = c.KeyData, Name = c.Name, Level = c.LV, Hp = actor != null ? actor.HP : c.Hp, MaxHp = stat.maxhp,
                Attack = stat.atk, Healing = stat.reg, Defense = stat.def, Hit = stat.hit, Dodge = stat.dod, Critical = stat.cri,
                FixedSkill = c.BasicSkill?.SkillInfo?.Name,
                Equipment = c.Equip?.Where(i => i != null).Select(i => i.GetName).ToArray(),
                Skills = c.SkillDatas?.Where(s => s?.SkillInfo != null).Select(s => s.SkillInfo.Name).ToArray(),
                Buffs = buffs?.Where(b => b?.BuffData != null && !b.IsHide && !b.DestroyBuff && b.StackNum > 0)
                    .Select(b => b.BuffData.Name + (b.StackNum > 1 ? " ×" + b.StackNum : "")).ToArray()
            };
        }
    }
}
