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
        private ILobby gameplayRoom;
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
            shield = new OverlayInputShield(transform, DismissBattleParty);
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
            lanPlayerName = role == "Host" ? Loc.Text("MD_MultiplayerDeckMainUI_TestHost") : Loc.Text("MD_MultiplayerDeckMainUI_TestPeer");
            if (args.Contains("-deck-verify-courtyard")) { lanPort = "24667"; StartCoroutine(CheckCourtyard()); }
            if (args.Contains("-deck-verify-resume")) { lanPort = "24669"; StartCoroutine(CheckRoomResume()); }
            if (args.Contains("-deck-auto-room")) ConnectLan(role == "Host");
            if (args.Contains("-deck-practice")) StartCoroutine(StartPracticeWhenReady());
        }

        private void Update()
        {
            InitializeSteamWhenReady();

            if (!RoomDeparture.AtTitle)
            {
                if (TogetherManager.ActiveLobby != null && (FieldSystem.instance != null || BattleSystem.instance != null))
                    gameplayRoom = TogetherManager.ActiveLobby;
            }
            else if (gameplayRoom != null)
            {
                if (gameplayRoom == TogetherManager.ActiveLobby || TogetherManager.ActiveLobby == null)
                {
                    if (TogetherManager.ActiveLobby != null) NetworkHelper.LeaveLobby();
                    RoomPresence.Dismiss();
                    if (inspected != null) CloseParty();
                    windowShow = false;
                }
                gameplayRoom = null;
            }
            NetworkHelper.Update();
            AllyCastSession.Tick();
            Network.Messages.ProphecyNotice.Tick();
            if (!AllyCastSession.Picking || windowShow || inspected != null || NetworkEventPanel.Visible || RoomPresence.Visible)
                localTargetArrows.Restore();
            FieldBattleLaunch.ReleaseMovementIfFinished();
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
        private Rect FindEntry(float width, float height, Rect minimap, float scale)
        {
            float margin = 10f * scale;
            float inset = 48f * scale;
            var occupied = new System.Collections.Generic.List<Rect>();
            var avatars = BattleAvatarBounds(out _, out _);
            if (avatars.width > 0) occupied.Add(avatars);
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
                    Mathf.Max(inset, minimap.yMax + margin), width, height);
                if (below.xMin >= 0 && below.xMax <= Screen.width && below.yMax <= Screen.height - inset &&
                    !occupied.Any(r => r.Overlaps(below))) return below;
            }
            // The version label and bottom links on the title screen are not Selectables.
            for (float y = inset; y + height <= Screen.height - inset; y += height + margin)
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
            DrawStatusNotice();
            if (NetworkEventPanel.Visible)
            {
                shield?.Place(new Rect(), new Rect());
                return;
            }
            if (Event.current.type == EventType.Layout && selectedAvatar != null)
            {
                var player = selectedAvatar;
                selectedAvatar = null;
                if (!windowShow && inspected == null && Network.Messages.BattlePartyStatusMessage.CurrentBattle != null &&
                    TogetherManager.players.Contains(player)) OpenParty(player);
            }
            if ((!windowShow || inspected != null) && dragControl != 0) ReleaseRoomDrag();
            if (inspected != null)
            {
                if (inspectedBattle != null) DrawBattleParty();
                else if (Event.current.type == EventType.Repaint) shield?.Place(new Rect(), new Rect());
                return;
            }
            bool inGame = FieldSystem.instance != null || BattleSystem.instance != null;
            if (!windowShow)
            {
                var votes = VoteManager.Instance.GetActiveVotes().Where(v => !VoteManager.TravelPaused(v.voteTheme) &&
                    (v.voteTheme != VoteManager.VoteTheme.TurnEnd || VoteManager.Instance.GetYesVoteCount(v.voteTheme) > 0)).ToArray();
                Rect entry = new Rect();
                var duels = BattleEvent_LBFirst.MainP?.Phase == 2 ? EnemyCombatSession.Current?.Duels : null;
                bool showDuels = duels != null && duels.Count > 0;
                int rows = votes.Length + (showDuels ? 1 : 0);
                Rect interactiveEntry = new Rect();
                if (!inGame || rows != 0)
                {
                    float scale = rows == 0 ? 1f : HudScale;
                    const float voteWidth = 214f, buttonGap = 4f;
                    bool hasReminder = votes.Any(v => VoteManager.Instance.HasLocalPlayerVotedYes(v.voteTheme));
                    float width = rows == 0 ? 152f : (voteWidth + (hasReminder ? ReminderWidth + buttonGap : 0)) * scale;
                    float height = 34f * Mathf.Max(1, rows) * scale;
                    var minimap = rows == 0 ? Rect.zero : MinimapBounds();
                    if (Time.unscaledTime >= nextLayout || requestedLayout != new Vector2(width, height) ||
                        roomEntry.Overlaps(minimap))
                    {
                        requestedLayout = new Vector2(width, height);
                        nextLayout = Time.unscaledTime + 0.25f;
                        roomEntry = FindEntry(width, height, minimap, scale);
                    }
                    entry = roomEntry;
                    interactiveEntry = entry;
                    if (showDuels) interactiveEntry.height = 34f * votes.Length * scale;
                    if (entry.width > 0 && rows == 0)
                    {
                        if (GUI.Button(entry, Loc.Text("MD_MultiplayerDeckMainUI_RoomShortcut"), entryStyle)) windowShow = true;
                    }
                    else if (entry.width > 0)
                    {
                        using (new HudScaleScope(scale))
                        {
                            float y = entry.y / scale;
                            foreach (var vote in votes)
                            {
                                bool voted = VoteManager.Instance.HasLocalPlayerVotedYes(vote.voteTheme);
                                float x = entry.xMax / scale - voteWidth;
                                if (voted) DrawReminder(vote, new Rect(x - buttonGap - ReminderWidth, y, ReminderWidth, 34f));
                                DrawVoteAction(vote, new Rect(x, y, voteWidth, 34f));
                                y += 34f;
                            }
                            if (showDuels)
                                GUI.Label(new Rect(entry.xMax / scale - voteWidth, y, voteWidth, 34f),
                                    string.Format(Loc.Text("MD_AzarDuel_Progress"), duels.Count, duels.Total), entryStyle);
                        }
                    }
                }
                DrawMapPartyTarget(entry);
                var avatars = DrawBattleAvatars();
                if (Event.current.type == EventType.Repaint) shield?.Place(interactiveEntry, avatars,
                    flyout: AllyCastSession.Picking ? investigatorBounds : Rect.zero);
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
            GUILayout.Label(Loc.Text("MD_MultiplayerDeckMainUI_Room"), headerStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Loc.Text("MD_MultiplayerDeckMainUI_Collapse"), smallButton, GUILayout.Width(66f))) windowShow = false;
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
            GUILayout.Label(Loc.Text("MD_MultiplayerDeckMainUI_ConnectionChanged"), headerStyle);
            GUILayout.Label(RoomPresence.Description, mutedStyle);
            Divider();
            if (GUILayout.Button(Loc.Text("MD_MultiplayerDeckMainUI_Reconnect"), primaryButton)) ResolveConnectionLoss(true);
            GUILayout.Space(ConnectionButtonSpacing);
            if (GUILayout.Button(Loc.Text("MD_MultiplayerDeckMainUI_Solo"), soloButton)) ResolveConnectionLoss(false);
        }

        private void ResolveConnectionLoss(bool reconnect)
        {
            gameplayRoom = null;
            if (TogetherManager.ActiveLobby != null) NetworkHelper.LeaveLobby();
            RoomPresence.Dismiss();
            if (inspected != null) CloseParty();
            windowShow = reconnect;
            returningToReconnect = reconnect;
            if (reconnect) connectionNotice = Loc.Text("MD_MultiplayerDeckMainUI_ReconnectHint");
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
