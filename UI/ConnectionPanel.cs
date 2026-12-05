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
        private bool friendsOnly;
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
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Loc.Text("MD_ConnectionPanel_SteamFriends"), useLanMode ? entryStyle : selectedTab) && useLanMode)
            { useLanMode = false; connectionNotice = null; }
            if (GUILayout.Button(Loc.Text("MD_ConnectionPanel_Lan"), useLanMode ? selectedTab : entryStyle) && !useLanMode)
            { useLanMode = true; connectionNotice = null; }
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);
            GUILayout.BeginVertical(boxStyle);

            if (useLanMode) DrawLan();
            else DrawSteam();
            if (!string.IsNullOrEmpty(connectionNotice)) GUILayout.Label(connectionNotice, mutedStyle);
            GUILayout.EndVertical();
        }

        private void DrawSteam()
        {
            if (!steamInitialized)
            {
                GUILayout.Label(Loc.Text("MD_ConnectionPanel_SteamUnavailable"), mutedStyle);
                if (GUILayout.Button(Loc.Text("MD_ConnectionPanel_SwitchLan"), entryStyle)) useLanMode = true;
                return;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Loc.Text("MD_ConnectionPanel_CreateSteam"), primaryButton)) NetworkHelper.CreateLobby();
            if (GUILayout.Button(Loc.Text("MD_ConnectionPanel_FindRoom"), entryStyle, GUILayout.Height(40)))
            {
                NetworkHelper.GetLobbies();
                connectionNotice = Loc.Text("MD_ConnectionPanel_JoinHint");
            }
            GUILayout.EndHorizontal();
            friendsOnly = GUILayout.Toggle(friendsOnly, Loc.Text("MD_ConnectionPanel_FriendsOnly"));
            foreach (var room in VisibleSteamRooms())
                if (GUILayout.Button(Loc.Format("MD_ConnectionPanel_JoinSteam", room.owner, room.GetMemberCount(), room.GetCapacity()), entryStyle))
                    room.Join();
        }

        private System.Collections.Generic.IEnumerable<SteamLobby> VisibleSteamRooms() => friendsOnly
            ? NetworkHelper.lobbies.Where(room => Steamworks.SteamFriends.HasFriend(room.ownerID, Steamworks.EFriendFlags.k_EFriendFlagImmediate))
            : NetworkHelper.lobbies;

        private void DrawLan()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Loc.Text("MD_ConnectionPanel_Nickname"), mutedStyle, GUILayout.Width(68));
            lanPlayerName = GUILayout.TextField(lanPlayerName, 32, inputStyle);
            GUILayout.EndHorizontal();
            if (Lan.Connecting)
            {
                GUILayout.Label(Loc.Format("MD_ConnectionPanel_Connecting", lanIp), mutedStyle);
                if (GUILayout.Button(Loc.Text("MD_ConnectionPanel_Cancel"), entryStyle)) Lan.Disconnect();
                return;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Loc.Text("MD_ConnectionPanel_CreateLan"), primaryButton)) ConnectLan(true);
            GUI.enabled = !Lan.Searching;
            if (GUILayout.Button(Lan.Searching ? Loc.Text("MD_ConnectionPanel_Searching") : Loc.Text("MD_ConnectionPanel_SearchNearby"), entryStyle, GUILayout.Height(40)))
            {
                if (TryPort(out int port)) RunConnection(() => Lan.DiscoverLobbies(port));
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            foreach (var room in Lan.DiscoveredLobbies)
                if (GUILayout.Button(Loc.Format("MD_ConnectionPanel_JoinLan", room.Name, room.PlayerCount), entryStyle))
                {
                    lanIp = room.IpAddress;
                    lanPort = room.Port.ToString();
                    ConnectLan(false);
                }

            GUILayout.Space(4f);
            if (GUILayout.Button(manualAddress ? Loc.Text("MD_ConnectionPanel_HideAddress") : Loc.Text("MD_ConnectionPanel_ShowAddress"), smallButton))
                manualAddress = !manualAddress;
            if (manualAddress)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Loc.Text("MD_ConnectionPanel_Address"), mutedStyle, GUILayout.Width(68));
                lanIp = GUILayout.TextField(lanIp, 48, inputStyle);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label(Loc.Text("MD_ConnectionPanel_Port"), mutedStyle, GUILayout.Width(68));
                lanPort = GUILayout.TextField(lanPort, 5, inputStyle);
                GUILayout.EndHorizontal();
                if (GUILayout.Button(Loc.Text("MD_ConnectionPanel_Connect"), entryStyle)) ConnectLan(false);
            }
            if (!string.IsNullOrEmpty(Lan.Status)) GUILayout.Label(Lan.Status, mutedStyle);
        }

        private bool TryPort(out int port)
        {
            if (int.TryParse(lanPort, out port) && port > 0 && port <= 65535) return true;
            connectionNotice = Loc.Text("MD_ConnectionPanel_InvalidPort");
            return false;
        }

        private void ConnectLan(bool host)
        {
            if (string.IsNullOrWhiteSpace(lanPlayerName)) { connectionNotice = Loc.Text("MD_ConnectionPanel_MissingName"); return; }
            if (!host)
            {
                var parts = lanIp.Trim().Split(':');
                if (parts.Length == 2) { lanIp = parts[0]; lanPort = parts[1]; }
                if (!IPAddress.TryParse(lanIp, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
                { connectionNotice = Loc.Text("MD_ConnectionPanel_InvalidAddress"); return; }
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
            catch (SocketException ex) { connectionNotice = Loc.Format("MD_ConnectionPanel_Failed", ex.Message); }
        }
    }
}
