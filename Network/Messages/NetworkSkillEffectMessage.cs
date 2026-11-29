using System.Collections.Generic;
using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    /// <summary>网络技能效果消息。</summary>
    public class NetworkSkillEffectMessage : NetworkMessage
    {
        public string SkillKey;
        public List<TargetInfo> Targets = new List<TargetInfo>();
        public List<int> CustomNumbers = new List<int>();
        private string battleKey;

        internal static NetworkSkillEffectMessage Capture(SkillExtended_Network extension, List<BattleChar> targets)
        {
            var battle = BattleSystem.instance;
            if (!MultiplayerDeck_Plugin.IsMultiplayer || battle == null) return null;

            var message = new NetworkSkillEffectMessage
            {
                SkillKey = extension.GetType().FullName,
                battleKey = battle.MainQueueData?.Key ?? ""
            };
            if (targets == null) return message;
            foreach (var target in targets)
            {
                if (target == null || target.Info == null) continue;
                if (TargetHelper.TryEnemyId(target, out var id))
                {
                    message.Targets.Add(new TargetInfo(true, id, TargetHelper.NetworkEnemy));
                    continue;
                }
                var info = TargetHelper.GetCertainTargetInformation(target);
                message.Targets.Add(new TargetInfo(info.isEnemy, info.key, info.position));
            }
            return message;
        }

        public struct TargetInfo
        {
            public bool IsEnemy;
            public string Key;
            public int Position;

            public TargetInfo(bool isEnemy, string key, int position)
            {
                IsEnemy = isEnemy;
                Key = key;
                Position = position;
            }
        }

        public override void Serialize(BinaryWriter bw)
        {
            bw.Write(SkillKey ?? string.Empty);
            bw.Write(Targets?.Count ?? 0);
            if (Targets != null)
            {
                foreach (var t in Targets)
                {
                    bw.Write(t.IsEnemy);
                    bw.Write(t.Key);
                    bw.Write(t.Position);
                }
            }
            bw.Write(CustomNumbers?.Count ?? 0);
            if (CustomNumbers != null)
            {
                foreach (int n in CustomNumbers)
                    bw.Write(n);
            }
            if (battleKey != null) bw.Write(battleKey);
        }

        public override void Deserialize(BinaryReader br)
        {
            SkillKey = br.ReadString();
            int targetCount = br.ReadInt32();
            if (targetCount < 0 || targetCount > (br.BaseStream.Length - br.BaseStream.Position) / 6)
                throw new InvalidDataException("Invalid skill target count");
            Targets = new List<TargetInfo>(targetCount);
            for (int i = 0; i < targetCount; i++)
            {
                Targets.Add(new TargetInfo(
                    br.ReadBoolean(),
                    br.ReadString(),
                    br.ReadInt32()
                ));
            }
            int numCount = br.ReadInt32();
            if (numCount < 0 || numCount > (br.BaseStream.Length - br.BaseStream.Position) / sizeof(int))
                throw new InvalidDataException("Invalid skill value count");
            CustomNumbers = new List<int>(numCount);
            for (int i = 0; i < numCount; i++)
                CustomNumbers.Add(br.ReadInt32());
            battleKey = br.BaseStream.Position < br.BaseStream.Length ? br.ReadString() : null;
        }

        public override void Handle(RemotePlayer sender)
        {
            var battle = BattleSystem.instance;
            if (battle == null || battle.AllyTeam == null) return;
            if (battleKey != null && battleKey != (battle.MainQueueData?.Key ?? "")) return;

            var targetInfos = new List<(bool, string, int)>();
            foreach (var t in Targets)
                targetInfos.Add((t.IsEnemy, t.Key, t.Position));

            SkillExtended_Network.ApplySkillEffect(SkillKey, targetInfos, CustomNumbers);
        }
    }
}
