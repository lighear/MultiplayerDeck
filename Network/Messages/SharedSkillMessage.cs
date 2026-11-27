using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MultiplayerDeck.Network.Messages
{
    public sealed class SharedSkillMessage : NetworkMessage
    {
        private string battleKey;
        private string skillKey;
        private string masterKey;
        private string extensionType;
        private List<BattleTarget> targets;
        internal readonly List<int> Numbers = new List<int>();

        internal static SharedSkillMessage Capture(SkillExtended_Network extension, Skill skill, List<BattleChar> targets)
        {
            if (!MultiplayerDeck_Plugin.IsMultiplayer || BattleSystem.instance == null) return null;
            return new SharedSkillMessage
            {
                battleKey = BattleSystem.instance.MainQueueData?.Key ?? "",
                skillKey = string.IsNullOrEmpty(skill.MySkill.KeyID) ? skill.MySkill.Key : skill.MySkill.KeyID,
                masterKey = skill.Master.IsLucy ? "Lucy" : skill.Master.Info.KeyData,
                extensionType = extension.GetType().FullName,
                targets = BattleTarget.Capture(targets)
            };
        }

        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(battleKey);
            writer.Write(skillKey);
            writer.Write(masterKey);
            writer.Write(extensionType);
            BattleTarget.Write(writer, targets);
            writer.Write(Numbers.Count);
            foreach (int number in Numbers) writer.Write(number);
        }

        public override void Deserialize(BinaryReader reader)
        {
            battleKey = reader.ReadString();
            skillKey = reader.ReadString();
            masterKey = reader.ReadString();
            extensionType = reader.ReadString();
            targets = BattleTarget.Read(reader);
            int count = reader.ReadInt32();
            if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / sizeof(int))
                throw new InvalidDataException("Invalid skill value count");
            for (int i = 0; i < count; i++) Numbers.Add(reader.ReadInt32());
        }

        public override void Handle(RemotePlayer sender)
        {
            var battle = BattleSystem.instance;
            if (battle == null || battle.AllyTeam == null || battleKey != (battle.MainQueueData?.Key ?? "")) return;
            var resolved = targets.Select(target => target.Resolve(battle)).Where(target => target != null).ToList();
            if (targets.Count > 0 && resolved.Count == 0) return;
            var master = SkillSerializer.FindBestLocalMaster(masterKey);
            if (master == null) return;
            Skill skill = Skill.TempSkill(skillKey, master, master.MyTeam);
            var extension = skill?.AllExtendeds.OfType<SkillExtended_Network>()
                .FirstOrDefault(item => item.GetType().FullName == extensionType);
            if (extension == null)
            {
                Debug.LogWarning("[NetworkSkill] Missing " + extensionType + " on " + skillKey);
                return;
            }
            extension.ApplyReceived(skill, resolved, Numbers);
        }
    }
}
