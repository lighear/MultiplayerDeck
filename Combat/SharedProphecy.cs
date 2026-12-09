using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using GameDataEditor;
using I2.Loc;

namespace MultiplayerDeck
{
    internal static class SharedProphecy
    {
        private delegate List<Skill> OfferCards(BattleChar priest, Predicate<Skill> filter, bool onlyFilter);
        private static readonly OfferCards Offer = (OfferCards)Delegate.CreateDelegate(typeof(OfferCards),
            AccessTools.Method(typeof(P_Priest), "Oracle"));
        private static readonly System.Reflection.FieldInfo DiscardFlag = AccessTools.Field(typeof(P_Priest), "_isClickDiscard");
        private static readonly ConditionalWeakTable<SelectSkillList, Choice> Windows = new ConditionalWeakTable<SelectSkillList, Choice>();
        private static Choice creating;
        private static SelectSkillList oracleWindow;
        internal static bool Choosing => oracleWindow != null && oracleWindow.isActiveAndEnabled &&
            UIManager.NowActiveUI == oracleWindow;
        private static Skill granted;
        private static BattleSystem waitingBattle;
        internal static bool WaitingForParty => waitingBattle != null && waitingBattle == BattleSystem.instance &&
            BattleSyncManager.Instance.WaitingForTurnDraws;

        private sealed class Choice
        {
            internal List<Skill> Offers;
            internal List<Skill> Previews;
            internal List<Skill> NativeButtons;
            internal bool FromTeammate;
            internal bool Busy, Retry;
        }

        [HarmonyPatch(typeof(P_Priest), nameof(P_Priest._Oracle))]
        private static class Prophecy
        {
            private static bool Prefix(BattleChar MainChar, bool isClickDiscard, SkillButton.SkillClickDel PlusDel,
                Predicate<Skill> filter, bool OnlyFilter, ref IEnumerator __result)
            {
                if (!BattleSyncManager.Instance.SharedPilesActive) return true;
                __result = Select(() => Offer(MainChar, filter, OnlyFilter), isClickDiscard, PlusDel);
                return false;
            }
        }

        internal static IEnumerator FromTeammate(int priestLevel)
        {
            return Select(() =>
            {
                var team = BattleSystem.instance.AllyTeam;
                int count = priestLevel >= 4 ? 4 : priestLevel >= 3 ? 3 : 2;
                var pool = team.Skills_Deck.ToList();
                foreach (var ally in team.AliveChars)
                {
                    if (count < pool.Count && ally.BuffFind(GDEItemKeys.Buff_B_Priest_8_S))
                    {
                        ally.BuffReturn(GDEItemKeys.Buff_B_Priest_8_S).SelfStackDestroy();
                        count++;
                    }
                }
                var result = new List<Skill>();
                while (result.Count < count && pool.Count > 0)
                {
                    var card = pool.Random(BattleRandom.PriestDraw);
                    pool.Remove(card);
                    result.Add(card);
                }
                return result;
            }, false, null, fromTeammate: true);
        }

        private static IEnumerator Select(Func<List<Skill>> offerCards, bool discard, SkillButton.SkillClickDel extra,
            bool fromTeammate = false)
        {
            var battle = BattleSystem.instance;
            var team = battle.AllyTeam;
            // Turn-start prophecy is queued by IP_PlayerTurn. An effect invoked inside an
            // unfinished local draw must still be able to complete the draw that triggered it.
            if (BattleSyncManager.Instance.WaitingForTurnDraws)
            {
                waitingBattle = battle;
                try
                {
                    while (battle == BattleSystem.instance && !battle.BattleEndBool &&
                        BattleSyncManager.Instance.WaitingForTurnDraws) yield return null;
                }
                finally { if (waitingBattle == battle) waitingBattle = null; }
            }
            if (battle != BattleSystem.instance || battle.BattleEndBool) yield break;
            List<Skill> offers = null;
            do
            {
                yield return battle.StartCoroutine(team.DrawCheck());
                if (offers == null || offers.Count == 0) offers = offerCards();
                if (offers.Count == 0) yield break;
                var choice = new Choice { Offers = offers, FromTeammate = fromTeammate };
                SkillButton.SkillClickDel clicked = button =>
                {
                    DiscardFlag.SetValue(null, discard);
                    extra?.Invoke(button);
                    P_Priest.Del(button);
                };
                var menu = BattleSystem.I_OtherSkillSelect(offers, clicked, ScriptLocalization.CharText_Pressel.OracleDraw);
                // Register just the native picker created by this iterator, including counting-card previews.
                while (true)
                {
                    creating = choice;
                    bool more;
                    try { more = menu.MoveNext(); }
                    finally { creating = null; }
                    if (!more) break;
                    yield return menu.Current;
                }
                if (!choice.Retry) yield break;
                offers = offers.Where(card => team.Skills_Deck.Any(s =>
                    SkillSerializer.Matches(s, SkillSerializer.SkillToDTO(card)))).ToList();
            } while (battle == BattleSystem.instance);
        }

