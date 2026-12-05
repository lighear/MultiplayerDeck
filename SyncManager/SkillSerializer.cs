using GameDataEditor;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Debug = UnityEngine.Debug;

namespace MultiplayerDeck
{
    public static class SkillSerializer
    {
        // Perfect clones share their native card record. Discarding copies it to a fresh record.
        private static readonly ConditionalWeakTable<CharInfoSkillData, SkillNetworkDTO> identities =
            new ConditionalWeakTable<CharInfoSkillData, SkillNetworkDTO>();

        internal static SkillNetworkDTO CaptureOpeningCard(Skill skill)
        {
            if (skill?.MySkill == null) return null;
            var dto = LocalIdentity(skill);
            if (skill.CharinfoSkilldata != null)
            {
                dto.ExtendedKey = skill.CharinfoSkilldata.SKillExtended?.Data?.Key ?? "";
                Remember(skill.CharinfoSkilldata, dto);
            }
            return dto;
        }

        private static void Remember(CharInfoSkillData record, SkillNetworkDTO dto)
        {
            identities.Remove(record);
            identities.Add(record, dto);
        }

        [HarmonyPatch(typeof(CharInfoSkillData), nameof(CharInfoSkillData.CopyData), typeof(Skill))]
        private static class CopyCardIdentity
        {
            private static void Postfix(CharInfoSkillData __instance, Skill __0)
            {
                var source = __0?.CharinfoSkilldata;
                if (source != null && source.Seed == __instance.Seed && identities.TryGetValue(source, out var dto))
                    Remember(__instance, dto);
            }
        }

        public static void SkillListSerialize(BinaryWriter writer, List<Skill> list)
        {
            writer.Write(list?.Count ?? 0);
            if (list == null)
            {
                return;
            }
            foreach (Skill skill in list)
            {
                WriteDTO(writer, SkillToDTO(skill));
            }
        }

        public static List<Skill> SkillListDeserialize(BinaryReader reader)
        {
            List<Skill> list = new List<Skill>();
            int skillCount = reader.ReadInt32();
            if (skillCount < 0 || skillCount > (reader.BaseStream.Length - reader.BaseStream.Position) / 7)
                throw new InvalidDataException("Invalid skill count");
            for (int i = 0; i < skillCount; i++)
            {
                Skill skill = CreateSkillFromDTO(ReadDTO(reader));
                var opening = BattleSyncManager.Instance.battleStartDeckManager;
                if (skill != null && opening.Combined && opening.Active)
                {
                    list.Add(skill);
                }
            }
            return list;
        }

        public static void SkillDTOListSerialize(BinaryWriter writer, List<SkillNetworkDTO> list)
        {
            writer.Write(list?.Count ?? 0);
            if (list == null)
            {
                return;
            }
            foreach (SkillNetworkDTO skillDTO in list)
            {
                WriteDTO(writer, skillDTO);
            }
        }

        public static List<SkillNetworkDTO> SkillDTOListDeserialize(BinaryReader reader)
        {
            List<SkillNetworkDTO> list = new List<SkillNetworkDTO>();
            int skillCount = reader.ReadInt32();
            if (skillCount < 0 || skillCount > (reader.BaseStream.Length - reader.BaseStream.Position) / 7)
                throw new InvalidDataException("Invalid card count");
            for (int i = 0; i < skillCount; i++)
            {
                list.Add(ReadDTO(reader));
            }
            return list;
        }

        public static void SkillSerialize(BinaryWriter writer, Skill skill)
        {
            WriteDTO(writer, SkillToDTO(skill));
        }

        public static Skill SkillDeserialize(BinaryReader reader)
        {
            return CreateSkillFromDTO(ReadDTO(reader));
        }

        public static void WriteDTO(BinaryWriter writer, SkillNetworkDTO dto)
        {
            writer.Write(dto?.SkillKey ?? "");
            writer.Write(dto?.MasterKey ?? "");
            writer.Write(dto?.Seed ?? 0);
            writer.Write(dto?.ExtendedKey ?? "");
            writer.Write(dto?.OpeningSlot ?? 0);
        }

