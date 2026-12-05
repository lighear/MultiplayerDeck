using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MultiplayerDeck.Network.Messages
{
    public class SkillPlayedMessage : NetworkMessage
    {
        public string SkillName;
        internal bool FollowUp;
        private string skillKey;
        private string battleKey;
        private List<BattleTarget> targets = new List<BattleTarget>();

        public static SkillPlayedMessage Capture(Skill skill, List<BattleChar> targets)
        {
            return new SkillPlayedMessage
            {
                SkillName = skill.MySkill.Name,
                skillKey = string.IsNullOrEmpty(skill.MySkill.KeyID) ? skill.MySkill.Key : skill.MySkill.KeyID,
                battleKey = BattleSystem.instance.MainQueueData?.Key ?? "",
                targets = BattleTarget.Capture(targets?.Where(target => target is BattleEnemy))
            };
        }

        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(SkillName ?? "");
            writer.Write(skillKey ?? "");
            writer.Write(battleKey ?? "");
            BattleTarget.Write(writer, targets);
            if (FollowUp) writer.Write(true);
        }

        public override void Deserialize(BinaryReader reader)
        {
            SkillName = reader.ReadString();
            if (reader.BaseStream.Position == reader.BaseStream.Length) return; // Original name-only packet.
            skillKey = reader.ReadString();
            battleKey = reader.ReadString();
            targets = BattleTarget.Read(reader);
            FollowUp = reader.BaseStream.Position < reader.BaseStream.Length && reader.ReadBoolean();
        }

        public override void Handle(RemotePlayer sender)
        {
            var battle = BattleSystem.instance;
            if (battle == null || (battleKey != null && battleKey != (battle.MainQueueData?.Key ?? ""))) return;
            BattleSyncManager.Instance.ApplyRemoteSkillName(SkillName);
            if (!FollowUp && !string.IsNullOrWhiteSpace(SkillName))
                TeammateCastRow.Show(battle.ActWindow, sender, SkillName, skillKey);
            if (!string.IsNullOrEmpty(skillKey)) RemoteSkillVisual.Play(battle, skillKey, targets);
        }
    }
}
