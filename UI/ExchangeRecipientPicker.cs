using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MultiplayerDeck.Network;
using GameDataEditor;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    internal static class ExchangeRecipientPicker
    {
        private static SelectSkillList active;
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Skill, RemotePlayer> previews =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Skill, RemotePlayer>();

        internal static IEnumerable<RemotePlayer> Teammates() => TogetherManager.players.Where(p =>
            p != null && TogetherManager.currentUser != null && !p.IsUser(TogetherManager.currentUser.steamUser));

        internal static ulong OnlyTeammate()
        {
            var others = Teammates().Take(2).ToArray();
            return others.Length == 1 ? others[0].steamUser.m_SteamID : 0;
        }

        internal static void Open(List<RemotePlayer> players, Skill exchanged, Action<RemotePlayer> select)
        {
            if (active != null) return;
            var team = BattleSystem.instance.AllyTeam;
            var cards = new List<Skill>();
            foreach (var player in players.Concat(new RemotePlayer[] { null }))
            {
                var card = Skill.TempSkill(GDEItemKeys.Skill_S_Lucy_0, team.LucyChar, team);
                card.MySkill.Name = player == null ? Loc.Text("MD_Exchange_Discard") : string.IsNullOrEmpty(player.userName) ? Loc.Text("MD_ExchangeRecipientPicker_Unnamed") : player.userName;
                card.MySkill.Description = player == null ? Loc.Text("MD_Exchange_Discard") : Loc.Format("MD_ExchangeRecipientPicker_Description", exchanged.MySkill.Name, card.MySkill.Name);
                card.MySkill.Target = new GDEs_targettypeData(GDEItemKeys.s_targettype_Misc);
                card.Disposable = card.NotCount = card.isExcept = false;
                card.AllExtendeds.Clear();
                if (player != null) previews.Add(card, player);
                cards.Add(card);
            }

            var window = SelectSkillList.NewSelectSkillList(true, Loc.Text("MD_ExchangeRecipientPicker_Prompt"), cards, null,
                ManaView: false, HideButtonView: false, ShowFace: false);
            active = window;
            window.BackUI.onClick.AddListener(() =>
            {
                if (active == window) active = null;
            });
            for (int i = 0; i < cards.Count; i++)
            {
                var player = i < players.Count ? players[i] : null;
                var button = cards[i].MyButton;
                button.Name.richText = false;
                button.Name.text = cards[i].MySkill.Name;
                button.SkillTypeImage.gameObject.SetActive(false);
                button.TargetText.gameObject.SetActive(false);
                button.TargetImage.gameObject.SetActive(false);
                if (player != null) SetPortrait(button.SkillImage, button.Name, player);
                // The ordinary picker also unlocks clicked skills in the collection.
                // These previews represent room members and only deliver the exchanged card.
                button.ClickDelegate = clicked =>
                {
                    if (active == null || active != window || !window.GetThisActive) return;
                    active = null;
                    window.DeleteDel(clicked);
                    select(player);
                };
            }
            window.StartCoroutine(WatchRoster(window, players, exchanged, select));
        }

        private static IEnumerator WatchRoster(SelectSkillList window, List<RemotePlayer> players, Skill exchanged, Action<RemotePlayer> select)
        {
            var lobby = TogetherManager.ActiveLobby;
            while (active == window)
            {
                yield return new WaitForSecondsRealtime(.2f);
                if (active != window) yield break;
                var others = Teammates().ToList();
                if (TogetherManager.ActiveLobby == lobby && others.Count == players.Count &&
                    players.All(p => others.Any(peer => peer.steamUser == p.steamUser))) continue;
                active = null;
                window.ForceDelete();
                if (TogetherManager.ActiveLobby != lobby) yield break;
                if (others.Count > 0) Open(others, exchanged, select);
                yield break;
            }
        }

        [HarmonyLib.HarmonyPatch(typeof(SkillToolTip), nameof(SkillToolTip.Input))]
        private static class RecipientTooltip
        {
            private static void Postfix(SkillToolTip __instance, Skill Skill)
            {
                if (!previews.TryGetValue(Skill, out var player)) return;
                __instance.Name.richText = __instance.Desc.richText = false;
                __instance.Name.text = Skill.MySkill.Name;
                __instance.Desc.text = Skill.MySkill.Description;
                __instance.TargetType.text = string.Empty;
                __instance.TargetTypeBack.gameObject.SetActive(false);
                __instance.PlusTooltip.gameObject.SetActive(false);
                SetPortrait(__instance.SkillImage, __instance.Name, player);
            }
        }

        private static void SetPortrait(Image art, TMP_Text name, RemotePlayer player)
        {
            art.enabled = false;
            var backdrop = new GameObject("CardBackground", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            backdrop.rectTransform.SetParent(art.transform, false);
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            backdrop.rectTransform.sizeDelta = Vector2.zero;
            backdrop.color = new Color(.14f, .17f, .20f);
            backdrop.raycastTarget = false;
            var portrait = new GameObject("RecipientPortrait", typeof(RectTransform), typeof(AspectRatioFitter));
            portrait.transform.SetParent(art.transform, false);
            var fitter = portrait.GetComponent<AspectRatioFitter>();
            fitter.aspectRatio = 1f;
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            if (player.pixmap != null)
            {
                var image = portrait.AddComponent<RawImage>();
                image.texture = player.pixmap;
                image.raycastTarget = false;
            }
            else
            {
                var label = portrait.AddComponent<TextMeshProUGUI>();
                label.font = name.font;
                label.fontSize = 44;
                label.richText = false;
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                label.text = StringInfo.GetNextTextElement(name.text);
            }
        }
    }
}
