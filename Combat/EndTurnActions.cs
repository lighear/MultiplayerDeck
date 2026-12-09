using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace MultiplayerDeck
{
    internal static class EndTurnActions
    {
        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.EnemyTurn))]
        private static class EndButton
        {
            private static void Prefix(BattleSystem __instance, bool EndButton)
            {
                var session = EnemyCombatSession.Current;
                if (EndButton && session != null)
                {
                    session.EndActionStart = __instance.AllyTeam.TurnActionNum;
                    session.EndingTurn = true;
                }
            }
        }

        // A defeated party still acknowledges countdowns and advances waves on the host.
        // It has no living targets and must not run an enemy attack or draw a new hand.
        internal static IEnumerator SpectatorTurn(BattleSystem battle)
        {
            var session = EnemyCombatSession.Current;
            int turn = battle.TurnNum;
            session.EndingTurn = true;
            yield return session.WaitForActions(turn, int.MaxValue, true);
            if (!SharedBattleEnding.SittingOut) yield break;
            battle.CastSkills.Clear();
            battle.EnemyCastSkills.Clear();
            battle.NowEndedTurn = false;
            yield return battle.TurnUpdate();
            if (!SharedBattleEnding.SittingOut) yield break;
            foreach (var effect in battle.IReturn<IP_PlayerTurn>().OfType<Buff>().Where(b => !b.BChar.Info.Ally).ToArray())
                if (!effect.DestroyBuff) ((IP_PlayerTurn)effect).Turn();
            // Turn can queue spawns. Turn1 inspects their result (Azar's two guards).
            while (SharedBattleEnding.SittingOut && (battle.ListWait || battle.DelayWait)) yield return null;
            if (!SharedBattleEnding.SittingOut) yield break;
            foreach (var effect in battle.IReturn<IP_PlayerTurn_1>().OfType<Buff>().Where(b => !b.BChar.Info.Ally).ToArray())
                if (!effect.DestroyBuff) ((IP_PlayerTurn_1)effect).Turn1();
            BattleSyncManager.Instance.FinishTurnDraws();
            yield return session.WaitForActions(battle.TurnNum, int.MinValue, false);
            session.EndingTurn = false;
            if (SharedBattleEnding.SittingOut) VoteManager.Instance.StartVote(VoteManager.VoteTheme.TurnEnd);
        }

        [HarmonyPatch(typeof(BattleSystem), "EnemyTurn", MethodType.Enumerator)]
        private static class Countdown
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var ally = AccessTools.Method(typeof(BattleSystem), nameof(BattleSystem.AllyCastingSkillUse));
                var enemy = AccessTools.Method(typeof(BattleSystem), nameof(BattleSystem.EnemyActionScene));
                foreach (var op in instructions)
                {
                    if (op.Calls(ally) || op.Calls(enemy))
                    {
                        op.operand = AccessTools.Method(typeof(Countdown), op.Calls(ally) ? nameof(Ally) : nameof(Enemy));
                        op.opcode = System.Reflection.Emit.OpCodes.Call;
                    }
                    yield return op;
                }
            }

            private static IEnumerator Ally(BattleSystem battle, CastingSkill card, bool wait) =>
                BeforeAction(battle, battle.AllyCastingSkillUse(card, wait));

            private static IEnumerator Enemy(BattleSystem battle, CastingSkill card, bool wait) =>
                BeforeAction(battle, battle.EnemyActionScene(card, wait));

            private static IEnumerator BeforeAction(BattleSystem battle, IEnumerator native)
            {
                var session = EnemyCombatSession.Current;
                if (session != null && battle.NowEndedTurn)
                    yield return session.WaitForActions(battle.TurnNum, battle.AllyTeam.TurnActionNum - session.EndActionStart, false);
                if (!SharedBattleEnding.SittingOut) yield return native;
            }
        }

        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.TurnUpdate))]
        private static class WaveArrival
        {
            private static void Postfix(BattleSystem __instance, ref IEnumerator __result)
            {
                var session = EnemyCombatSession.Current;
                var queue = __instance.MainQueueData;
                if (session != null && (queue.Wave2.Count > 0 || queue.Wave3.Count > 0))
                    __result = WaitForRoster(__instance, session, __result);
            }

            private static IEnumerator WaitForRoster(BattleSystem battle, EnemyCombatSession session, IEnumerator turn)
            {
                yield return turn;
                if (session.IsHost) session.WaveReadyTurn = battle.TurnNum;
                else
                    while (EnemyCombatSession.Current == session && !battle.BattleEndBool && session.WaveReadyTurn < battle.TurnNum)
                        yield return null;
            }
        }

        [HarmonyPatch(typeof(BattleSystem), "MyTurn", MethodType.Enumerator)]
        private static class OpenTurn
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var enemyTurn = AccessTools.Method(typeof(BattleSystem), nameof(BattleSystem.EnemyTurn));
                foreach (var op in instructions)
                {
                    if (op.Calls(enemyTurn))
                    {
                        op.operand = AccessTools.Method(typeof(OpenTurn), nameof(WhenReady));
                        op.opcode = System.Reflection.Emit.OpCodes.Call;
                    }
                    yield return op;
                }
            }

            private static IEnumerator WhenReady(BattleSystem battle, bool endButton)
            {
                var session = EnemyCombatSession.Current;
                if (session != null && session.EndingTurn)
                {
                    yield return session.WaitForActions(battle.TurnNum, int.MinValue, false);
                    session.EndingTurn = false;
                }
                yield return battle.EnemyTurn(endButton);
            }
        }

        [HarmonyPatch(typeof(BattleSystem), "MyTurn")]
        private static class NextTurn
        {
            private static void Postfix(BattleSystem __instance, ref IEnumerator __result)
            {
                var session = EnemyCombatSession.Current;
                if (session != null && __instance.TurnNum > 0)
                    __result = SharedBattleEnding.SittingOut ? SpectatorTurn(__instance) : AfterActions(session, __instance.TurnNum, __result);
            }

            private static IEnumerator AfterActions(EnemyCombatSession session, int turn, IEnumerator native)
            {
                yield return session.WaitForActions(turn, int.MaxValue, true);
                yield return native;
            }
        }

    }
}
