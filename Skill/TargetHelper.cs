using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    public class TargetInformation
    {
        public bool isEnemy;
        public string key;
        public int position;
    }

    public static class TargetHelper
    {
        public static TargetInformation GetCertainTargetInformation(BattleChar battleChar)
        {
            TargetInformation targetInformation = new TargetInformation();
            if (battleChar.Info.Ally)
            {
                targetInformation.isEnemy = false;
                targetInformation.key = battleChar.Info.KeyData ?? "";
                targetInformation.position = BattleSystem.instance?.AllyTeam?.Chars?.IndexOf(battleChar) ?? 0;
            }
            else
            {
                targetInformation.isEnemy = true;
                targetInformation.key = battleChar.Info.KeyData ?? "";
                targetInformation.position = BattleSystem.instance?.EnemyTeam?.AliveChars?.FindAll(enemy => enemy.Info.KeyData == targetInformation.key).IndexOf(battleChar) ?? 0;
            }
            return targetInformation;
        }

        public static BattleChar FindCertainTarget(TargetInformation targetInformation)
        {
            return FindCertainTarget(targetInformation.isEnemy, targetInformation.key, targetInformation.position);
        }

        public static BattleChar FindCertainTarget(bool isEnemy, string key, int position)
        {
            if (isEnemy)
            {
                List<BattleChar> list = BattleSystem.instance?.EnemyTeam?.AliveChars?.FindAll(enemy => enemy.Info.KeyData == key);
                if (list == null)
                {
                    return null;
                }

                if (position >= 0 && position < list.Count)
                {
                    return list[position];
                }
                else
                {
                    return list.FirstOrDefault();
                }
            }
            else
            {
                List<BattleChar> chars = BattleSystem.instance?.AllyTeam?.Chars;
                if (chars != null && position >= 0 && position < chars.Count && !chars[position].IsDead && !chars[position].GetStat.Vanish)
                {
                    return chars[position];
                }
                else
                {
                    return null;
                }
            }
        }
    }
}
