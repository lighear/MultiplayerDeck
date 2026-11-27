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
        private OverlayInputShield shield;
        private bool useLanMode = false;
        private string lanIp = "127.0.0.1";
        private string lanPlayerName = "Player";
        private string lanPort = "24567";
        private Rect windowRect = new Rect(16f, 54f, 430f, 0f);
        private Vector2 panelScroll;
        private float panelBodyHeight;
        private bool scrollRoomBody;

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
            if (args.Contains("-deck-auto-room")) ConnectLan(role == "Host");
            if (args.Contains("-deck-practice")) StartCoroutine(StartPracticeWhenReady());
        }

        private void Update()
        {
            InitializeSteamWhenReady();

            NetworkHelper.Update();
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

        // Search the screen edges for space beside the game's active menu controls.
        private Rect FindEntry(float width, float height)
        {
            const float margin = 10f;
            var occupied = new System.Collections.Generic.List<Rect>();
            var corners = new Vector3[4];
            foreach (var control in UnityEngine.UI.Selectable.allSelectables)
            {
                if (control == null || !control.isActiveAndEnabled) continue;
                var rect = control.transform as RectTransform;
                var canvas = control.GetComponentInParent<Canvas>();
                if (rect == null || canvas == null || !canvas.isActiveAndEnabled) continue;
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                rect.GetWorldCorners(corners);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 b = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                occupied.Add(Rect.MinMaxRect(a.x - margin, Screen.height - b.y - margin, b.x + margin, Screen.height - a.y + margin));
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

        private void OnGUI()
        {
            EnsureGuiResources();
            if (inspected != null)
            {
                if (Event.current.type == EventType.Repaint) shield?.Place(new Rect(), new Rect());
                return;
            }
            DrawStatusNotice();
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
                    if (Time.unscaledTime >= nextLayout || requestedLayout != new Vector2(width, height))
                    {
                        requestedLayout = new Vector2(width, height);
                        nextLayout = Time.unscaledTime + 0.25f;
                        roomEntry = FindEntry(width, height);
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
            windowRect.x = Mathf.Clamp(windowRect.x, 0, Mathf.Max(0, Screen.width - windowRect.width));
            windowRect.y = Mathf.Clamp(windowRect.y, 0, Mathf.Max(0, Screen.height - windowRect.height));
            windowRect.height = 0;
            windowRect = GUILayout.Window(123, windowRect, Window, GUIContent.none, windowStyle,
                GUILayout.Width(windowRect.width));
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
            GUI.DragWindow(new Rect(0, 0, windowRect.width - 90f, 44f));
        }

    }
}
