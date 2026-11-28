using System.Collections.Generic;
using System.Linq;
using GameDataEditor;
using I2.Loc;

namespace MultiplayerDeck
{
    internal static class MultiplayerSkills
    {
        internal const string Teamwork = "S_Lucy_Multi_0";
        internal const string TeamworkPlus = "S_Lucy_Multi_1";
        internal const string Example = "B_Lian_Multi_0";
        internal static readonly Dictionary<string, string[]> ByCharacter = new Dictionary<string, string[]>
        {
            { "Hein", new[] { "S_Hein_Multi_0", "S_Hein_Multi_1" } },
            { "Lian", new[] { "S_Lian_Multi_0" } }
        };
    }

    public class S_Lucy_Multi_0 : Skill_Extended
    {
        public override void SkillUseSingle(Skill skill, List<BattleChar> targets)
        {
            var ally = targets.FirstOrDefault();
            var team = ally.MyTeam;
            if (!MultiplayerDeck_Plugin.IsMultiplayer || ally == null ||
                !MultiplayerSkills.ByCharacter.TryGetValue(ally.Info.KeyData, out var keys))
            {
                BChar.MyTeam.Draw(1);
                return;
            }

            BattleSystem.DelayInput(BattleSystem.I_OtherSkillSelect(
                keys.Select(key => Skill.TempSkill(key, ally, team)).ToList(),
                button => team.Add(button.Myskill, true), 
                ScriptLocalization.System_SkillSelect.CreateSkill,
                false, true, true, false, true));
        }
    }

    public class S_Lucy_Multi_1 : S_Lucy_Multi_0
    {
        public override void SkillUseSingle(Skill skill, List<BattleChar> targets)
        {
            base.SkillUseSingle(skill, targets);
            BChar.MyTeam.Draw(2);
        }
    }

    public class S_Hein_Multi_0 : SkillExtended_Network
    {
        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            BChar.Damage(BChar, (int)Misc.PerToNum(BChar.GetStat.maxhp, 50f), false, Pain: true);
        }

        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            foreach (var card in BattleSystem.instance.AllyTeam.Skills)
            {
                if (card.IsDamage && !card.AllExtendeds.OfType<BoilingBlood>().Any())
                    card.ExtendedAdd("SE_Hein_Multi_0");
            }
        }
    }

    public class BoilingBlood : Skill_Extended
    {
        public override void Init()
        {
            base.Init();
            ChangedTarget = GDEItemKeys.s_targettype_all_enemy;
            // 选中时读取 ChangedTarget，实际生成命中列表时读取 MySkill.Target。
            // 只修改当前手牌的数据副本，弃牌重建时仍使用原卡的目标。
            MySkill.MySkill = MySkill.MySkill.ShallowClone();
            MySkill.MySkill.Target = new GDEs_targettypeData(ChangedTarget);
            UpdateDamage();
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            UpdateDamage();
        }

        public override void SkillUseSingle(Skill skill, List<BattleChar> targets) => UpdateDamage();

        private void UpdateDamage()
        {
            PlusSkillPerFinal.Damage = BattleSystem.instance?.EnemyTeam.AliveChars.Count == 1 ? 30 : 0;
        }
    }

    public class S_Hein_Multi_1 : SkillExtended_Network
    {
        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in BattleSystem.instance.AllyTeam.AliveChars)
            {
                for (int stack = 0; stack < 2; stack++)
                    ally.BuffAdd(GDEItemKeys.Buff_B_Strangth, ally);
            }
        }

        protected override void SharedSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in BattleSystem.instance.AllyTeam.AliveChars)
                ally.Recovery = ally.GetStat.maxhp;
        }
    }
}
