using GameDataEditor;
using System.Collections.Generic;

namespace MultiplayerDeck
{
    public class S_ShadowPriest_Multi_0 : SkillExtended_Network
    {
        public override string DescExtended(string desc) => desc.Replace("&a", MySkill?.Master?.Info == null
            ? Loc.Text("MD_ShadowPriest_AttackFormula") : BattleChar.CalculationResult(BChar.GetStat.atk, 35, 5).ToString());

        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            int heal = BattleChar.CalculationResult(BChar.GetStat.atk, 35, 5);
            var thurible = PartyInventory.InvenM.ReturnItem(GDEItemKeys.Item_Active_ShadowPriest_Thurible) as Item_Active;
            if (thurible != null && thurible.ChargeNow == 2)
            {
                thurible.ChargeNow--;
                heal *= 2;
            }
            AddCustomNumbers(true, heal);
        }

        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in targets)
                ally.Heal(BattleSystem.instance.DummyChar, CustomNumbers[0], false, false, new BattleChar.ChineHeal());
        }
    }
}
