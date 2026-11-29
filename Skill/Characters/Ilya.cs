using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    public class S_Ilya_Multi_0 : SkillExtended_Network
    {
        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            AddCustomNumbers(true, 0);
        }

        internal void Sheathe()
        {
            AddCustomNumbers(true, 1);
            SendSkillEffect(MySkill, null);
        }

        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            var team = BattleSystem.instance.AllyTeam;
            if (CustomNumbers[0] == 1)
            {
                team.Skills.LastOrDefault()?.ExtendedAdd("SE_Ilya_Multi_0");
            }
            else
            {
                foreach (var ally in team.AliveChars) ally.BuffAdd("B_Ilya_Multi_0", ally);
            }
        }
    }

    // 原版纳刀队列按此基类识别技能。
    public class WarmWineSheathe : SkillExtedned_IlyaP
    {
        public override void IlyaWaste() => MySkill.AllExtendeds.OfType<S_Ilya_Multi_0>().First().Sheathe();
    }

    public class WarmWineDiscard : Skill_Extended
    {
        public override void DiscardSingle(bool Click)
        {
            var copy = MySkill.CloneSkill(Perfect: true);
            copy.AllExtendeds.RemoveAll(e => e is WarmWineDiscard);
            copy.FreeUse = true;
            BattleSystem.DelayInputAfter(BattleSystem.instance.SkillRandomUseIenum(BChar, copy, false, false, false));
        }
    }

    public class B_Ilya_Multi_0 : Buff
    {
        public override void BuffStat() => PlusStat.dod = 2 * StackNum;
    }
}
