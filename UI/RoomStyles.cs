using UnityEngine;
using System.Linq;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private GUIStyle actionTitle, actionCount, noticeTitle, noticeDetail;
        private static readonly Color amber = new Color(1f, .83f, .49f);
        private static readonly Color mint = new Color(.58f, .91f, .86f);
        private static readonly Color ink = new Color(.08f, .13f, .18f);

        private static GUIStyle Caption(int size, Color color, bool bold = false)
        {
            return new GUIStyle(GUI.skin.label) {
                fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft, padding = new RectOffset(),
                clipping = TextClipping.Clip, normal = { textColor = color }
            };
        }

        private static void Fill(Rect rect, Color color, float radius)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
        }

        private void DrawReadyAction()
        {
            var rect = GUILayoutUtility.GetRect(1f, 44f, GUILayout.ExpandWidth(true));
            bool ready = RoomDeparture.AmReady;
            bool enabled = RoomDeparture.CanToggle;
            bool hover = rect.Contains(Event.current.mousePosition);
            var accent = ready ? mint : amber;
            if (!enabled) accent = new Color(.55f, .60f, .63f);
            else if (hover) accent = Color.Lerp(accent, Color.white, .22f);
            Fill(rect, accent, 5f);
            if (ready) Fill(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2),
                hover ? new Color(.15f, .29f, .31f) : new Color(.11f, .23f, .26f), 4f);
            actionTitle.normal.textColor = ready ? accent : ink;
            GUI.Label(new Rect(rect.x + 16f, rect.y, rect.width - 110f, rect.height),
                ready ? "已准备 · 点击撤销" : "准备出发", actionTitle);
            int count = TogetherManager.players.Count(p => RoomDeparture.Progress(p) >= MemberProgress.Ready);
            var badge = new Rect(rect.xMax - 84f, rect.center.y - 12f, 72f, 24f);
            Fill(badge, new Color(.07f, .12f, .16f, ready ? .85f : .94f), 12f);
            GUI.Label(badge, count + " / " + TogetherManager.players.Count, actionCount);
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) RoomDeparture.ToggleReady();
            GUI.enabled = previous;
        }

        private void DrawStatusNotice()
        {
            if (Event.current.type != EventType.Repaint) return;
            string title = RoomDeparture.Status, detail = RoomDeparture.StatusDetail;
            Color accent = mint;
            if (FieldBattleLaunch.WaitingForChoice)
            {
                title = "队友已发起战斗";
                detail = "完成当前选择后自动加入";
                accent = amber;
            }
            else if (BattleSyncManager.Instance.battleStartDeckManager.Waiting)
            {
                title = "等待同步牌库";
                detail = "全员入场并合并牌库后发牌";
            }
            else if (title == null) return;
            else if (RoomDeparture.Choosing) accent = amber;

            float scale = Mathf.Clamp(Screen.height / 760f, .88f, 1.6f);
            noticeTitle.fontSize = Mathf.RoundToInt(20f * scale);
            noticeDetail.fontSize = Mathf.RoundToInt(14f * scale);
            float width = Mathf.Min(Screen.width - 12f, Mathf.Max(noticeTitle.CalcSize(new GUIContent(title)).x,
                noticeDetail.CalcSize(new GUIContent(detail)).x) + 48f * scale);
            float height = 58f * scale;
            var card = new Rect((Screen.width - width) / 2f, 8f * scale, width, height);
            Fill(new Rect(card.x, card.y + 2, width, height), new Color(.03f, .05f, .1f, .48f), 7f);
            Fill(card, Color.Lerp(ink, accent, .48f), 7f);
            Fill(new Rect(card.x + 1, card.y + 1, width - 2, height - 2), new Color(.085f, .14f, .20f, .98f), 6f);
            Fill(new Rect(card.x + 9f * scale, card.y + 10f * scale, 3f * scale, height - 20f * scale), accent, 2f);
            float x = card.x + 23f * scale;
            noticeTitle.normal.textColor = accent;
            GUI.Label(new Rect(x, card.y + 5f * scale, width - 28f * scale, 27f * scale), title, noticeTitle);
            GUI.Label(new Rect(x, card.y + 32f * scale, width - 28f * scale, 21f * scale), detail, noticeDetail);
        }

        private void EnsureGuiResources()
        {
            if (windowStyle != null)
            {
                return;
            }

            panelTexture = MakeTexture(new Color(0.08f, 0.09f, 0.11f, 0.92f));
            rowTexture = MakeTexture(new Color(0.16f, 0.17f, 0.2f, 0.92f));
            ownerTexture = MakeTexture(new Color(0.24f, 0.31f, 0.45f, 0.95f));
            voteTexture = MakeTexture(new Color(0.10f, 0.48f, 0.43f, 0.98f));
            fallbackAvatar = MakeTexture(new Color(0.24f, 0.25f, 0.28f, 1f));

            windowStyle = new GUIStyle(GUI.skin.window);
            entryStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            windowStyle.normal.background = panelTexture;
            windowStyle.onNormal.background = panelTexture;
            windowStyle.fontSize = 18;
            windowStyle.padding = new RectOffset(12, 12, 30, 12);
            boxStyle = new GUIStyle(GUI.skin.box);
            boxStyle.normal.background = panelTexture;
            actionTitle = Caption(20, ink, true);
            actionCount = Caption(15, Color.white, true);
            actionCount.alignment = TextAnchor.MiddleCenter;
            noticeTitle = Caption(20, mint, true);
            noticeDetail = Caption(14, new Color(.89f, .93f, .96f));

            subTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.92f, 0.94f, 0.98f, 1f) }
            };
            playerNameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                clipping = TextClipping.Clip,
                normal = { textColor = Color.white }
            };
            mutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                normal = { textColor = new Color(0.72f, 0.75f, 0.8f, 1f) }
            };
            badgeStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                normal = { textColor = new Color(0.88f, 0.92f, 1f, 1f) }
            };
            voteBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
        }

        private void OnDestroy()
        {
            CloseParty();
            Destroy(panelTexture);
            Destroy(rowTexture);
            Destroy(ownerTexture);
            Destroy(voteTexture);
            Destroy(fallbackAvatar);
        }

        private static Texture2D MakeTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
