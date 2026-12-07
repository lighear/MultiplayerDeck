using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using Step = MultiplayerDeck.Network.Messages.BossTransitionStep;

namespace MultiplayerDeck
{
    [HarmonyPatch(typeof(P_DorchiX), "HPChange")]
    internal static class DorchiSync
    {
        private static bool Prefix(P_DorchiX __instance)
        {
            int hp = __instance.BChar.HP;
            var step = __instance.Phase ? (hp <= 0 ? Step.DorchiDeath : Step.None) : (hp <= 1 ? Step.Threshold : Step.None);
            return BossHealthTransitions.OnHealth(__instance, step);
        }

        internal static void ProtectBarrier(BattleChar enemy, ref int hp)
        {
            // A late peer hit writes HP directly, bypassing invincibility. The
            // phase passive can enqueue Dead() before the barrier's HP callback.
            if (hp <= 0 && enemy is BattleEnemy && enemy.Info?.KeyData == GDEItemKeys.Enemy_S1_BossDorchiX &&
                MultiplayerDeck_Plugin.IsMultiplayer && enemy.BuffFind(GDEItemKeys.Buff_B_DorchiX_Barrier, false))
            {
                var combat = EnemyCombatSession.Current;
                if (combat != null && (combat.IsHost || !combat.Applying)) hp = 1;
            }
        }

        [HarmonyPatch(typeof(P_DorchiX), nameof(P_DorchiX.DorchiX3After))]
        private static class ForestSwordSummon
        {
            internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BattleChar, P_DorchiX> Waiting =
                new System.Runtime.CompilerServices.ConditionalWeakTable<BattleChar, P_DorchiX>();

            private static void Postfix(P_DorchiX __instance, ref System.Collections.IEnumerator __result)
            {
                if (EnemyCombatSession.Current == null) return;
                Waiting.Remove(__instance.BChar);
                Waiting.Add(__instance.BChar, __instance);
                __result = Complete(__instance.BChar, __result);
            }

            private static System.Collections.IEnumerator Complete(BattleChar boss, System.Collections.IEnumerator native)
            {
                try { while (native.MoveNext()) yield return native.Current; }
                finally { Waiting.Remove(boss); (native as IDisposable)?.Dispose(); }
            }
        }

        [HarmonyPatch]
        private static class ForestSwordBarrier
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(B_DorchiX_Barrier), nameof(B_DorchiX_Barrier.TurnEnd));
                yield return typeof(B_DorchiX_Barrier).GetInterfaceMap(typeof(IP_PlayerTurn)).TargetMethods.Single();
            }
            // The boss is temporarily alone between scheduling and creating its swords.
            private static bool Prefix(B_DorchiX_Barrier __instance) =>
                !ForestSwordSummon.Waiting.TryGetValue(__instance.BChar, out _);
        }
    }
}
