using System.Collections.Generic;
using System.Linq;
using GameDataEditor;

namespace MultiplayerDeck
{
    public class S_Leryn_Multi_0 : SkillExtended_Network
    {
        public override string DescExtended(string desc) => desc.Replace("&a", MySkill?.Master?.Info == null
            ? Loc.Text("MD_Leryn_HealingFormula") : ((int)Misc.PerToNum(BChar.GetStat.reg, 80)).ToString());

        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            AddCustomNumbers(true, (int)Misc.PerToNum(BChar.GetStat.reg, 80));
        }

        protected override void SharedSkillEffect(List<BattleChar> targets)
        {
            if (CustomNumbers[0] <= 0) return;
            foreach (var ally in targets)
            {
                var circle = ally.BuffReturn(GDEItemKeys.Buff_P_Leryn_0) as LerynMainBuff;
                if (circle == null)
                {
                    circle = ally.BuffAdd(GDEItemKeys.Buff_P_Leryn_0, MySkill?.Master ?? ally) as LerynMainBuff;
                    if (circle == null) continue;
                    circle.BarrierHP = 0; // 原版数据用 1 点标记护盾，实际数值由本技能提供。
                }
                circle.BarrierHP += CustomNumbers[0];

                circle.BuffExtended.RemoveAll(ex => ex is EquipmentBonus);
                var equipment = ally.Info.Equip.OfType<Item_Equip>().ToList();
                if (equipment.Count != 0)
                    circle.AddBuffEx(new EquipmentBonus(equipment.Random(ally.GetRandomClass().Main)));
                ally.Info.GetStatUpdate();
            }
        }

        private sealed class EquipmentBonus : Buff_Ex
        {
            internal EquipmentBonus(Item_Equip item)
            {
                PlusStat = item.ItemScript.PlusStat + item.Enchant.EnchantData.PlusStat + item.Curse.PlusStat;
                PlusPerStat = item.ItemScript.PlusPerStat + item.Enchant.EnchantData.PlusPerStat + item.Curse.PlusPerStat;
            }
        }
    }
}
