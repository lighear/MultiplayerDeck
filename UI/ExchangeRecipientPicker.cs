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

        internal static IEnumerable<RemotePlayer> Teammates() => TogetherManager.players.Where(p =>
            TogetherManager.currentUser != null && !p.IsUser(TogetherManager.currentUser.steamUser));

        internal static ulong OnlyTeammate()
        {
            var others = Teammates().Take(2).ToArray();
            return others.Length == 1 ? others[0].steamUser.m_SteamID : 0;
        }

        internal static void Open(List<RemotePlayer> players, Action<RemotePlayer> select)
        {
            if (active != null) return;
            var team = BattleSystem.instance.AllyTeam;
            var cards = new List<Skill>();
            foreach (var player in players)
            {
                var card = Skill.TempSkill(GDEItemKeys.Skill_S_Lucy_0, team.LucyChar, team);
                card.MySkill.Name = string.IsNullOrEmpty(player.userName) ? "未命名玩家" : player.userName;
                card.MySkill.Description = "";
                card.AllExtendeds.Clear();
                cards.Add(card);
            }

            var window = SelectSkillList.NewSelectSkillList(true, "选择交给的队友。", cards, null,
                ManaView: false, HideButtonView: false, ShowFace: false);
            active = window;
            window.BackUI.onClick.AddListener(() =>
            {
                if (active == window) active = null;
            });
            for (int i = 0; i < cards.Count; i++)
            {
                var player = players[i];
                var button = cards[i].MyButton;
                button.Name.richText = false;
                button.Name.text = cards[i].MySkill.Name;
                button.SkillTypeImage.gameObject.SetActive(false);
                button.TargetText.gameObject.SetActive(false);
                button.TargetImage.gameObject.SetActive(false);
                SetPortrait(button, player);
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
            window.StartCoroutine(WatchRoster(window, players, select));
        }

        private static IEnumerator WatchRoster(SelectSkillList window, List<RemotePlayer> players, Action<RemotePlayer> select)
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
                if (others.Count == 1) select(others[0]);
                else if (others.Count > 1) Open(others, select);
                yield break;
            }
        }

        private static void SetPortrait(SkillButton button, RemotePlayer player)
        {
            var art = button.SkillImage;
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
                label.font = button.Name.font;
                label.fontSize = 44;
                label.richText = false;
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                label.text = StringInfo.GetNextTextElement(button.Myskill.MySkill.Name);
            }
        }
    }
}
