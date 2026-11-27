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
            verifyBuffs = args.Contains("-deck-verify");
            string role = args[index + 1];
            Application.runInBackground = true;
            useLanMode = windowShow = true;
            lanPlayerName = role == "Host" ? "试玩房主" : "试玩队友";
            if (args.Contains("-deck-auto-room")) ConnectLan(role == "Host");
            if (args.Contains("-deck-practice")) StartCoroutine(StartPracticeWhenReady());
        }

        private void Update()
        {
            InitializeSteamWhenReady();

            NetworkHelper.Update();

            if (Input.GetKeyDown(KeyCode.F))
            {
                windowShow = !windowShow;
            }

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

        private void OnGUI()
        {
            EnsureGuiResources();
            float x = BattleSystem.instance == null ? 16f : Screen.width * 0.24f;
            var entry = new Rect(x, 14f, 120f, 32f);
            if (GUI.Button(entry, windowShow ? "收起房间" : "联机房间"))
                windowShow = !windowShow;

            if (!windowShow)
            {
                Rect content = new Rect();
                if (MultiplayerDeck_Plugin.IsMultiplayer && VoteManager.Instance.GetActiveVotes().Count > 0)
                {
                    GUILayout.BeginArea(new Rect(x, 54f, 260f, Screen.height - 60f));
                    DrawVotePanel();
                    content = GUILayoutUtility.GetLastRect();
                    content.x += x;
                    content.y += 54f;
                    GUILayout.EndArea();
                }
                if (Event.current.type == EventType.Repaint) shield?.Place(entry, content);
                return;
            }

            windowRect.x = Mathf.Clamp(windowRect.x, 0, Mathf.Max(0, Screen.width - windowRect.width));
            windowRect.y = Mathf.Clamp(windowRect.y, 0, Mathf.Max(0, Screen.height - windowRect.height));
            windowRect = GUILayout.Window(123, windowRect, Window, "联机房间", windowStyle);
            if (Event.current.type == EventType.Repaint) shield?.Place(entry, windowRect);
        }

        private void Window(int id)
        {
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
