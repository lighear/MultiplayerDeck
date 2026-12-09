using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace MultiplayerDeck
{
    internal static class PartySpectator
    {
        internal static bool IsAutomaticVote(VoteManager.VoteTheme theme) =>
            theme == VoteManager.VoteTheme.TurnEnd && SharedBattleEnding.SittingOut;

        internal static void Tick()
        {
            if (!SharedBattleEnding.SittingOut) return;
            if (UIManager.NowActiveUI is SelectSkillList picker && !picker.Destoryed) picker.ForceDelete();
            var votes = VoteManager.Instance;
            if (votes.HasActiveVote(VoteManager.VoteTheme.TurnEnd) && !votes.HasLocalPlayerVotedYes(VoteManager.VoteTheme.TurnEnd))
                votes.Vote(VoteManager.VoteTheme.TurnEnd);
        }

        // A defeated party still acknowledges countdowns and advances waves on the host.
        // It has no living targets and must not run an enemy attack or draw a new hand.
        internal static IEnumerator RunTurn(BattleSystem battle)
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

        [HarmonyPatch]
        private static class DefeatedItemInput
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ItemObject), nameof(ItemObject.Use));
                yield return AccessTools.Method(typeof(ItemObject), nameof(ItemObject.PadUse));
                yield return AccessTools.Method(typeof(ItemObject), nameof(ItemObject.PadUse2));
            }
            private static bool Prefix() => !SharedBattleEnding.SittingOut;
        }
    }
}
