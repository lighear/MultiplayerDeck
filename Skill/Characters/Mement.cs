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
                // 与原版回合刷新一致。其他角色使用固定能力也会使此按钮变灰，只有 ThisSkillUse 表示它自己用过。
                if (basic.ThisSkillUse && (ally.BasicSkill.Disposable || ally.BasicSkill.isExcept)) continue;
                basic.CoolDownNum = 0;
                basic.ThisSkillUse = false;
                basic.InActive = false;
                basic.SkillInput(ally.BasicSkill.CloneSkill());
            }
        }
    }
}
