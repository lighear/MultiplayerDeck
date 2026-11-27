using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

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
}
