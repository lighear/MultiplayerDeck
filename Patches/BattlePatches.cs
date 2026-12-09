using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using System.Linq;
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
                if (__0 && (HandLocked || EnemyCombatSession.Current?.EndingTurn == true)) __0 = false;
            }
        }

        private static bool HandLocked => IsMultiplayer && (SharedBattleEnding.SittingOut || AllyCastSession.Locked ||
            VoteManager.Instance.HasLocalPlayerVotedYes(VoteManager.VoteTheme.TurnEnd));

        [HarmonyPatch(typeof(SkillButton), nameof(SkillButton.Click))]
        private static class VotedChoiceInput
        {
            private static bool Prefix(SkillButton __instance) => !HandLocked ||
                (!SharedBattleEnding.SittingOut && __instance.ClickDelegate != null && __instance.GetComponentInParent<SelectSkillList>() != null);
        }

        [HarmonyPatch]
        private static class DefeatedItemInput
        {
            private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ItemObject), nameof(ItemObject.Use));
                yield return AccessTools.Method(typeof(ItemObject), nameof(ItemObject.PadUse));
                yield return AccessTools.Method(typeof(ItemObject), nameof(ItemObject.PadUse2));
            }
            private static bool Prefix() => !SharedBattleEnding.SittingOut;
        }

        // Same decision as SkillButton's trash icon and its redraw branch.
        private static bool DiscardOnly(Skill skill) => skill.IsWaste || skill.isExcept || skill.Master.GetStat.Stun;

        [HarmonyPatch]
        private static class VotedHandInput
        {
            private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(SkillButton), "ClickWaste");
                yield return AccessTools.Method(typeof(BattleActWindow), "KeySkillUse");
            }
            private static bool Prefix() => !HandLocked;
        }

        [HarmonyPatch(typeof(Skill), nameof(Skill.DeleteData))]
        private static class ExchangePatch
        {
            internal static SkillButton ChoosingFor;
            internal static ulong Recipient;

            private static bool Prefix(Skill __instance, bool Useskill)
            {
                var button = __instance.MyButton;
                if (!IsMultiplayer || Useskill || button == null || !button.BClickWaste || button.IsNowCasting || DiscardOnly(__instance)) return true;
                ulong recipient = button == ChoosingFor ? Recipient : ExchangeRecipientPicker.OnlyTeammate();
                if (recipient == 0 || !__instance.MyTeam.Skills.Remove(__instance)) return true;

                MessageDispatcher.Send(new ExchangeSkillMessage { TargetAccountId = recipient, Skill = __instance });
                return false;
            }
        }

        [HarmonyPatch(typeof(SkillButton), nameof(SkillButton.ClickWaste))]
        private static class ChooseExchangeRecipient
        {
            private static bool Prefix(SkillButton __instance)
            {
                if (!IsMultiplayer || __instance == ExchangePatch.ChoosingFor || __instance.CharStatView ||
                    __instance.IsNowCasting || __instance.AlreadyWasted || __instance.Myskill == null ||
                    __instance.Myskill.MyTeam.DiscardCount <= 0) return true;
                if (HandLocked) return false;
                if (DiscardOnly(__instance.Myskill)) return true;
                var others = ExchangeRecipientPicker.Teammates().ToList();
                if (others.Count == 0) return true;
                var lobby = TogetherManager.ActiveLobby;
                var skill = __instance.Myskill;
                ExchangeRecipientPicker.Open(others, skill, player =>
                {
                    if (__instance == null || __instance.Myskill != skill || __instance.IsNowCasting || HandLocked ||
                        TogetherManager.ActiveLobby != lobby || !skill.MyTeam.Skills.Contains(skill) ||
                        (player != null && !ExchangeRecipientPicker.Teammates().Any(p => p.steamUser == player.steamUser))) return;
                    ExchangePatch.ChoosingFor = __instance;
                    ExchangePatch.Recipient = player?.steamUser.m_SteamID ?? 0;
                    try { __instance.ClickWaste(); }
                    finally { ExchangePatch.ChoosingFor = null; ExchangePatch.Recipient = 0; }
                });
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
