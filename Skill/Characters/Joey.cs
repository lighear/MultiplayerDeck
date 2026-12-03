using GameDataEditor;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace MultiplayerDeck
{
    public class S_Joey_Multi_0 : SkillExtended_Network
    {
        protected override void SharedSkillEffect(List<BattleChar> targets)
        {
            var potion = InventoryManager.RewardKey(GDEItemKeys.Reward_R_GetPotion).OfType<Item_Potions>().First();
            potion.IsBattleTempItem = true;
            potion.NotCount = true;
            // if (!PartyInventory.InvenM.AddNewItem(potion))
            InventoryManager.Reward(potion);
        }
    }

    public class S_Joey_Multi_1 : SkillExtended_Network
    {
        public override string DescExtended(string desc) => desc.Replace("&a", MySkill?.Master?.Info == null
            ? Loc.Text("MD_Joey_HealingFormula") : BattleChar.CalculationResult(BChar.GetStat.reg, 15, 1).ToString());

        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            AddCustomNumbers(true, BattleChar.CalculationResult(BChar.GetStat.reg, 15, 1));
        }

        protected override void SharedSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in BattleSystem.instance.AllyTeam.AliveChars)
                foreach (var buff in ally.GetBuffs(BattleChar.GETBUFFTYPE.BUFF, false))
                    ActivatedReagent.Apply(buff, CustomNumbers[0]);
        }
    }

    // 原版 PlusHealTick 按层相乘。活化药剂每个增益结算一次，增益消失时一并失效。
    internal sealed class ActivatedReagent : Buff_Ex
    {
        private int healing;

        private static ActivatedReagent Find(Buff buff) =>
            buff.BuffExtended.Find(ex => ex is ActivatedReagent) as ActivatedReagent;

        internal static void Apply(Buff buff, int amount)
        {
            var bonus = Find(buff);
            if (bonus == null)
            {
                bonus = new ActivatedReagent();
                buff.AddBuffEx(bonus);
            }
            bonus.healing += amount;
        }

        [HarmonyPatch(typeof(Buff), nameof(Buff.Tick))]
        private static class HealingTick
        {
            private static void Postfix(Buff __instance, ref int __result)
            {
                __result -= Find(__instance)?.healing ?? 0;
            }
        }

        [HarmonyPatch(typeof(Buff), nameof(Buff.DotHealView))]
        private static class HealPreview
        {
            private static void Postfix(Buff __instance, ref int __result)
            {
                __result += Find(__instance)?.healing ?? 0;
            }
        }

        [HarmonyPatch(typeof(Buff), nameof(Buff.DescInit))]
        private static class Tooltip
        {
            private static void Postfix(Buff __instance, ref string __result)
            {
                var bonus = Find(__instance);
                if (bonus != null)
                    __result += "\n" + string.Format(I2.Loc.ScriptLocalization.UI_Battle_Buff.TickHeal, bonus.healing);
            }
        }
    }
}
