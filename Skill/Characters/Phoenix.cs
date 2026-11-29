using GameDataEditor;
using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    public class S_Phoenix_Multi_0 : SkillExtended_Network
    {
        public override bool Terms() => PartyInventory.InvenM.FindItem(GDEItemKeys.Item_Consume_Bread) > 0;

        public override void SkillUseSingle(Skill skill, List<BattleChar> targets)
        {
            if (Terms()) base.SkillUseSingle(skill, targets);
        }

        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            PartyInventory.InvenM.DelItem(GDEItemKeys.Item_Consume_Bread, 1);
            Eat(BChar);
        }

        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            var ally = BattleSystem.instance.AllyTeam.AliveChars.OrderBy(c => (float)c.HP / c.GetStat.maxhp).FirstOrDefault();
            if (ally != null) Eat(ally);
        }

        private static void Eat(BattleChar ally)
        {
            if (ally.Info.Passive is P_Phoenix phoenix) phoenix.Eat();
            else if (ally.Info.Passive is P_PhoenixV2 phoenixV2) phoenixV2.Eat();
            else ally.Heal(BattleSystem.instance.DummyChar, (int)Misc.PerToNum(ally.GetStat.maxhp, 20), false, true, null);
        }
    }
}
