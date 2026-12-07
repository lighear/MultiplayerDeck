using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace MultiplayerDeck
{
    // These vanilla reactions read the caster's stats again after another player acts.
    // That investigator need not exist in the local party.
    [HarmonyPatch]
    internal static class EnemyBuffCasterStats
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(B_Ilya_4_T), "Buffadded");
            yield return AccessTools.Method(typeof(B_TW_Red_3_T), "Buffadded");
            var iterator = typeof(B_Trisha_7).GetNestedTypes(AccessTools.all).Single(t => t.Name.StartsWith("<Damage>"));
            yield return AccessTools.Method(iterator, "MoveNext");
            var draw = typeof(B_Leryn_6).GetNestedTypes(AccessTools.all).Single(t => t.Name.StartsWith("<Draw>"));
            yield return AccessTools.Method(draw, "MoveNext");
            yield return AccessTools.Method(typeof(B_Leryn_6), nameof(B_Leryn_6.DescExtended));
            yield return AccessTools.Method(typeof(B_SilverStein_13_T), "DamageChange_Hit_sumoperation");
            yield return AccessTools.Method(typeof(B_Queen_4_T), "BuffStat");
            yield return AccessTools.Method(typeof(B_Queen_6), "Init");
        }

        private static float FirstAttack(Buff b) => Remote(b, false)?.Attack ?? b.Usestate_F.GetStat.atk;
        private static float LastAttack(Buff b) => Remote(b, true)?.Attack ?? b.Usestate_L.GetStat.atk;
        private static float FirstHealing(Buff b) => Remote(b, false)?.Healing ?? b.Usestate_F.GetStat.reg;
        private static float LastHealing(Buff b) => Remote(b, true)?.Healing ?? b.Usestate_L.GetStat.reg;
        private static Network.Messages.EnemyChange Remote(Buff b, bool last) =>
            b.BChar is BattleEnemy && b.StackNum > 0 ? EnemyCombatSession.Current?.Buffs.RemoteLayer(b.StackInfo[last ? b.StackNum - 1 : 0]) : null;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var first = AccessTools.PropertyGetter(typeof(Buff), "Usestate_F");
            var last = AccessTools.PropertyGetter(typeof(Buff), "Usestate_L");
            var stats = AccessTools.PropertyGetter(typeof(BattleChar), "GetStat");
            for (int i = 0; i + 2 < code.Count; i++)
            {
                bool fromLast = code[i].Calls(last);
                if ((!fromLast && !code[i].Calls(first)) || !code[i + 1].Calls(stats) ||
                    code[i + 2].opcode != OpCodes.Ldfld || !(code[i + 2].operand is FieldInfo field)) continue;
                string getter;
                if (field.Name == nameof(Stat.atk)) getter = fromLast ? nameof(LastAttack) : nameof(FirstAttack);
                else if (field.Name == nameof(Stat.reg)) getter = fromLast ? nameof(LastHealing) : nameof(FirstHealing);
                else continue;
                code[i].opcode = OpCodes.Call;
                code[i].operand = AccessTools.Method(typeof(EnemyBuffCasterStats), getter);
                // Retain Harmony labels and exception boundaries at the original positions.
                code[i + 1].opcode = code[i + 2].opcode = OpCodes.Nop;
                code[i + 1].operand = code[i + 2].operand = null;
            }
            return code;
        }
    }
}
