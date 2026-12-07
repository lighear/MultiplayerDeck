using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using Step = MultiplayerDeck.Network.Messages.BossTransitionStep;

namespace MultiplayerDeck
{
    internal static class BomberClownSync
    {
        internal static void Receive(P_BombClown_0 clown, Step step)
        {
            if (step == Step.ClownBomb)
            {
                clown.Phase = true;
                BattleSystem.DelayInputAfter(clown.PhaseBombAdd());
            }
            else if (step == Step.ClownSecondBomb)
            {
                clown.Phase2 = true;
                BattleSystem.DelayInputAfter(clown.PhaseBombAdd2());
            }
        }

        [HarmonyPatch]
        private static class ClownBombs
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(P_BombClown_0), "PhaseBombAdd");
                yield return AccessTools.Method(typeof(P_BombClown_0), "PhaseBombAdd2");
            }

            private static bool Prefix(P_BombClown_0 __instance, MethodBase __originalMethod, ref IEnumerator __result)
            {
                var session = EnemyCombatSession.Current;
                if (session == null) return true;
                if (session.IsHost)
                {
                    var step = __originalMethod.Name == nameof(P_BombClown_0.PhaseBombAdd) ? Step.ClownBomb : Step.ClownSecondBomb;
                    session.Report(__instance.BChar, new EnemyChange { Kind = EnemyChangeKind.BossTransition,
                        Key = __instance.BuffData.Key, BossStep = step });
                    return true;
                }
                if (session.Applying) return true;
                __result = Enumerable.Empty<object>().GetEnumerator();
                return false;
            }
        }
    }
}
