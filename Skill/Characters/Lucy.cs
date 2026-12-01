using I2.Loc;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    public class S_Lucy_Multi_0 : Skill_Extended
    {
        public override void SkillUseSingle(Skill skill, List<BattleChar> targets)
        {
            var ally = targets?.FirstOrDefault();
            if (!MultiplayerDeck_Plugin.IsMultiplayer || ally == null ||
                !MultiplayerSkills.ByCharacter.TryGetValue(ally.Info.KeyData, out var keys))
            {
                BChar.MyTeam.Draw(1);
            }
            else
            {
                var team = ally.MyTeam;
                BattleSystem.DelayInput(BattleSystem.I_OtherSkillSelect(
                    keys.Select(key => Skill.TempSkill(key, ally, team)).ToList(),
                    button => team.Add(button.Myskill, true),
                    ScriptLocalization.System_SkillSelect.CreateSkill,
                    false, true, true, false, true));
            }
        }
    }

    public class S_Lucy_Multi_1 : S_Lucy_Multi_0
    {
        public override void SkillUseSingle(Skill skill, List<BattleChar> targets)
        {
            base.SkillUseSingle(skill, targets);
            BattleSystem.DelayInput(Draw());
            IEnumerator Draw()
            {
                BChar.MyTeam.Draw(2);
                yield break;
            }
        }
    }
}