        [HarmonyPatch(typeof(SelectSkillList), nameof(SelectSkillList.NewSelectSkillList))]
        private static class OpenPicker
        {
            private static void Postfix(SelectSkillList __result, List<Skill> Skills, string Desc)
            {
                if (Desc == ScriptLocalization.CharText_Pressel.OracleDraw) oracleWindow = __result;
                if (creating == null) return;
                // 原版所有选牌窗口共用 ButtonList，另一个窗口可以替换或清空它。
                creating.Previews = Skills.ToList();
                creating.NativeButtons = Skills;
                Windows.Add(__result, creating);
            }
        }

        [HarmonyPatch(typeof(SkillButton), nameof(SkillButton.Click))]
        private static class PickCard
        {
            private static bool Prefix(SkillButton __instance)
            {
                if (granted != null || __instance.ClickDelegate == null) return true;
                var window = __instance.GetComponentInParent<SelectSkillList>();
                if (window == null || !Windows.TryGetValue(window, out var choice)) return true;
                if (choice.Busy) return false;
                if (!choice.FromTeammate && __instance.Myskill.AllExtendeds.Any(e => !e.ButtonSelectTerms())) return false;
                int index = choice.Previews.IndexOf(__instance.Myskill);
                if (index < 0 || index >= choice.Offers.Count) return false;
                var card = choice.Offers[index];
                if (!BattleSyncManager.Instance.SharedPilesActive || BattleSystem.instance.AllyTeam.CantDraw)
                {
                    if (!choice.FromTeammate) return true;
                    choice.Busy = true;
                    ConfirmDraw();
                    return false;
                }
                choice.Busy = true;
                BattleSystem.instance.StartCoroutine(BattleSyncManager.Instance.ClaimProphecy(card, found =>
                {
                    if (!found)
                    {
                        choice.Retry = true;
                        if (window != null) window.DeleteDel(__instance);
                        return;
                    }
                    granted = card;
                    try
                    {
                        if (__instance != null && window != null)
                        {
                            if (choice.FromTeammate) ConfirmDraw();
                            else __instance.Click();
                        }
                    }
                    finally
                    {
                        // A different mod can close the window while the host confirms the draw.
                        if (granted != null) card.MyTeam.Add(card, false);
                        granted = null;
                    }
                }));
                return false;

                void ConfirmDraw()
                {
                    // 天眼选的是要抽的牌，即使它当前不能打出也应允许选择。
                    // 保留原版关闭窗口、预见抽牌和图鉴回调，包括倒计时牌的预览映射。
                    var previous = SelectSkillList.ButtonList;
                    SelectSkillList.ButtonList = choice.Previews;
                    try { __instance.ClickDelegate(__instance); }
                    finally
                    {
                        if (SelectSkillList.ButtonList == choice.Previews)
                        {
                            SelectSkillList.ButtonList = previous;
                            if (previous == choice.NativeButtons) previous.Clear();
                        }
                    }
                }
            }
        }

        [HarmonyPatch(typeof(BattleTeam), nameof(BattleTeam.ForceDraw), typeof(Skill), typeof(List<BattleTeam.DrawInput>))]
        private static class DrawGrantedCard
        {
            private static bool Prefix(BattleTeam __instance, Skill skill, List<BattleTeam.DrawInput> input)
            {
                if (granted == null || skill != granted) return true;
                granted = null;
                BattleSystem.instance.StartCoroutine(Add());
                return false;

                IEnumerator Add()
                {
                    yield return BattleSystem.instance.StartCoroutine(__instance._Add(skill, NotDraw: false));
                    __instance.DeckDrawAni();
                    foreach (var callback in input) callback?.Invoke(skill);
                    yield return __instance.DrawCheck();
                }
            }
        }
    }
}
