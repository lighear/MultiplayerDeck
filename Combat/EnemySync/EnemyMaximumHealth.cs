using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace MultiplayerDeck
{
    [HarmonyPatch(typeof(Character), "GetStatUpdate")]
    internal static class EnemyMaximumHealth
    {
        private sealed class Limit { internal int Value; internal BattleSystem Battle; }
        private static readonly ConditionalWeakTable<Character, Limit> limits = new ConditionalWeakTable<Character, Limit>();

        internal static void Receive(Character character, int maximum)
        {
            if (maximum <= 0) return;
            var limit = limits.GetOrCreateValue(character);
            limit.Value = maximum;
            limit.Battle = BattleSystem.instance;
            if (character.G_get_stat != null) character.G_get_stat.maxhp = maximum;
            character.BeforeMaxHP = maximum;
        }

        private static void Apply(Character character)
        {
            if (limits.TryGetValue(character, out var limit) && limit.Battle == BattleSystem.instance && MultiplayerDeck_Plugin.IsMultiplayer &&
                !MultiplayerDeck_Plugin.IsLobbyOwner) character.G_get_stat.maxhp = limit.Value;
        }

        // Use the shared maximum before the game computes HP as a fraction of the previous maximum.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var normalize = AccessTools.Method(typeof(Character), "StatC");
            bool normalized = false;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (normalized && instruction.StoresField(AccessTools.Field(typeof(Character), "G_get_stat")))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return CodeInstruction.Call(typeof(EnemyMaximumHealth), nameof(Apply));
                }
                normalized = instruction.Calls(normalize);
            }
        }
    }
}
