using System.Collections;
using System.Linq;
using I2.Loc;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using Step = MultiplayerDeck.Network.Messages.BossTransitionStep;

namespace MultiplayerDeck
{
    internal static class ProgramMasterSync
    {
        [HarmonyPatch(typeof(P_ProgramMaster), "HPChange")]
        private static class HalfHealth
        {
            private static bool Prefix(P_ProgramMaster __instance) => BossHealthTransitions.OnHealth(__instance,
                __instance.Phase == 1 && Misc.NumToPer(__instance.BChar.GetStat.maxhp, __instance.BChar.HP) <= 50f ? Step.Threshold : Step.None);
        }

        [HarmonyPatch(typeof(P_ProgramMaster_LucyAttack), "HPChange")]
        private static class LucyAttack
        {
            private static bool Prefix(P_ProgramMaster_LucyAttack __instance) => BossHealthTransitions.OnHealth(__instance,
                !__instance.LastAttackOnes && __instance.BChar.HP <= 0 ? Step.Threshold : Step.None);
        }

        internal static void ReceiveRecovery(BattleChar target, Step step)
        {
            // HP and maximum HP follow the snapshot. Calling Heal again here would
            // send a second, delayed heal back to the host after subsequent damage.
            bool first = step == Step.ProgramFirstRecovery;
            BattleSystem.DelayInputAfter(BattleText.InstBattleText_Co(target, first ?
                ScriptLocalization.CharText_Enemy_ProgramMaster2nd.Desc_1 : ScriptLocalization.CharText_Enemy_ProgramMaster2nd.Desc_2));
            if (first) BattleSystem.DelayInputAfter(BattleText.InstBattleText_Co(target, ScriptLocalization.CharText_Enemy_ProgramMaster2nd.Desc_3));
        }

        [HarmonyPatch(typeof(P_ProgramMaster_2nd), "Heal")]
        private static class ProgramRecovery
        {
            private static readonly AccessTools.FieldRef<P_ProgramMaster_2nd, bool> Recovered =
                AccessTools.FieldRefAccess<P_ProgramMaster_2nd, bool>("flag");
            private static readonly AccessTools.FieldRef<P_ProgramMaster_2nd, bool> Recovering =
                AccessTools.FieldRefAccess<P_ProgramMaster_2nd, bool>("flag3");

            private static void Postfix(P_ProgramMaster_2nd __instance, ref IEnumerator __result)
            {
                var session = EnemyCombatSession.Current;
                if (session != null) __result = session.IsHost ? Run(__result, __instance, session) : Enumerable.Empty<object>().GetEnumerator();
            }

            private static IEnumerator Run(IEnumerator native, P_ProgramMaster_2nd passive, EnemyCombatSession session)
            {
                bool started = Recovering(passive);
                bool first = !Recovered(passive);
                try
                {
                    if (!native.MoveNext()) yield break;
                    if (!started && Recovering(passive))
                        session.Report(passive.BChar, new EnemyChange { Kind = EnemyChangeKind.BossTransition, Key = passive.BuffData.Key,
                            BossStep = first ? Step.ProgramFirstRecovery : Step.ProgramRecovery });
                    do { yield return native.Current; } while (native.MoveNext());
                }
                finally { (native as System.IDisposable)?.Dispose(); }
            }
        }
    }
}
