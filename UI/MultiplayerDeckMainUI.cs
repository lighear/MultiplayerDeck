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
        private Vector2 lobbyScroll;
        private GUIStyle windowStyle;
        private GUIStyle entryStyle;
        private GUIStyle boxStyle;
        private GUIStyle subTitleStyle;
        private GUIStyle playerNameStyle;
        private GUIStyle mutedStyle;
        private GUIStyle badgeStyle;
        private GUIStyle voteBadgeStyle;
        private Texture2D fallbackAvatar;
        private Texture2D panelTexture;
        private Texture2D rowTexture;
        private Texture2D ownerTexture;
        private Texture2D voteTexture;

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
                string status = RoomDeparture.Status;
                if (FieldBattleLaunch.WaitingForChoice) status = "队友已发起战斗，完成当前选择后自动加入";
                if (status != null)
                    GUI.Box(new Rect((Screen.width - 310f) / 2f, 6f, 310f, 26f), status);
                else if (BattleSyncManager.Instance.battleStartDeckManager.Waiting)
                    GUI.Box(new Rect((Screen.width - 236f) / 2f, 6f, 236f, 26f), "等待队友进入战斗并合并牌库…");
                DrawMapPartyTarget(entry);
                if (Event.current.type == EventType.Repaint) shield?.Place(entry, new Rect());
                return;
            }

            windowRect.width = Mathf.Min(430f, Screen.width);
            windowRect.x = Mathf.Clamp(windowRect.x, 0, Mathf.Max(0, Screen.width - windowRect.width));
            windowRect.y = Mathf.Clamp(windowRect.y, 0, Mathf.Max(0, Screen.height - windowRect.height));
            windowRect = GUILayout.Window(123, windowRect, Window, "联机房间", windowStyle);
            if (Event.current.type == EventType.Repaint) shield?.Place(new Rect(), windowRect);
        }

        private void Window(int id)
        {
            if (GUI.Button(new Rect(windowRect.width - 62f, 3f, 54f, 22f), "收起 F")) windowShow = false;
            if (!MultiplayerDeck_Plugin.IsMultiplayer)
            {
                DrawNoLobby();
                GUI.DragWindow();
                return;
            }

            DrawLobby();
            GUI.DragWindow();
        }

    }
}
