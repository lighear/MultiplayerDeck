using System.Collections.Generic;
using System.Linq;
using GameDataEditor;

namespace MultiplayerDeck
{
    public class S_Queen_Multi_0 : SkillExtended_Network
    {
        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            foreach (var action in BattleSystem.instance.EnemyCastSkills)
            {
                action._CastSpeed++;
            }
            BattleSystem.instance.AllyTeam.WaitCount += 2;
        }
    }

    public class S_Queen_Multi_1 : SkillExtended_Network
    {
        protected override void SharedSkillEffect(List<BattleChar> targets)
        {
            var allies = BattleSystem.instance.AllyTeam.AliveChars;
            var healer = allies.OrderByDescending(ally => ally.GetStat.reg).FirstOrDefault();
            foreach (var ally in allies)
            {
                var pains = ally.GetBuffs(BattleChar.GETBUFFTYPE.DOT, true)
                    .Where(buff => !buff.DestroyBuff && !buff.CantDisable)
                    .Select(buff => buff.BuffData.Key).Distinct().ToList();
                foreach (var key in pains)
                    ally.BuffRemove(key);
                foreach (var key in pains)
                    ally.BuffAdd(GDEItemKeys.Buff_B_Queen_3_T, healer);
            }
        }
    }
}
