using ChronoArkMod.Plugin;
using MultiplayerDeck.Network;
using System.Net;
using System.Net.Sockets;
using System;
using System.Linq;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI : ChronoArkPluginMonoBehaviour
    {
        private bool steamInitialized;
        private bool windowShow;
        private bool returningToReconnect;
        private OverlayInputShield shield;
        private bool useLanMode = false;
        private string lanIp = "127.0.0.1";
        private string lanPlayerName = "Player";
        private string lanPort = "24567";
        private Rect windowRect = new Rect(16f, 54f, 430f, 0f);
        private Vector2 panelScroll;
        private float panelBodyHeight;
        private bool scrollRoomBody;
        private Vector2 dragOffset;
        private int dragControl;

        private void Start()
        {
            shield = new OverlayInputShield(transform);
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-deck-playtest");
            if (index < 0 || index + 1 >= args.Length) return;
            playtest = true;
            verifySession = args.Contains("-deck-verify-session");
            verifyBuffs = args.Contains("-deck-verify");
            if (verifyBuffs) lanPort = "24668";
            string role = args[index + 1];
            Application.runInBackground = true;
            useLanMode = windowShow = true;
            lanPlayerName = role == "Host" ? "试玩房主" : "试玩队友";
            if (args.Contains("-deck-verify-courtyard")) { lanPort = "24667"; StartCoroutine(CheckCourtyard()); }
            if (args.Contains("-deck-verify-resume")) { lanPort = "24669"; StartCoroutine(CheckRoomResume()); }
            if (args.Contains("-deck-auto-room")) ConnectLan(role == "Host");
            if (args.Contains("-deck-practice")) StartCoroutine(StartPracticeWhenReady());
        }

        private void Update()
        {
            InitializeSteamWhenReady();

            NetworkHelper.Update();
            RoomPresence.Tick();
            if (returningToReconnect)
            {
                if (RoomDeparture.AtTitle && !RoomDeparture.NativeLoadStarting())
                    returningToReconnect = false;
                else if (UIManager.inst != null && (FieldSystem.instance != null || BattleSystem.instance != null))
                {
                    returningToReconnect = false;
                    PauseWindow.ReturnToMainDel();
                }
                return;
            }
            NetworkEventSession.Tick();
            NetworkEventPanel.Tick();
            RoomDeparture.Tick(ref windowShow);
            UpdatePartyInspection();

            if (Input.GetKeyDown(KeyCode.F))
            {
                if (inspected != null) CloseParty();
                else windowShow = !windowShow;
            }

            Network.Messages.BloodMistMessage.Tick();
            SharedBattleEnding.Tick();
            EnemyCombatSession.Current?.Tick();
            BattleSyncManager.Instance.Tick();
            StageSyncManager.Instance.Tick();
        }

        private void InitializeSteamWhenReady()
        {
            if (steamInitialized)
            {
                return;
            }

            if (SteamManager.Initialized)
            {
                NetworkHelper.Initialize();
                steamInitialized = true;
            }
        }

        private Rect roomEntry;
        private float nextLayout;
        private Vector2 requestedLayout;
        private readonly Vector3[] layoutCorners = new Vector3[4];

        private Rect MinimapBounds()
        {
            var field = FieldSystem.instance;
            var frame = field != null ? field.MainMiniMap as RectTransform : null;
            if (frame == null || !frame.gameObject.activeInHierarchy) return Rect.zero;
            var canvas = frame.GetComponentInParent<Canvas>();
            if (canvas == null || !canvas.isActiveAndEnabled) return Rect.zero;
            var bounds = BoundsOnScreen(frame, canvas);
            // The native shortcut label hangs below the clipped map viewport.
            var prompt = frame.Find("Minimap (1)/Open") as RectTransform;
            if (prompt != null && prompt.gameObject.activeInHierarchy)
            {
                var shortcut = BoundsOnScreen(prompt, canvas);
                bounds.min = Vector2.Min(bounds.min, shortcut.min);
                bounds.max = Vector2.Max(bounds.max, shortcut.max);
            }
            return bounds;
        }

        private Rect BoundsOnScreen(RectTransform rect, Canvas canvas)
        {
            rect.GetWorldCorners(layoutCorners);
            var root = canvas.rootCanvas;
            var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var corner in layoutCorners)
            {
                var p = RectTransformUtility.WorldToScreenPoint(camera, corner);
                p.y = Screen.height - p.y;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // Search the screen edges for space beside the game's active menu controls.
        private Rect FindEntry(float width, float height, Rect minimap)
        {
            const float margin = 10f;
            var occupied = new System.Collections.Generic.List<Rect>();
            foreach (var control in UnityEngine.UI.Selectable.allSelectables)
            {
                if (control == null || !control.isActiveAndEnabled) continue;
                var rect = control.transform as RectTransform;
                var canvas = control.GetComponentInParent<Canvas>();
                if (rect == null || canvas == null || !canvas.isActiveAndEnabled) continue;
                var bounds = BoundsOnScreen(rect, canvas);
                occupied.Add(Rect.MinMaxRect(bounds.xMin - margin, bounds.yMin - margin, bounds.xMax + margin, bounds.yMax + margin));
            }
            if (minimap.width > 0 && minimap.height > 0)
            {
                occupied.Add(Rect.MinMaxRect(minimap.xMin - margin, minimap.yMin - margin,
                    minimap.xMax + margin, minimap.yMax + margin));
                var below = new Rect(Mathf.Clamp(minimap.xMax - width, margin, Screen.width - width - margin),
                    Mathf.Max(48f, minimap.yMax + margin), width, height);
                if (below.xMin >= 0 && below.xMax <= Screen.width && below.yMax <= Screen.height - 48f &&
                    !occupied.Any(r => r.Overlaps(below))) return below;
            }
            // The version label and bottom links on the title screen are not Selectables.
            for (float y = 48f; y + height <= Screen.height - 48f; y += height + margin)
            {
                foreach (float x in new[] { Screen.width - width - margin, margin })
                {
                    var candidate = new Rect(x, y, width, height);
                    if (x >= 0 && !occupied.Any(r => r.Overlaps(candidate))) return candidate;
                }
            }
            return new Rect();
        }

        private const float ConnectionButtonSpacing = 6f;

        private static readonly System.Collections.Generic.List<(string Text, float Until)> recentSkills =
            new System.Collections.Generic.List<(string, float)>();
        private static BattleSystem recentBattle;

        internal static void ShowTeammateSkill(BattleSystem battle, string player, string skill)
        {
            if (recentBattle != battle) recentSkills.Clear();
            recentBattle = battle;
            if (recentSkills.Count == 3) recentSkills.RemoveAt(0);
            recentSkills.Add(($"{player} · {skill}", Time.unscaledTime + 4f));
        }

        private void DrawTeammateSkills()
        {
            if (recentBattle == null || recentBattle != BattleSystem.instance || Event.current.type != EventType.Repaint) return;
            recentSkills.RemoveAll(s => s.Until <= Time.unscaledTime);
            var scroll = recentBattle.ActWindow?.CountSkillSR;
            if (recentSkills.Count == 0 || scroll == null) return;
            var anchor = BoundsOnScreen((RectTransform)scroll.transform, scroll.GetComponentInParent<Canvas>());
            float width = Mathf.Min(250, Screen.width / 3f);
            float x = Mathf.Clamp(anchor.center.x < Screen.width / 2f ? anchor.xMax : anchor.xMin - width, 4, Screen.width - width - 4);
            float y = Mathf.Clamp(anchor.yMin, 4, Screen.height - 84);
            foreach (var row in recentSkills)
            {
                var rect = new Rect(x, y, width, 25);
                Fill(rect, surface, 4);
                GUI.Label(new Rect(x + 6, y, width - 12, 25), row.Text, playerNameStyle);
                y += 27;
            }
        }

        private void OnGUI()
        {
            EnsureGuiResources();
            if (RoomPresence.Visible)
            {
                GUI.depth = -1000;
                var screen = new Rect(0, 0, Screen.width, Screen.height);
                if (Event.current.type == EventType.Repaint) shield?.Place(screen, Rect.zero, dimBackground: true);
                float width = Mathf.Min(425f, Screen.width);
                float height = 76f + 2f * primaryButton.fixedHeight + ConnectionButtonSpacing +
                    mutedStyle.CalcHeight(new GUIContent(RoomPresence.Description), width - 28f);
                const int dialogId = 129452;
                GUILayout.Window(dialogId, new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height),
                    DrawConnectionLoss, GUIContent.none, windowStyle, GUILayout.Width(width));
                GUI.BringWindowToFront(dialogId);
                return;
            }
            if (NetworkEventPanel.Visible)
            {
                shield?.Place(new Rect(), new Rect());
                return;
            }
            if ((!windowShow || inspected != null) && dragControl != 0) ReleaseRoomDrag();
            if (inspected != null)
            {
                if (inspectedBattle != null) DrawBattleParty();
                else if (Event.current.type == EventType.Repaint) shield?.Place(new Rect(), new Rect());
                return;
            }
            DrawStatusNotice();
            DrawTeammateSkills();
            bool inGame = FieldSystem.instance != null || BattleSystem.instance != null;
            if (!windowShow)
            {
                var votes = VoteManager.Instance.GetActiveVotes().Where(v =>
                    v.voteTheme != VoteManager.VoteTheme.TurnEnd || VoteManager.Instance.GetYesVoteCount(v.voteTheme) > 0).ToArray();
                Rect entry = new Rect();
                if (!inGame || votes.Length != 0)
                {
                    float width = votes.Length == 0 ? 152f : 214f;
                    float height = 34f * Mathf.Max(1, votes.Length);
                    var minimap = votes.Length == 0 ? Rect.zero : MinimapBounds();
                    if (Time.unscaledTime >= nextLayout || requestedLayout != new Vector2(width, height) ||
                        roomEntry.Overlaps(minimap))
                    {
                        requestedLayout = new Vector2(width, height);
                        nextLayout = Time.unscaledTime + 0.25f;
                        roomEntry = FindEntry(width, height, minimap);
                    }
                    entry = roomEntry;
                    if (entry.width > 0 && votes.Length == 0)
                    {
                        if (GUI.Button(entry, "联机房间  [F]", entryStyle)) windowShow = true;
                    }
                    else if (entry.width > 0)
                    {
                        for (int i = 0; i < votes.Length; i++)
                            DrawVoteAction(votes[i], new Rect(entry.x, entry.y + i * 34f, entry.width, 34f));
                    }
                }
                DrawMapPartyTarget(entry);
                if (Event.current.type == EventType.Repaint) shield?.Place(entry, new Rect());
                return;
            }

            windowRect.width = Mathf.Min(446f, Screen.width);
            HandleRoomDrag();
            windowRect.x = Mathf.Clamp(windowRect.x, 0, Mathf.Max(0, Screen.width - windowRect.width));
            windowRect.y = Mathf.Clamp(windowRect.y, 0, Mathf.Max(0, Screen.height - windowRect.height));
            windowRect = GUILayout.Window(123, windowRect, Window, GUIContent.none, windowStyle,
                GUILayout.Width(windowRect.width), GUILayout.Height(0));
            if (Event.current.type == EventType.Repaint) shield?.Place(new Rect(), windowRect);
        }

        private void Window(int id)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("联机房间", headerStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("收起  F", smallButton, GUILayout.Width(66f))) windowShow = false;
            GUILayout.EndHorizontal();
            Divider();
            float available = Mathf.Max(60f, Screen.height - 74f);
            if (Event.current.type == EventType.Layout) scrollRoomBody = panelBodyHeight > available;
            if (scrollRoomBody)
                panelScroll = GUILayout.BeginScrollView(panelScroll, false, false, GUILayout.Height(available));
            GUILayout.BeginVertical(GUILayout.ExpandHeight(false));
            if (MultiplayerDeck_Plugin.IsMultiplayer) DrawLobby();
            else DrawNoLobby();
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint)
                panelBodyHeight = Mathf.Ceil(GUILayoutUtility.GetLastRect().height) + 6f;
            if (scrollRoomBody) GUILayout.EndScrollView();
        }

        private void DrawConnectionLoss(int id)
        {
            GUILayout.Label("队友连接发生变化", headerStyle);
            GUILayout.Label(RoomPresence.Description, mutedStyle);
            Divider();
            if (GUILayout.Button("返回主菜单重新连接", primaryButton)) ResolveConnectionLoss(true);
            GUILayout.Space(ConnectionButtonSpacing);
            if (GUILayout.Button("继续单人游戏", soloButton)) ResolveConnectionLoss(false);
        }

        private void ResolveConnectionLoss(bool reconnect)
        {
            if (TogetherManager.ActiveLobby != null) NetworkHelper.LeaveLobby();
            RoomPresence.Dismiss();
            if (inspected != null) CloseParty();
            windowShow = reconnect;
            returningToReconnect = reconnect;
            if (reconnect) connectionNotice = "重新创建或加入同一房间，再投票继续上次冒险。";
        }

        private void HandleRoomDrag()
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID("MultiplayerDeck.RoomDrag".GetHashCode(), FocusType.Passive);
            var header = new Rect(windowRect.x, windowRect.y, windowRect.width - 90f, 44f);
            if (e.type == EventType.MouseDown && e.button == 0 && header.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                dragControl = id;
                dragOffset = e.mousePosition - windowRect.position;
                e.Use();
            }
            else if (GUIUtility.hotControl == id)
            {
                if (e.type == EventType.MouseDrag)
                {
                    windowRect.position = e.mousePosition - dragOffset;
                    e.Use();
                }
                else if (e.rawType == EventType.MouseUp || e.type == EventType.Ignore || !Input.GetMouseButton(0))
                    ReleaseRoomDrag();
            }
        }

        private void ReleaseRoomDrag()
        {
            if (GUIUtility.hotControl == dragControl) GUIUtility.hotControl = 0;
            dragControl = 0;
        }

    }
}
