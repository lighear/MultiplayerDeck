using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System.Linq;
using HarmonyLib;
using I2.Loc;

namespace MultiplayerDeck
{
    [System.Flags]
    internal enum BarrelRelics : byte { None = 0, Toxic = 1, Flame = 2 }

    [HarmonyPatch(typeof(Buff), nameof(Buff.BuffStatUpdate))]
    internal static class SharedBarrels
    {
        private static readonly PItem.ToxicBarrel toxic = new PItem.ToxicBarrel();
        private static readonly PItem.FlameOilBarrel flame = new PItem.FlameOilBarrel();

        internal static BarrelRelics Equipped()
        {
            var barrels = BarrelRelics.None;
            foreach (var relic in PlayData.Passive)
            {
                if (relic?.ItemScript is PItem.ToxicBarrel) barrels |= BarrelRelics.Toxic;
                if (relic?.ItemScript is PItem.FlameOilBarrel) barrels |= BarrelRelics.Flame;
            }
            return barrels;
        }

        private static void Prefix(Buff __instance)
        {
            var opening = BattleSyncManager.Instance.battleStartDeckManager;
            if (opening.Barrels == BarrelRelics.None || !opening.Active || !opening.deckReceived ||
                !EnemyCombatPatches.SharesTick(__instance)) return;
            // Native callbacks check the tag and attach at most one extension of each kind.
            // BuffStatUpdate then calculates it just like a locally equipped barrel.
            if ((opening.Barrels & BarrelRelics.Toxic) != 0) toxic.BuffUpdate(__instance);
            if ((opening.Barrels & BarrelRelics.Flame) != 0) flame.BuffUpdate(__instance);
        }
    }

    [HarmonyPatch(typeof(BattleChar), "BattleUpdate")]
    internal static class SharedPoisonTiming
    {
        internal static bool SuppressSharedTicks { get; private set; }
        private static BattleChar pendingPainTarget;

        internal static BattleChar.TickInfo PeriodicDamage(BattleChar target)
        {
            bool previous = SuppressSharedTicks;
            SuppressSharedTicks = target is BattleEnemy && MultiplayerDeck_Plugin.IsMultiplayer && !MultiplayerDeck_Plugin.IsLobbyOwner;
            try { return target.TickDamageReturn(); }
            finally { SuppressSharedTicks = previous; }
        }

        private static void ApplyPeriodicDamage(BattleChar target, BattleChar.TickInfo tick)
        {
            var previous = pendingPainTarget;
            try
            {
                pendingPainTarget = tick.TickDamage > 0 && target is BattleEnemy && EnemyCombatSession.Current?.IsHost == true &&
                    target.Buffs.Any(buff => EnemyCombatPatches.SharesTick(buff) && buff.Tick() > 0) ? target : null;
                target.TickUpdate(tick);
            }
            finally { pendingPainTarget = previous; }
        }

        // Damage callbacks may cause another hit, even on the same target. Only the outer call owns this tick.
        internal static bool TakePainTarget(BattleChar target)
        {
            if (!ReferenceEquals(target, pendingPainTarget)) return false;
            pendingPainTarget = null;
            return true;
        }

        // Skills and tooltips also query Buff.Tick. Only the automatic enemy turn is host-only.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var calculate = AccessTools.Method(typeof(BattleChar), nameof(BattleChar.TickDamageReturn));
            var apply = AccessTools.Method(typeof(BattleChar), nameof(BattleChar.TickUpdate));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(calculate))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(SharedPoisonTiming), nameof(PeriodicDamage));
                }
                else if (instruction.Calls(apply))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(SharedPoisonTiming), nameof(ApplyPeriodicDamage));
                }
                yield return instruction;
            }
        }
    }

    [HarmonyPatch(typeof(BattleChar), nameof(BattleChar.Damage))]
    internal static class SharedPainNumber
    {
        // The native pain branch has its final display amount and crit flag immediately before setting HP.
        // Record them here so even the snapshot sent inside Dead() carries the killing tick.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var show = generator.DeclareLocal(typeof(bool));
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return CodeInstruction.Call(typeof(SharedPoisonTiming), nameof(SharedPoisonTiming.TakePainTarget));
            yield return new CodeInstruction(OpCodes.Stloc, show);
            var setHp = AccessTools.PropertySetter(typeof(BattleChar), nameof(BattleChar.HP));
            var display = AccessTools.Method(typeof(EffectView), nameof(EffectView.InputDamage));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(display))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Ldloc, show);
                    yield return CodeInstruction.Call(typeof(SharedPainNumber), nameof(DisplayHit));
                }
                else if (instruction.Calls(setHp))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_2).MoveLabelsFrom(instruction);
                    yield return new CodeInstruction(OpCodes.Ldarg_3);
                    yield return new CodeInstruction(OpCodes.Ldloc, show);
                    yield return CodeInstruction.Call(typeof(SharedPainNumber), nameof(ApplyHealth));
                }
                else yield return instruction;
            }
        }

        private static void DisplayHit(EffectView view, int damage, bool critical, bool ally, bool pain,
            BattleChar target, BattleChar user, bool sharedTick)
        {
            view.InputDamage(damage, critical, ally, pain);
            if (!sharedTick && !ally && MultiplayerDeck_Plugin.IsMultiplayer && user?.Info.Ally == true)
                Network.Messages.TeammateHit.Send(target, view.transform.position, damage, critical, pain);
        }

        private static void ApplyHealth(BattleChar target, int hp, int damage, bool critical, bool show)
        {
            if (show && damage > 0) EnemyCombatSession.Current?.RecordPainNumber(target, damage, critical);
            target.HP = hp;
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
