using MultiplayerDeck.Network;
using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private string connectionNotice;
        private string inviteAddress;
        private bool manualAddress;
        private LanManager Lan => NetworkHelper.lan ?? (NetworkHelper.lan = new LanManager());
        private string InviteAddress
        {
            get
            {
                if (inviteAddress != null) return inviteAddress;
                try
                {
                    inviteAddress = Dns.GetHostAddresses(Dns.GetHostName())
                        .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))?.ToString();
                }
                catch (SocketException) { }
                return inviteAddress ?? "127.0.0.1";
            }
        }

        private void DrawNoLobby()
        {
            GUILayout.BeginVertical(boxStyle);
            int mode = GUILayout.Toolbar(useLanMode ? 1 : 0, new[] { "Steam 好友", "局域网" });
            if ((mode == 1) != useLanMode) connectionNotice = null;
            useLanMode = mode == 1;

            if (useLanMode) DrawLan();
            else DrawSteam();
            if (!string.IsNullOrEmpty(connectionNotice)) GUILayout.Label(connectionNotice, mutedStyle);
            GUILayout.EndVertical();
        }

        private void DrawSteam()
        {
            if (!steamInitialized)
            {
                GUILayout.Label("Steam 尚未就绪。同一网络的玩家可以使用局域网。", mutedStyle);
                if (GUILayout.Button("切换到局域网")) useLanMode = true;
                return;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("创建 Steam 房间", GUILayout.Height(32))) NetworkHelper.CreateLobby();
            if (GUILayout.Button("查找房间", GUILayout.Height(32)))
            {
                NetworkHelper.GetLobbies();
                connectionNotice = "可加入的房间会显示在这里，也可以接受好友的 Steam 邀请。";
            }
            GUILayout.EndHorizontal();
            foreach (var room in NetworkHelper.lobbies)
                if (GUILayout.Button("加入  " + room.owner + " 的房间    " + room.GetMemberCount() + "/" + room.GetCapacity()))
                    room.Join();
        }

        private void DrawLan()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("你的昵称", GUILayout.Width(76));
            lanPlayerName = GUILayout.TextField(lanPlayerName, 32);
            GUILayout.EndHorizontal();
            if (Lan.Connecting)
            {
                GUILayout.Label("正在连接 " + lanIp + " …", mutedStyle);
                if (GUILayout.Button("取消连接")) Lan.Disconnect();
                return;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("创建房间", GUILayout.Height(32))) ConnectLan(true);
            GUI.enabled = !Lan.Searching;
            if (GUILayout.Button(Lan.Searching ? "搜索中…" : "搜索附近房间", GUILayout.Height(32)))
            {
                if (TryPort(out int port)) RunConnection(() => Lan.DiscoverLobbies(port));
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            foreach (var room in Lan.DiscoveredLobbies)
                if (GUILayout.Button("加入  " + room.Name + "    " + room.PlayerCount + "/4"))
                {
                    lanIp = room.IpAddress;
                    lanPort = room.Port.ToString();
                    ConnectLan(false);
                }

            manualAddress = GUILayout.Toggle(manualAddress, "使用地址加入 / 更改端口");
            if (manualAddress)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("房主地址", GUILayout.Width(76));
                lanIp = GUILayout.TextField(lanIp, 48);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("端口", GUILayout.Width(76));
                lanPort = GUILayout.TextField(lanPort, 5);
                GUILayout.EndHorizontal();
                if (GUILayout.Button("连接到房主")) ConnectLan(false);
            }
            if (!string.IsNullOrEmpty(Lan.Status)) GUILayout.Label(Lan.Status, mutedStyle);
        }

        private bool TryPort(out int port)
        {
            if (int.TryParse(lanPort, out port) && port > 0 && port <= 65535) return true;
            connectionNotice = "请输入 1 到 65535 之间的端口。";
            return false;
        }

        private void ConnectLan(bool host)
        {
            if (string.IsNullOrWhiteSpace(lanPlayerName)) { connectionNotice = "先填写你的昵称。"; return; }
            if (!host)
            {
                var parts = lanIp.Trim().Split(':');
                if (parts.Length == 2) { lanIp = parts[0]; lanPort = parts[1]; }
                if (!IPAddress.TryParse(lanIp, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
                { connectionNotice = "请输入房主的 IPv4 地址，可以直接粘贴地址和端口。"; return; }
            }
            if (!TryPort(out int port)) return;
            RunConnection(() =>
            {
                if (host) Lan.HostLobby(port, lanPlayerName.Trim());
                else Lan.JoinLobby(lanIp.Trim(), port, lanPlayerName.Trim());
            });
        }

        private void RunConnection(Action action)
        {
            try { connectionNotice = null; action(); }
            catch (SocketException ex) { connectionNotice = "连接失败：" + ex.Message; }
        }
    }
}
