using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    public class S_Mement_Multi_0 : SkillExtended_Network
    {
        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in targets.OfType<BattleAlly>())
            {
                var basic = ally.MyBasicSkill;
                if (basic == null || ally.BasicSkill == null) continue;
                basic.CoolDownNum = 0;
                basic.ThisSkillUse = false;
                basic.InActive = false;
                basic.SkillInput(ally.BasicSkill.CloneSkill());
            }
        }
    }
}
