using GameDataEditor;
using System.Collections.Generic;
using System.Collections;
using System.Linq;

namespace MultiplayerDeck
{
    public class S_MissChain_Multi_0 : SkillExtended_Network
    {
        public override bool Terms() => BChar.BuffFind(GDEItemKeys.Buff_B_MissChain_P);

        public override void SkillUseSingle(Skill skill, List<BattleChar> targets)
        {
            if (Terms()) base.SkillUseSingle(skill, targets);
        }

        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            BattleSystem.DelayInputAfter(FireUse());
            IEnumerator FireUse()
            {
                yield return null;
                BChar.BuffRemove(GDEItemKeys.Buff_B_MissChain_P);
            }
        }

        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in BattleSystem.instance.AllyTeam.AliveChars.OrderByDescending(c => c.GetStat.atk).Take(2))
                ally.BuffAdd(GDEItemKeys.Buff_B_MissChain_P, ally);
        }
    }
}
