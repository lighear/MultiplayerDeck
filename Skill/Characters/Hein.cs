using GameDataEditor;
using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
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
            foreach (var ally in targets)
            {
                for (int stack = 0; stack < 2; stack++)
                    ally.BuffAdd(GDEItemKeys.Buff_B_Strangth, ally);
            }
        }

        protected override void SharedSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in targets)
                ally.Recovery = ally.GetStat.maxhp;
        }
    }
}
