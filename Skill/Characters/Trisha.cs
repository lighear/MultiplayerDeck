using GameDataEditor;
using System.Collections;
using System.Collections.Generic;

namespace MultiplayerDeck
{
    public class S_Trisha_Multi_0 : SkillExtended_Network
    {
        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            if (BChar.BuffFind(GDEItemKeys.Buff_B_Trisha_P_0))
            {
                BattleSystem.DelayInputAfter(BuffRegain());
            }
            IEnumerator BuffRegain()
            {
                // P_Trisha.TrishaPassiveOn(BChar);
                BChar.BuffAdd(GDEItemKeys.Buff_B_Trisha_P_0, BChar);
                yield break;
            }
        }

        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in BattleSystem.instance.AllyTeam.AliveChars)
                ally.BuffAdd(GDEItemKeys.Buff_B_Trisha_P_0, ally);
        }
    }
}
