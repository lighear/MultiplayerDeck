using UnityEngine;
using System.Collections.Generic;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private GUIStyle partyWindowStyle;
        private Texture2D handArtFade;
        private static readonly Color32 skillStripColor = new Color32(29, 28, 46, 255);
        private GUIStyle manaStyle, headerStyle, subTitleStyle, mutedStyle, playerNameStyle, avatarStyle, noticeTitle, noticeDetail;
        private GUIStyle windowStyle, boxStyle, primaryButton, entryStyle, smallButton, inputStyle, selectedTab, soloButton;
        private readonly List<Texture2D> roomTextures = new List<Texture2D>();
        private static readonly Color surface = new Color(.12f, .18f, .24f);
        private static readonly Color edge = new Color(.24f, .34f, .41f);
        private static readonly Color quiet = new Color(.71f, .78f, .82f);
        private static readonly Color amber = new Color(1f, .83f, .49f);
        private static readonly Color mint = new Color(.58f, .91f, .86f);
        private static readonly Color ink = new Color(.08f, .13f, .18f);

        private static float HudScale => Mathf.Max(1f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));

        private readonly struct HudScaleScope : System.IDisposable
        {
            private readonly Matrix4x4 previous;

            public HudScaleScope(float scale)
            {
                previous = GUI.matrix;
                GUIUtility.ScaleAroundPivot(Vector2.one * scale, Vector2.zero);
            }

            public void Dispose() => GUI.matrix = previous;
        }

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

        private static void Divider()
        {
            GUILayout.Space(5f);
            var line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            Fill(line, edge, 0);
            GUILayout.Space(5f);
        }

        private void DrawStatusNotice()
        {
            if (Event.current.type != EventType.Repaint) return;
            var reminder = VoteManager.Instance.LatestReminder();
            if (reminder != null)
            {
                DrawNotice(Loc.Format("MD_Vote_Reminded", reminder.ReminderFrom, GetVoteTitle(reminder.voteTheme)), null, amber);
                return;
            }
            if (NetworkEventPanel.Visible || inspected != null) return;
            string title = RoomDeparture.Status, detail = RoomDeparture.StatusDetail;
            Color accent = mint;
            if (AllyCastSession.CastFailed)
            {
                title = Loc.Text("MD_AllyCast_Failed");
                detail = null;
                accent = amber;
            }
            else if (AllyCastSession.Locked || AllyCastSession.Picking && AllyCastSession.Rejected)
            {
                title = Loc.Text(AllyCastSession.Locked ? "MD_AllyCast_Wait" : "MD_AllyCast_Changed");
                detail = AllyCastSession.WaitingToCast ? Loc.Text("MD_AllyCast_CancelWait") : null;
                accent = amber;
            }
            else if (FieldBattleLaunch.WaitingForChoice)
            {
                title = Loc.Text("MD_RoomStyles_BattleInvite");
                detail = Loc.Text("MD_RoomStyles_AfterChoice");
                accent = amber;
            }
            else if (FieldBattleLaunch.WaitingAtNode)
            {
                title = Loc.Text(FieldBattleLaunch.NodeNotice ?? "MD_RoomStyles_ConfirmNode");
                detail = null;
                accent = amber;
            }
            else if (BattleSyncManager.Instance.battleStartDeckManager.Waiting)
            {
                var opening = BattleSyncManager.Instance.battleStartDeckManager;
                if (FieldBattleLaunch.InNodeBattle && string.IsNullOrEmpty(opening.BattleId))
                {
                    title = Loc.Text(FieldBattleLaunch.NodeNotice ?? "MD_RoomStyles_HostJoining");
                    detail = opening.WaitingDetails();
                }
                else
                {
                    title = Loc.Format("MD_RoomStyles_BattleReady", opening.Entered, opening.Expected);
                    detail = opening.WaitingDetails();
                }
            }
            else if (FieldBattleLaunch.NodeNotice != null)
            {
                title = Loc.Text(FieldBattleLaunch.NodeNotice);
                detail = null;
            }
            else if (BattleSystem.instance != null && Network.Messages.ProphecyNotice.Names is string names && names.Length > 0)
            {
                title = Loc.Format("MD_Prophecy_Selecting", names);
                detail = null;
            }
            else if (SharedProphecy.WaitingForParty)
            {
                title = Loc.Text("MD_RoomStyles_Prophecy");
                detail = Loc.Text("MD_RoomStyles_WaitingDraw");
            }
            else if (title == null) return;
            else if (RoomDeparture.Choosing) accent = amber;

            DrawNotice(title, detail, accent);
        }

        private void DrawNotice(string title, string detail, Color accent)
        {
            float scale = Mathf.Clamp(Screen.height / 760f, .88f, 1.6f);
            noticeTitle.fontSize = Mathf.RoundToInt(20f * scale);
            noticeDetail.fontSize = Mathf.RoundToInt(14f * scale);
            float width = Mathf.Min(Screen.width - 12f, Mathf.Max(noticeTitle.CalcSize(new GUIContent(title)).x,
                noticeDetail.CalcSize(new GUIContent(detail)).x) + 48f * scale);
            float titleHeight = Mathf.Max(27f * scale, noticeTitle.CalcHeight(new GUIContent(title), width - 28f * scale));
            float detailHeight = detail == null ? 0 : Mathf.Max(21f * scale,
                noticeDetail.CalcHeight(new GUIContent(detail), width - 28f * scale));
            float height = 10f * scale + titleHeight + detailHeight;
            var card = new Rect((Screen.width - width) / 2f, 8f * scale, width, height);
            Fill(new Rect(card.x, card.y + 2, width, height), new Color(.03f, .05f, .1f, .48f), 7f);
            Fill(card, Color.Lerp(ink, accent, .48f), 7f);
            Fill(new Rect(card.x + 1, card.y + 1, width - 2, height - 2), new Color(.085f, .14f, .20f, .98f), 6f);
            Fill(new Rect(card.x + 9f * scale, card.y + 10f * scale, 3f * scale, height - 20f * scale), accent, 2f);
            float x = card.x + 23f * scale;
            noticeTitle.normal.textColor = accent;
            GUI.Label(new Rect(x, card.y + 5f * scale, width - 28f * scale, titleHeight), title, noticeTitle);
            if (detail != null) GUI.Label(new Rect(x, card.y + 5f * scale + titleHeight, width - 28f * scale, detailHeight), detail, noticeDetail);
        }

        private void EnsureGuiResources()
        {
            if (windowStyle != null) return;
            windowStyle = SurfaceStyle(ink, edge, 14);
            partyWindowStyle = SurfaceStyle(new Color32(22, 22, 33, 249), new Color32(118, 105, 90, 255), 12);
            handArtFade = new Texture2D(96, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < handArtFade.width; x++)
            {
                Color color = skillStripColor;
                color.a = 1f - Mathf.SmoothStep(0f, 1f, x / (handArtFade.width - 1f));
                handArtFade.SetPixel(x, 0, color);
            }
            handArtFade.Apply(false, true);
            roomTextures.Add(handArtFade);
            boxStyle = SurfaceStyle(surface, edge, 9);
            headerStyle = Caption(21, Color.white, true);
            subTitleStyle = Caption(17, Color.white, true);
            playerNameStyle = Caption(15, Color.white, true);
            mutedStyle = Caption(13, quiet);
            mutedStyle.wordWrap = true;
            manaStyle = Caption(20, Color.white, true);
            manaStyle.alignment = TextAnchor.MiddleCenter;
            avatarStyle = Caption(17, mint, true);
            avatarStyle.alignment = TextAnchor.MiddleCenter;
            primaryButton = ButtonStyle(amber, ink, 17, 40);
            entryStyle = ButtonStyle(new Color(.19f, .30f, .36f), Color.white, 15, 32);
            soloButton = new GUIStyle(entryStyle) { fixedHeight = primaryButton.fixedHeight };
            selectedTab = ButtonStyle(new Color(.19f, .39f, .40f), mint, 15, 32);
            smallButton = new GUIStyle(entryStyle) { fontSize = 13, fixedHeight = 27 };
            inputStyle = new GUIStyle(GUI.skin.textField) {
                alignment = TextAnchor.MiddleLeft, fontSize = 15, fixedHeight = 32,
                border = new RectOffset(6, 6, 6, 6), padding = new RectOffset(9, 9, 0, 0)
            };
            inputStyle.normal.background = Frame(ink, edge);
            inputStyle.normal.textColor = Color.white;
            inputStyle.focused.background = Frame(ink, mint);
            inputStyle.focused.textColor = Color.white;
            noticeTitle = Caption(20, mint, true);
            noticeTitle.wordWrap = true;
            noticeDetail = Caption(14, new Color(.89f, .93f, .96f));
        }

        private GUIStyle SurfaceStyle(Color color, Color outline, int inset)
        {
            return new GUIStyle {
                normal = { background = Frame(color, outline) },
                border = new RectOffset(6, 6, 6, 6),
                padding = new RectOffset(inset, inset, inset, inset)
            };
        }

        private GUIStyle ButtonStyle(Color color, Color text, int size, int height)
        {
            var style = new GUIStyle(GUI.skin.button) {
                fontSize = size, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                fixedHeight = height, border = new RectOffset(6, 6, 6, 6),
                padding = new RectOffset(8, 8, 0, 2), margin = new RectOffset(2, 2, 2, 2)
            };
            var rim = Color.Lerp(color, Color.white, .32f);
            style.normal.background = Frame(color, rim, true);
            style.hover.background = Frame(Color.Lerp(color, Color.white, .18f), Color.white, true);
            style.focused.background = style.hover.background;
            style.active.background = Frame(Color.Lerp(color, ink, .28f), rim);
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = text;
            return style;
        }

        // A sliced border keeps the corners and the raised lower edge crisp at any button width.
        private Texture2D Frame(Color fill, Color outline, bool raised = false)
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x - 7.5f) - 3);
                    float dy = Mathf.Max(0, Mathf.Abs(y - 7.5f) - 3);
                    float depth = 5f - Mathf.Sqrt(dx * dx + dy * dy);
                    Color face = raised && y < 3 ? Color.Lerp(fill, ink, .55f) : fill;
                    Color pixel = Color.Lerp(outline, face, Mathf.Clamp01(depth - .5f));
                    pixel.a *= Mathf.Clamp01(depth + .5f);
                    texture.SetPixel(x, y, pixel);
                }
            texture.Apply();
            roomTextures.Add(texture);
            return texture;
        }

        private void OnDestroy()
        {
            localTargetArrows.Restore();
            CloseParty();
            foreach (var texture in roomTextures) Destroy(texture);
        }
    }
}
