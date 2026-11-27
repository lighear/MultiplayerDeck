using ChronoArkMod.Plugin;
using MultiplayerDeck.Network;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI : ChronoArkPluginMonoBehaviour
    {
        private bool steamInitialized;
        private bool windowShow;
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

        private void Update()
        {
            InitializeSteamWhenReady();

            NetworkHelper.Update();

            if (Input.GetKeyDown(KeyCode.F))
            {
                windowShow = !windowShow;
            }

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
            if (GUI.Button(new Rect(16f, 14f, 120f, 32f), windowShow ? "收起房间" : "联机房间"))
                windowShow = !windowShow;

            if (!windowShow)
            {
                if (MultiplayerDeck_Plugin.IsMultiplayer && VoteManager.Instance.GetActiveVotes().Count > 0)
                {
                    GUILayout.BeginArea(new Rect(16f, 54f, 240f, Screen.height - 60f));
                    DrawVotePanel();
                    GUILayout.EndArea();
                }
                return;
            }

            windowRect.x = Mathf.Clamp(windowRect.x, 0, Mathf.Max(0, Screen.width - windowRect.width));
            windowRect.y = Mathf.Clamp(windowRect.y, 0, Mathf.Max(0, Screen.height - windowRect.height));
            windowRect = GUILayout.Window(123, windowRect, Window, "联机房间", windowStyle);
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

        private void DrawNoLobby()
        {
            GUILayout.BeginVertical(boxStyle);
            GUILayout.Label("连接方式", subTitleStyle);

            // Mode toggle
            GUILayout.BeginHorizontal();
            useLanMode = GUILayout.Toggle(useLanMode, "局域网模式");
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (useLanMode)
            {
                DrawLanConnect();
            }
            else if (!steamInitialized)
            {
                GUILayout.Label("Steam 尚未就绪，可切换到局域网。", mutedStyle);
            }
            else
            {
                GUILayout.Label("Steam 房间", mutedStyle);
                GUILayout.Space(8f);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("创建房间", GUILayout.Height(34f)))
                {
                    NetworkHelper.CreateLobby();
                }
                if (GUILayout.Button("刷新列表", GUILayout.Height(34f)))
                {
                    NetworkHelper.GetLobbies();
                }
                GUILayout.EndHorizontal();
                DrawLobbyList();
            }
            GUILayout.EndVertical();
        }

        private void DrawLobbyList()
        {
            if (NetworkHelper.lobbies == null || NetworkHelper.lobbies.Count == 0)
            {
                return;
            }

            GUILayout.Space(10f);
            GUILayout.Label("可加入的房间", subTitleStyle);
            foreach (SteamLobby lobby in NetworkHelper.lobbies)
            {
                GUILayout.BeginHorizontal(boxStyle);
                GUILayout.Label(string.Format("{0}  ({1}/{2})", string.IsNullOrEmpty(lobby.name) ? lobby.owner + "'s Lobby" : lobby.name, lobby.GetMemberCount(), lobby.GetCapacity()), playerNameStyle);
                if (GUILayout.Button("加入", GUILayout.Width(70f)))
                {
                    lobby.Join();
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawLanConnect()
        {
            GUILayout.Label("局域网连接", subTitleStyle);
            GUILayout.Space(4f);

            GUILayout.BeginHorizontal();
            GUILayout.Label("昵称", GUILayout.Width(45f));
            lanPlayerName = GUILayout.TextField(lanPlayerName, GUILayout.Width(120f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("IP:", GUILayout.Width(45f));
            lanIp = GUILayout.TextField(lanIp, GUILayout.Width(120f));
            GUILayout.Label("端口", GUILayout.Width(40f));
            lanPort = GUILayout.TextField(lanPort, GUILayout.Width(50f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            int port;
            bool validPort = int.TryParse(lanPort, out port) && port > 0 && port <= 65535;
            GUI.enabled = validPort;
            if (GUILayout.Button("创建房间", GUILayout.Height(34f)))
            {
                if (NetworkHelper.lan == null)
                {
                    NetworkHelper.lan = new LanManager();
                }
                NetworkHelper.lan.HostLobby(port, lanPlayerName);
            }
            IPAddress address;
            bool validAddress = IPAddress.TryParse(lanIp, out address) && address.AddressFamily == AddressFamily.InterNetwork;
            GUI.enabled = validPort && validAddress;
            if (GUILayout.Button("加入房间", GUILayout.Height(34f)))
            {
                if (NetworkHelper.lan == null)
                {
                    NetworkHelper.lan = new LanManager();
                }
                NetworkHelper.lan.JoinLobby(lanIp, port, lanPlayerName);
            }
            GUILayout.EndHorizontal();

            GUI.enabled = true;
            if (!validAddress) GUILayout.Label("加入房间需要填写房主的 IPv4 地址", mutedStyle);
            if (!validPort) GUILayout.Label("端口范围为 1–65535", mutedStyle);
            if (GUILayout.Button("搜索局域网房间", GUILayout.Height(28f)))
            {
                if (NetworkHelper.lan == null)
                {
                    NetworkHelper.lan = new LanManager();
                }
                NetworkHelper.lan.DiscoverLobbies();
            }

            // Show discovered LAN lobbies
            if (NetworkHelper.lan != null && NetworkHelper.lan.DiscoveredLobbies.Count > 0)
            {
                GUILayout.Space(8f);
                GUILayout.Label("已发现的房间", subTitleStyle);
                foreach (LanLobbyInfo info in NetworkHelper.lan.DiscoveredLobbies)
                {
                    GUILayout.BeginHorizontal(boxStyle);
                    GUILayout.Label(string.Format("{0} ({1}/4) - {2}", info.Name, info.PlayerCount, info.IpAddress), playerNameStyle);
                    if (GUILayout.Button("加入", GUILayout.Width(70f)))
                    {
                        lanIp = info.IpAddress;
                        if (NetworkHelper.lan == null)
                        {
                            NetworkHelper.lan = new LanManager();
                        }
                        NetworkHelper.lan.JoinLobby(info.IpAddress, info.Port, lanPlayerName);
                    }
                    GUILayout.EndHorizontal();
                }
            }
        }

        private void DrawLobby()
        {
            string lobbyName, lobbyOwner;
            int lobbyCapacity;
            bool isLobbyOwner;

            if (TogetherManager.lanLobby != null)
            {
                LanLobby lanLobby = TogetherManager.lanLobby;
                lobbyName = lanLobby.name;
                lobbyOwner = lanLobby.owner;
                lobbyCapacity = lanLobby.GetCapacity();
                isLobbyOwner = lanLobby.IsOwner();
            }
            else
            {
                SteamLobby lobby = TogetherManager.currentLobby;
                lobby.FetchAllMetadata();
                lobbyName = string.IsNullOrEmpty(lobby.name) ? lobby.owner + "'s Lobby" : lobby.name;
                lobbyOwner = lobby.owner;
                lobbyCapacity = lobby.GetCapacity();
                isLobbyOwner = lobby.IsOwner();
            }

            GUILayout.BeginVertical(boxStyle);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(lobbyName, subTitleStyle);
            GUILayout.Label(string.Format("房主 {0}     成员 {1}/{2}", lobbyOwner, TogetherManager.players.Count, lobbyCapacity), mutedStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("离开", GUILayout.Width(78f), GUILayout.Height(30f)))
            {
                NetworkHelper.LeaveLobby();
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                return;
            }

            GUI.enabled = isLobbyOwner;
            if (GUILayout.Button("解散", GUILayout.Width(86f), GUILayout.Height(30f)))
            {
                NetworkHelper.DisbandLobby();
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                return;
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            DrawPlayers();
            GUILayout.Space(8f);
            DrawVotePanel();
            GUILayout.EndVertical();
        }

        private void DrawPlayers()
        {
            lobbyScroll = GUILayout.BeginScrollView(lobbyScroll, false, true, GUILayout.Height(150f));
            foreach (RemotePlayer player in TogetherManager.players)
            {
                DrawPlayerRow(player);
            }
            GUILayout.EndScrollView();
        }

        private void DrawPlayerRow(RemotePlayer player)
        {
            Rect rowRect = GUILayoutUtility.GetRect(1f, 54f, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(rowRect, rowTexture);

            Rect avatarRect = new Rect(rowRect.x + 8f, rowRect.y + 7f, 40f, 40f);
            GUI.DrawTexture(avatarRect, player.pixmap != null ? player.pixmap : fallbackAvatar, ScaleMode.ScaleToFit);

            Rect nameRect = new Rect(rowRect.x + 58f, rowRect.y + 8f, rowRect.width - 170f, 22f);
            GUI.Label(nameRect, string.IsNullOrEmpty(player.userName) ? "Unknown Player" : player.userName, playerNameStyle);

            if (TogetherManager.ActiveLobby != null && player.IsUser(TogetherManager.ActiveLobby.ownerID))
            {
                Rect ownerRect = new Rect(rowRect.x + 58f, rowRect.y + 31f, 54f, 18f);
                GUI.DrawTexture(ownerRect, ownerTexture);
                GUI.Label(ownerRect, "房主", badgeStyle);
            }

            if (VoteManager.Instance.HasPlayerVotedYes(player))
            {
                Rect voteRect = new Rect(rowRect.x + rowRect.width - 46f, rowRect.y + 12f, 30f, 30f);
                GUI.DrawTexture(voteRect, voteTexture);
                int voteCount = VoteManager.Instance.GetActiveVotes().Count(vote => VoteManager.Instance.HasPlayerVotedYes(player, vote.voteTheme));
                GUI.Label(voteRect, voteCount > 1 ? "\u2713" + voteCount : "\u2713", voteBadgeStyle);
            }
        }
    }
}