        public static SkillNetworkDTO ReadDTO(BinaryReader reader)
        {
            return new SkillNetworkDTO
            {
                SkillKey = reader.ReadString(),
                MasterKey = reader.ReadString(),
                Seed = reader.ReadInt32(),
                ExtendedKey = reader.ReadString(),
                OpeningSlot = reader.ReadInt32()
            };
        }

        internal static bool Matches(Skill skill, SkillNetworkDTO dto)
        {
            if (dto == null || skill?.MySkill == null || BattleSyncManager.GetSkillKey(skill) != dto.SkillKey) return false;
            if (skill.CharinfoSkilldata != null && identities.TryGetValue(skill.CharinfoSkilldata, out var shared) && shared.SkillKey == dto.SkillKey)
                return shared.Equals(dto);
            return dto.OpeningSlot == 0 && string.IsNullOrEmpty(dto.ExtendedKey) && LocalMasterKey(skill) == dto.MasterKey &&
                (skill.CharinfoSkilldata?.Seed ?? 0) == dto.Seed;
        }

        // 转 DTO
        public static SkillNetworkDTO SkillToDTO(Skill skill)
        {
            if (skill == null || skill.MySkill == null)
            {
                return null;
            }
            if (skill.CharinfoSkilldata != null && identities.TryGetValue(skill.CharinfoSkilldata, out var dto) &&
                BattleSyncManager.GetSkillKey(skill) == dto.SkillKey) return dto;
            return LocalIdentity(skill);
        }

        private static string LocalMasterKey(Skill skill) => skill.Master?.IsLucy == true ? "Lucy" : skill.Master?.Info?.KeyData ?? "";

        private static SkillNetworkDTO LocalIdentity(Skill skill) => new SkillNetworkDTO
        {
            SkillKey = BattleSyncManager.GetSkillKey(skill),
            MasterKey = LocalMasterKey(skill),
            Seed = skill.CharinfoSkilldata?.Seed ?? 0
        };

        // 从 DTO 重建（需要在游戏上下文环境中）
        public static Skill CreateSkillFromDTO(SkillNetworkDTO dto) => CreateSkillFromDTO(dto, reuseLocalCard: true);

        internal static Skill CreateOpeningSkill(SkillNetworkDTO dto, int index)
        {
            var skill = CreateSkillFromDTO(dto);
            if (skill != null) Remember(skill.CharinfoSkilldata, dto.WithOpeningSlot(index + 1));
            return skill;
        }

        internal static Skill CreateSkillFromDTO(SkillNetworkDTO dto, bool reuseLocalCard)
        {
            if (BattleSystem.instance == null || BattleSystem.instance.AllyTeam == null || dto == null)
            {
                return null;
            }

            BattleChar master = FindBestLocalMaster(dto.MasterKey);
            if (master == null)
            {
                Debug.LogWarning("[SkillSerializer] Cannot find master for skill: " + dto.SkillKey + ", master=" + dto.MasterKey);
                return null;
            }

            Skill skill = reuseLocalCard ? CreateFromLocalInitializedSkill(dto) : null;
            if (skill == null)
            {
                if (string.IsNullOrEmpty(dto.SkillKey))
                {
                    Debug.LogWarning("[SkillSerializer] Empty skill key. seed=" + dto.Seed);
                    return null;
                }

                // Follow Skill.CharToSkills so both the live extension and the persistent slot
                // are initialized, including native enforce flags and caster references.
                skill = RebuildFor(dto, master);
            }

            if (skill != null)
            {
                Remember(skill.CharinfoSkilldata, dto);
                SharedItemEffects.Restore(skill);
            }
            return skill;
        }

