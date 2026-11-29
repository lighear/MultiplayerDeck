using System.Collections.Generic;
using System.IO;

namespace MultiplayerDeck
{
    // Position indexes the whole team, including slots that still contain a defeated character.
    internal struct BattleTarget
    {
        private bool enemy;
        private string key;
        private int slot;
        private const int LucySlot = -2;

        public static List<BattleTarget> Capture(IEnumerable<BattleChar> targets)
        {
            var result = new List<BattleTarget>();
            if (targets == null) return result;
            foreach (BattleChar target in targets)
            {
                if (target == null || target.Info == null) continue;
                bool identified = TargetHelper.TryEnemyId(target, out var id);
                result.Add(new BattleTarget
                {
                    enemy = !target.Info.Ally,
                    key = identified ? id : target.Info.KeyData ?? "",
                    slot = identified ? TargetHelper.NetworkEnemy : target.IsLucy ? LucySlot : target.MyTeam.Chars.IndexOf(target)
                });
            }
            return result;
        }

        public BattleChar Resolve(BattleSystem battle)
        {
            if (enemy && slot == TargetHelper.NetworkEnemy)
            {
                var targetEnemy = TargetHelper.ResolveEnemy(battle, key);
                return targetEnemy != null && !targetEnemy.GetStat.Vanish ? targetEnemy : null;
            }
            if (!enemy && slot == LucySlot) return battle.AllyTeam?.LucyAlly;
            var chars = (enemy ? battle.EnemyTeam : battle.AllyTeam)?.Chars;
            if (chars == null || slot < 0 || slot >= chars.Count) return null;
            BattleChar target = chars[slot];
            if (target == null || target.IsDead || target.GetStat.Vanish) return null;
            return !enemy || target.Info.KeyData == key ? target : null;
        }

        public static void Write(BinaryWriter writer, List<BattleTarget> targets)
        {
            writer.Write(targets.Count);
            foreach (var target in targets)
            {
                writer.Write(target.enemy);
                writer.Write(target.key);
                writer.Write(target.slot);
            }
        }

        public static List<BattleTarget> Read(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 6)
                throw new InvalidDataException("Invalid battle target count");

            var targets = new List<BattleTarget>(count);
            for (int i = 0; i < count; i++)
                targets.Add(new BattleTarget { enemy = reader.ReadBoolean(), key = reader.ReadString(), slot = reader.ReadInt32() });
            return targets;
        }
    }
}
