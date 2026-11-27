using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using GameDataEditor;

namespace MultiplayerDeck.Network.Messages
{
    public class PartyStatusMessage : NetworkMessage
    {
        internal ulong Recipient;
        internal string Request;
        internal PartyMemberStatus[] Members;
        internal LucyPartyStatus Lucy;
        internal string Revision;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Recipient); w.Write(Request); w.Write(Members != null);
            if (Members != null)
            {
                w.Write(JsonConvert.SerializeObject(Members));
                w.Write(JsonConvert.SerializeObject(Lucy));
            }
        }
        public override void Deserialize(BinaryReader r)
        {
            Recipient = r.ReadUInt64(); Request = r.ReadString();
            if (!r.ReadBoolean()) return;
            string members = r.ReadString();
            string lucy = r.BaseStream.Position < r.BaseStream.Length ? r.ReadString() : "";
            Revision = members + "\n" + lucy;
            Members = JsonConvert.DeserializeObject<PartyMemberStatus[]>(members) ?? Array.Empty<PartyMemberStatus>();
            if (lucy.Length > 0) Lucy = JsonConvert.DeserializeObject<LucyPartyStatus>(lucy);
        }
        public override void Handle(RemotePlayer sender)
        {
            if (TogetherManager.ActiveLobby == null || TogetherManager.currentUser?.steamUser.m_SteamID != Recipient ||
                sender == null || !TogetherManager.players.Any(p => p.IsUser(sender.steamUser)) || !Guid.TryParseExact(Request, "N", out _)) return;
            if (Members != null) MultiplayerDeckMainUI.ReceivePartyStatus(sender, this);
            else MessageDispatcher.Send(new PartyStatusMessage {
                Recipient = sender.steamUser.m_SteamID, Request = Request,
                Lucy = PlayData.TSavedata == null ? null : LucyPartyStatus.Capture(),
                Members = PlayData.TSavedata?.Party?.Where(c => c != null).Select(PartyMemberStatus.Capture).ToArray() ?? Array.Empty<PartyMemberStatus>()
            });
        }
    }

    public class LucyPartyStatus
    {
        public string Skin;
        public int Mana, Draw, Speed, ManaCost, DrawCost, Loop;
        public string[] ArkUpgrades;
        public string[] Skills;
        internal static LucyPartyStatus Capture()
        {
            GDEDataManager.GetAllDataKeysBySchema(GDESchemaKeys.ArkUpgrade, out List<string> upgrades);
            var unlocked = upgrades.Where(k => k != "Vending2" && SaveManager.IsUnlock(k)).ToList();
            if (unlocked.Contains("Neckless3")) unlocked.Remove("Neckless2");
            if (unlocked.Contains("Neckless3") || unlocked.Contains("Neckless2")) unlocked.Remove("Neckless1");
            return new LucyPartyStatus {
                Loop = SaveManager.LoopNum + SaveManager.NowData.TryNum,
                ManaCost = PlayData.MPUpgradeNum[PlayData.TSavedata.SoulUpgrade.AP],
                DrawCost = PlayData.DrawUpgradeNum[PlayData.TSavedata.SoulUpgrade.SkillDraw], ArkUpgrades = unlocked.ToArray(),
                Skin = CharacterSkinData.GetLucySkinData().Key, Mana = PlayData.AP,
                Draw = PlayData.GetDraw, Speed = PlayData.PartySpeed, Skills = PlayData.TSavedata.LucySkills.ToArray()
            };
        }
    }

    public class PartyMemberStatus
    {
        public string Key, Name, FixedSkill, Skin, FixedSkillKey;
        public string[] SkillKeys, EquipKeys;
        public int[] EquipmentClasses;
        public Stat SkillStats;
        public string[] EquipmentDetails, SkillUpgrades;
        public string FixedUpgrade, PassiveName, PassiveDescription;
        public float DeathResist;
        public float[] Resists, Chances;
        public int Level, Hp, MaxHp, LevelCost;
        public float Attack, Healing, Defense, Hit, Dodge, Critical;
        public string[] Equipment, Skills, Buffs;

        private static string SkillKey(CharInfoSkillData skill)
        {
            var info = skill?.SkillInfo;
            return string.IsNullOrEmpty(info?.KeyID) ? info?.Key : info.KeyID;
        }

        internal static PartyMemberStatus Capture(Character c)
        {
            var stat = c.get_stat;
            var actor = BattleSystem.instance?.AllyTeam?.Chars?.FirstOrDefault(a => a != null && a.Info == c);
            var buffs = actor != null ? actor.Buffs : c.Buffs_Field;
            return new PartyMemberStatus {
                Key = c.KeyData, Name = c.Name, LevelCost = c.UpgradeStoneNum, Level = c.LV, Hp = actor != null ? actor.HP : c.Hp, MaxHp = stat.maxhp,
                Attack = stat.atk, Healing = stat.reg, Defense = stat.def, Hit = stat.hit, Dodge = stat.dod, Critical = stat.cri,
                Skin = CharacterSkinData.SkinCheck(c.KeyData) ? CharacterSkinData.GetSkinData(c.KeyData).Key : null,
                SkillStats = stat, PassiveName = c.PassiveName, PassiveDescription = c.PassiveDes,
                EquipmentDetails = c.Equip?.Select(item => item?.ToolTip()).ToArray(),
                SkillUpgrades = c.SkillDatas?.Where(s => s?.SkillInfo != null).Select(s => s.SKillExtended?.Data?.Key).ToArray(),
                FixedUpgrade = c.BasicSkill?.SKillExtended?.Data?.Key,
                DeathResist = stat.DeadImmune,
                Resists = new[] { (float)stat.RES_DEBUFF, stat.RES_CC, stat.RES_DOT },
                Chances = new[] { (float)stat.HIT_DEBUFF, stat.HIT_CC, stat.HIT_DOT },
                SkillKeys = c.SkillDatas?.Where(s => s?.SkillInfo != null).Select(SkillKey).ToArray(),
                EquipKeys = c.Equip?.Select(i => i?.itemkey).ToArray(),
                EquipmentClasses = c.Equip?.Select(i => i?.ItemClassNum ?? 0).ToArray(),
                FixedSkillKey = SkillKey(c.BasicSkill),
                FixedSkill = c.BasicSkill?.SkillInfo?.Name,
                Equipment = c.Equip?.Where(i => i != null).Select(i => i.GetName).ToArray(),
                Skills = c.SkillDatas?.Where(s => s?.SkillInfo != null).Select(s => s.SkillInfo.Name).ToArray(),
                Buffs = buffs?.Where(b => b?.BuffData != null && !b.IsHide && !b.DestroyBuff && b.StackNum > 0)
                    .Select(b => b.BuffData.Name + (b.StackNum > 1 ? " ×" + b.StackNum : "")).ToArray()
            };
        }
    }
}
