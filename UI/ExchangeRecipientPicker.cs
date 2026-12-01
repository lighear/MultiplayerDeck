using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MultiplayerDeck.Network;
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
            var window = SelectSkillList.NewSelectSkillList(true, "将交换的技能交给哪位队友？",
                new List<Skill>(), null, ManaView: false, HideButtonView: false, ShowFace: false);
            active = window;
            var grid = window.Align.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(174, 172);
            window.SkillLayout.TargetType = typeof(Button);
            window.SkillLayout.Size = grid.cellSize + grid.spacing;
            foreach (var player in players)
            {
                var tile = new GameObject("ExchangeRecipient", typeof(RectTransform), typeof(Image), typeof(Button));
                tile.transform.SetParent(window.Align.transform, false);
                var button = tile.GetComponent<Button>();
                button.targetGraphic = tile.GetComponent<Image>();
                button.targetGraphic.color = new Color(.21f, .28f, .35f, .96f);
                string name = string.IsNullOrEmpty(player.userName) ? "未命名玩家" : player.userName;
                if (player.pixmap != null)
                {
                    var avatar = new GameObject("Avatar", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                    Place(avatar.rectTransform, tile.transform, new Vector2(102, 102), 18);
                    avatar.texture = player.pixmap;
                    avatar.raycastTarget = false;
                }
                else Label(window, tile.transform, StringInfo.GetNextTextElement(name), 48, 18, 82);
                Label(window, tile.transform, name, 22, -56, 40);
                button.onClick.AddListener(() =>
                {
                    if (active != window || !window.GetThisActive) return;
                    active = null;
                    window.DeleteDel(null);
                    select(player);
                });
                window.SkillLayout.Targets.Add((RectTransform)tile.transform);
                window.PSV.MainList.Add(tile);
            }
            Canvas.ForceUpdateCanvases();
        }

        private static void Label(SelectSkillList window, Transform parent, string value, float size, float y, float height)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            Place(label.rectTransform, parent, new Vector2(164, height), y);
            label.font = window.Text.font;
            label.fontSize = size;
            label.richText = false;
            label.alignment = TextAlignmentOptions.Center;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.text = value;
        }

        private static void Place(RectTransform rect, Transform parent, Vector2 size, float y)
        {
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(0, y);
        }
    }
}
