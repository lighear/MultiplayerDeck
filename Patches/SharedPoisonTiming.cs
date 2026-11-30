using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System.Linq;
using HarmonyLib;
using I2.Loc;

namespace MultiplayerDeck
{
    [HarmonyPatch(typeof(BattleChar), "BattleUpdate")]
    internal static class SharedPoisonTiming
    {
        internal static bool SuppressSharedTicks { get; private set; }

        internal static BattleChar.TickInfo PeriodicDamage(BattleChar target)
        {
            bool previous = SuppressSharedTicks;
            SuppressSharedTicks = target is BattleEnemy && MultiplayerDeck_Plugin.IsMultiplayer && !MultiplayerDeck_Plugin.IsLobbyOwner;
            try { return target.TickDamageReturn(); }
            finally { SuppressSharedTicks = previous; }
        }

        // Skills and tooltips also query Buff.Tick. Only the automatic enemy turn is host-only.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var calculate = AccessTools.Method(typeof(BattleChar), nameof(BattleChar.TickDamageReturn));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(calculate))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(SharedPoisonTiming), nameof(PeriodicDamage));
                }
                yield return instruction;
            }
        }
    }

    // Keep the game's per-layer formulas in both the damage path and the two tooltip paths.
    [HarmonyPatch]
    internal static class SharedTickStats
    {
        // BuffTooltip and SkillView share this formatter. Preserve custom descriptions and
        // replace only the localized lines that vanilla generated from the live caster.
        [HarmonyPatch(typeof(Buff), nameof(Buff.BuffDes))]
        private static class Tooltip
        {
            private static void Postfix(Buff buff, ref string __result)
            {
                var replica = EnemyCombatSession.Current?.Buffs;
                if (replica == null || !(buff.BChar is BattleEnemy) || !buff.StackInfo.Any(s => replica.Layer(s) != null)) return;
                var effect = buff.BuffData.Tick;
                if (effect == null) return;
                int nativeDamage = 0, nativeHealing = 0, sharedHealing = 0;
                foreach (var layer in buff.StackInfo)
                {
                    nativeDamage += BattleChar.CalculationResult(layer.UseState.GetStat.atk, effect.DMG_Per, effect.DMG_Base + buff.PlusDamageTick);
                    nativeHealing += BattleChar.CalculationResult(layer.UseState.GetStat.reg, effect.HEAL_Per, effect.HEAL_Base + buff.PlusHealTick);
                    sharedHealing += BattleChar.CalculationResult(Healing(layer), effect.HEAL_Per, effect.HEAL_Base + buff.PlusHealTick);
                }
                __result = ReplaceLine(__result, ScriptLocalization.UI_Battle_Buff.TickDamage, nativeDamage, buff.DotDMGView());
                __result = ReplaceLine(__result, ScriptLocalization.UI_Battle_Buff.TickHeal, nativeHealing, sharedHealing);
            }

            private static string ReplaceLine(string text, string format, int before, int after)
            {
                if (before == after) return text;
                string replacement = after > 0 ? "\n" + string.Format(format, after) : "";
                return before > 0 ? text.Replace("\n" + string.Format(format, before), replacement) : text + replacement;
            }
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "Tick", "DotDMGView", "DotHealView" })
                yield return AccessTools.Method(typeof(Buff), name);
        }

        private static float Attack(StackBuff layer) => EnemyCombatSession.Current?.Buffs.Layer(layer)?.Attack ?? layer.UseState.GetStat.atk;
        private static float Healing(StackBuff layer) => EnemyCombatSession.Current?.Buffs.Layer(layer)?.Healing ?? layer.UseState.GetStat.reg;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            for (int i = 0; i + 2 < code.Count; ++i)
            {
                if (!code[i].LoadsField(AccessTools.Field(typeof(StackBuff), "UseState")) ||
                    !code[i+1].Calls(AccessTools.PropertyGetter(typeof(BattleChar), "GetStat"))) continue;
                bool attack = code[i+2].LoadsField(AccessTools.Field(typeof(Stat), "atk"));
                if (!attack && !code[i+2].LoadsField(AccessTools.Field(typeof(Stat), "reg"))) continue;
                code[i].opcode = OpCodes.Call;
                code[i].operand = AccessTools.Method(typeof(SharedTickStats), attack ? nameof(Attack) : nameof(Healing));
                code[i+1].opcode = code[i+2].opcode = OpCodes.Nop;
                code[i+1].operand = code[i+2].operand = null;
            }
            return code;
        }
    }
}
