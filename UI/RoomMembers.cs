using MultiplayerDeck.Network;
using System.Linq;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private void DrawLobby()
        {
            ILobby lobby = TogetherManager.ActiveLobby;
            bool isLobbyOwner = lobby.IsOwner();
            string lobbyName = string.IsNullOrEmpty(lobby.name) ? lobby.owner + " 的房间" : lobby.name;

            GUILayout.BeginVertical(boxStyle);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(lobbyName, subTitleStyle);
            GUILayout.Label(string.Format("房主 {0}     成员 {1}/{2}", lobby.owner, TogetherManager.players.Count, lobby.GetCapacity()), mutedStyle);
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
            if (TogetherManager.IsLanMode && isLobbyOwner)
            {
                GUILayout.Label("邀请同一网络的朋友，发送下方地址和端口", mutedStyle);
                string address = InviteAddress + ":" + NetworkHelper.lan.Port;
                GUILayout.BeginHorizontal();
                GUILayout.TextField(address);
                if (GUILayout.Button("复制地址", GUILayout.Width(86))) GUIUtility.systemCopyBuffer = address;
                GUILayout.EndHorizontal();
            }
            if (!TogetherManager.IsLanMode && GUILayout.Button("邀请 Steam 好友"))
                Steamworks.SteamFriends.ActivateGameOverlayInviteDialog(lobby.GetID());
            if (RoomDeparture.ShowInRoom && BattleSystem.instance == null)
            {
                GUILayout.Label(RoomDeparture.Status ?? RoomDeparture.BlockReason ??
                    (TogetherManager.players.Count < 2 ? "等待伙伴加入，可提前准备" : "全员准备后开始选人，选定后自动进入迷雾庭院"), mutedStyle);
                if (RoomDeparture.Status == null)
                {
                    GUI.enabled = RoomDeparture.CanToggle;
                    if (GUILayout.Button(RoomDeparture.AmReady ? "撤销准备" : "准备出发", GUILayout.Height(32f)))
                        RoomDeparture.ToggleReady();
                    GUI.enabled = true;
                }
            }
            if (FieldBattleLaunch.WaitingForChoice) GUILayout.Label("队友已发起战斗，完成当前选择后自动加入", mutedStyle);
            if (playtest && !practiceStarted && BattleSystem.instance == null && TogetherManager.players.Count >= 2 && GUILayout.Button("进入练习战斗（两个窗口各点一次）")) BeginPractice();
            DrawPlayers();
            GUILayout.Space(8f);
            DrawVotePanel();
            GUILayout.EndVertical();
        }

        private void DrawPlayers()
        {
            lobbyScroll = GUILayout.BeginScrollView(lobbyScroll, false, true, GUILayout.Height(Mathf.Min(4, TogetherManager.players.Count) * 58f + 4f));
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

            if (player.pixmap == null && !string.IsNullOrEmpty(player.userName))
                GUI.Label(avatarRect, player.userName.Substring(0, 1), voteBadgeStyle);

            Rect nameRect = new Rect(rowRect.x + 58f, rowRect.y + 5f, rowRect.width - 170f, 22f);
            GUI.Label(nameRect, string.IsNullOrEmpty(player.userName) ? "未命名玩家" : player.userName + (player == TogetherManager.currentUser ? "（你）" : ""), playerNameStyle);
            if (RoomDeparture.ShowInRoom)
                GUI.Label(new Rect(rowRect.x + 120f, rowRect.y + 28f, 86f, 22f), RoomDeparture.MemberLabel(player), mutedStyle);
            if (CanInspectMap && !player.IsUser(TogetherManager.currentUser.steamUser) &&
                GUI.Button(new Rect(rowRect.xMax - 118f, rowRect.y + 12f, 66f, 28f), "查看队伍"))
                OpenParty(player);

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
