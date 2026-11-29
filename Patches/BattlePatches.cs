using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeck_Plugin
    {
        [HarmonyPatch]
        public static class BattleStartDeckPatch
        {
            private static System.Reflection.MethodBase TargetMethod() =>
                AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(BattleSystem), "BattleStart"));

            // BattleInit can be JIT-compiled by another mod before our patches load.
            // Unity still calls MoveNext on the actual iterator for every opening.
            private static bool Prefix(ref bool __result)
            {
                if (!IsMultiplayer) return true;
                var opening = BattleSyncManager.Instance.battleStartDeckManager;
                if (!opening.Active)
                {
                    MultiplayerDeckMainUI.PreparePracticeMist();
                    BattleSyncManager.Instance.Initialize();
                    Debug.Log($"[DeckSync] Opening iterator entered: queue={BattleSystem.instance.MainQueueData?.Key} owner={IsLobbyOwner} members={TogetherManager.players.Count}");
                }
                if (!opening.Waiting) return true;
                opening.Poll();
                __result = true; // Leave the iterator at its initial yield (null) until all decks are ready.
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleSystem))]
        public static class TurnEndSyncPatch
        {
            [HarmonyPatch("TurnEnd")]
            [HarmonyPrefix]
            public static bool TurnEndPrefix(BattleSystem __instance)
            {
                if (!IsMultiplayer)
                {
                    return true;
                }

                VoteManager.Instance.Vote(VoteManager.VoteTheme.TurnEnd);
                return false;
            }

            [HarmonyPatch("ForceTurnEnd")]
            [HarmonyPostfix]
            public static void ForceTurnEndPostfix(BattleSystem __instance, ref IEnumerator __result)
            {
                if (!IsMultiplayer)
                {
                    return;
                }

                __result = ForceTurnEndIEnumerator(__result);
                IEnumerator ForceTurnEndIEnumerator(IEnumerator origin)
                {

                    VoteManager.Instance.Vote(VoteManager.VoteTheme.TurnEnd);
                    yield break;
                }
            }
        }

        [HarmonyPatch(typeof(BattleActWindow), "set_On")]
        private static class VotedHandLock
        {
            private static void Prefix(ref bool __0)
            {
                if (__0 && HandLocked) __0 = false;
            }
        }

        private static bool HandLocked => IsMultiplayer && VoteManager.Instance.HasLocalPlayerVotedYes(VoteManager.VoteTheme.TurnEnd);

        [HarmonyPatch]
        private static class VotedHandInput
        {
            private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(SkillButton), "Click");
                yield return AccessTools.Method(typeof(SkillButton), "ClickWaste");
                yield return AccessTools.Method(typeof(BattleActWindow), "KeySkillUse");
            }
            private static bool Prefix() => !HandLocked;
        }

        [HarmonyPatch(typeof(Skill), nameof(Skill.DeleteData))]
        private static class ExchangePatch
        {
            private static bool Prefix(Skill __instance, bool Useskill)
            {
                var button = __instance.MyButton;
                if (!IsMultiplayer || Useskill || button == null || !button.BClickWaste || button.IsNowCasting) return true;
                ulong recipient = BattleSyncManager.RandomOtherPlayerId();
                if (recipient == 0 || !__instance.MyTeam.Skills.Remove(__instance)) return true;

                MessageDispatcher.Send(new ExchangeSkillMessage { TargetAccountId = recipient, Skill = __instance });
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleTeam), "_DrawAction")]
        public static class DrawRequestPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(BattleTeam __instance, BattleTeam.DrawInput input, ref IEnumerator __result)
            {
                var sync = BattleSyncManager.Instance;
                if (!IsMultiplayer || IsLobbyOwner || __instance != BattleSystem.instance?.AllyTeam ||
                    !sync.battleStartDeckManager.Combined || !sync.battleStartDeckManager.Active || !sync.battleStartDeckManager.deckReceived) return true;

                __result = sync.DrawFromHost(input);
                return false;
            }
        }
    }
}