        internal static Skill RebuildFor(SkillNetworkDTO dto, BattleChar master)
        {
            var record = new CharInfoSkillData(new Data_Skill { SkillKey = dto.SkillKey, Seed = dto.Seed, ExtendedKey = dto.ExtendedKey });
            var original = new Skill();
            original.Init(record, master, master.MyTeam);
            var skill = original.CloneSkill(false, null, original.AllExtendeds);
            record.SkillInfo = skill.MySkill;
            skill.CharinfoSkilldata = record;
            return skill;
        }

        private static Skill CreateFromLocalInitializedSkill(SkillNetworkDTO dto)
        {
            Skill original = FindLocalInitializedSkill(dto);
            if (original == null)
            {
                return null;
            }

            Skill skill = original.CloneSkill(true);
            return skill;
        }

        private static Skill FindLocalInitializedSkill(SkillNetworkDTO dto)
        {
            if (dto.Seed == 0)
            {
                return null;
            }

            IEnumerable<Skill> candidates = BattleSystem.instance.AllyTeam.Skills_Deck
                .Concat(BattleSystem.instance.AllyTeam.Skills_UsedDeck);

            return candidates.FirstOrDefault(skill => dto.Equals(SkillToDTO(skill)));
        }

        public static BattleChar FindBestLocalMaster(string originalMaster)
        {
            List<BattleChar> allChars = BattleSystem.instance.AllyTeam.Chars;
            if (allChars == null || allChars.Count == 0)
            {
                return null;
            }
  
            BattleChar battleChar = allChars.FirstOrDefault(bc => bc.Info.KeyData == originalMaster);
            if (battleChar != null)
            {
                return battleChar;
            }

            if (originalMaster == "Lucy")
            {
                return BattleSystem.instance.AllyTeam.LucyAlly;
            }

            List<BattleChar> aliveChars = BattleSystem.instance.AllyTeam.AliveChars;
            if (!string.IsNullOrEmpty(originalMaster) && aliveChars != null && aliveChars.Count > 0)
            {
                GDECharacterData originalMasterData = new GDECharacterData(originalMaster);
                List<BattleChar> sameRole = aliveChars.FindAll(bc => bc.Info.GetData.Role.Key == originalMasterData.Role.Key);

                if (sameRole.Count > 0)
                {
                    return sameRole.Random();
                }
                else
                {
                    return aliveChars.Random();
                }
            }

            return allChars.Random();
        }
    }

    [Serializable]
    public class SkillNetworkDTO : IEquatable<SkillNetworkDTO>
    {
        public bool Equals(SkillNetworkDTO other) => other != null && SkillKey == other.SkillKey &&
            MasterKey == other.MasterKey && Seed == other.Seed && OpeningSlot == other.OpeningSlot &&
            (ExtendedKey ?? "") == (other.ExtendedKey ?? "");
        public override bool Equals(object other) => Equals(other as SkillNetworkDTO);
        public override int GetHashCode() => unchecked(((((SkillKey?.GetHashCode() ?? 0) * 397 ^
            (MasterKey?.GetHashCode() ?? 0)) * 397 ^ Seed) * 397 ^ (ExtendedKey ?? "").GetHashCode()) * 397 ^ OpeningSlot);
        // Peers can contribute copies of the same saved card, including its seed.
        public int OpeningSlot;
        internal SkillNetworkDTO WithOpeningSlot(int slot)
        {
            var copy = (SkillNetworkDTO)MemberwiseClone();
            copy.OpeningSlot = slot;
            return copy;
        }
        // 只传输必要的最小数据
        public string SkillKey;              // GDESkillData.Key
        public string MasterKey;              // 角色唯一标识
        public int Seed;                       // CharInfoSkillData.Seed，用于优先匹配本地初始化出的原牌
        public string ExtendedKey = "";        // 进战前的存档强化或弱化槽
        // Only exchanged with the opening deck. Subsequent draws use the native battle registry.
        internal bool InInitialDeck;
    }
}
