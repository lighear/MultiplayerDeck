using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using System.Linq;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private void DrawLobby()
        {
            ILobby lobby = TogetherManager.ActiveLobby;
            bool host = lobby.IsOwner();
            string roomName = string.IsNullOrEmpty(lobby.name) ? lobby.owner + " 的房间" : lobby.name;
            GUILayout.BeginHorizontal();
            GUILayout.Label(roomName, subTitleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(TogetherManager.IsLanMode ? "局域网" : "Steam", mutedStyle);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUILayout.Label($"房间成员   {TogetherManager.players.Count} / {lobby.GetCapacity()}", mutedStyle);
            foreach (var player in TogetherManager.players) DrawPlayerRow(player);

            if (TogetherManager.IsLanMode && host)
            {
                GUILayout.Space(5f);
                GUILayout.BeginHorizontal();
                string address = InviteAddress + ":" + NetworkHelper.lan.Port;
                GUILayout.TextField(address, inputStyle);
                if (GUILayout.Button("复制邀请地址", entryStyle, GUILayout.Width(112))) GUIUtility.systemCopyBuffer = address;
                GUILayout.EndHorizontal();
            }
            else if (!TogetherManager.IsLanMode && GUILayout.Button("邀请 Steam 好友", entryStyle))
                Steamworks.SteamFriends.ActivateGameOverlayInviteDialog(lobby.GetID());

            if (RoomDeparture.ShowInRoom && BattleSystem.instance == null)
            {
                Divider();
                if (RoomDeparture.ResumeVoteVisible) DrawResumeAction();
                else if (RoomDeparture.Status == null) DrawReadyAction();
                else GUILayout.Label(RoomDeparture.Status + " · " + RoomDeparture.StatusDetail, mutedStyle);
            }
            if (FieldBattleLaunch.WaitingForChoice) GUILayout.Label("队友已发起战斗，完成当前选择后自动加入", mutedStyle);
            DrawVotePanel();
            Divider();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("离开房间", smallButton)) NetworkHelper.LeaveLobby();
            if (host && GUILayout.Button("解散房间", smallButton)) NetworkHelper.DisbandLobby();
            GUILayout.FlexibleSpace();
            if (playtest && !practiceStarted && BattleSystem.instance == null && TogetherManager.players.Count >= 2 &&
                GUILayout.Button("练习战 · 两边各点一次", smallButton)) BeginPractice();
            GUILayout.EndHorizontal();
        }

        private void DrawReadyAction()
        {
            int count = TogetherManager.players.Count(p => RoomDeparture.Progress(p) >= MemberProgress.Ready);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label($"{count} / {TogetherManager.players.Count} 人已准备", subTitleStyle);
            GUILayout.Label(RoomDeparture.BlockReason ?? (TogetherManager.players.Count < 2 ?
                "等待伙伴加入，可提前准备" : "全员准备后，自动进入选人"), mutedStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            bool previous = GUI.enabled;
            GUI.enabled = previous && RoomDeparture.CanToggle;
            bool ready = RoomDeparture.AmReady;
            if (GUILayout.Button(ready ? "取消准备" : "点击准备", ready ? entryStyle : primaryButton,
                GUILayout.Width(124), GUILayout.Height(40))) RoomDeparture.ToggleReady();
            GUI.enabled = previous;
            GUILayout.EndHorizontal();
        }

        private void DrawResumeAction()
        {
            int votes = TogetherManager.players.Count(p => RoomDeparture.Progress(p) == MemberProgress.ResumeReady);
            GUILayout.Label($"继续上次冒险   {votes} / {TogetherManager.players.Count}", subTitleStyle);
            GUILayout.Label(RoomDeparture.OnAdventureMap ? "你已读档。投票后留在当前地图，等队友载入" :
                RoomDeparture.HasSave ? "全员同意后，自动读取当前槽位的冒险存档" : "请在主菜单选择有本次冒险存档的槽位", mutedStyle);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && RoomDeparture.CanVoteResume;
            bool mayWithdraw = RoomDeparture.ResumeVoted && !RoomDeparture.NeedsResumeConfirmation;
            string action = RoomDeparture.NeedsResumeConfirmation ? "确认并读取当前存档" : mayWithdraw ? "撤回读档投票" : "投票继续游戏";
            if (GUILayout.Button(action, mayWithdraw ? entryStyle : primaryButton))
                RoomDeparture.ToggleResume();
            GUI.enabled = enabled;
        }

        private void DrawPlayerRow(RemotePlayer player)
        {
            Rect row = GUILayoutUtility.GetRect(1f, 46f, GUILayout.ExpandWidth(true));
            Fill(row, surface, 4f);
            var avatar = new Rect(row.x + 8f, row.y + 6f, 34f, 34f);
            string name = string.IsNullOrEmpty(player.userName) ? "未命名玩家" : player.userName;
            if (player.pixmap != null) GUI.DrawTexture(avatar, player.pixmap, ScaleMode.ScaleToFit);
            else
            {
                Fill(avatar, new Color(.19f, .30f, .35f), 4f);
                GUI.Label(avatar, System.Globalization.StringInfo.GetNextTextElement(name), avatarStyle);
            }

            float right = row.xMax - 9f;
            bool self = player.IsUser(TogetherManager.currentUser.steamUser);
            if (!self && (CanInspectMap || BattlePartyStatusMessage.CurrentBattle != null))
            {
                right -= 77f;
                if (GUI.Button(new Rect(right, row.y + 9f, 77f, 27f), "查看队伍", smallButton)) OpenParty(player);
            }
            string status = null;
            bool active = false;
            if (RoomDeparture.ShowInRoom)
            {
                status = RoomDeparture.MemberLabel(player);
                active = RoomDeparture.Progress(player) != MemberProgress.Idle;
            }
            else if (VoteManager.Instance.HasPlayerVotedYes(player))
            {
                int votes = VoteManager.Instance.GetActiveVotes().Count(v => VoteManager.Instance.HasPlayerVotedYes(player, v.voteTheme));
                status = votes > 1 ? "已同意 ×" + votes : "已同意";
                active = true;
            }
            if (status != null)
            {
                right -= 74f;
                Fill(new Rect(right, row.center.y - 3f, 6f, 6f), active ? mint : quiet, 3f);
                GUI.Label(new Rect(right + 11f, row.y, 63f, row.height), status, mutedStyle);
            }
            float left = avatar.xMax + 10f;
            GUI.Label(new Rect(left, row.y + 3f, Mathf.Max(0f, right - left), 23f), name, playerNameStyle);
            string role = player.IsUser(TogetherManager.ActiveLobby.ownerID) ? "房主" : "成员";
            GUI.Label(new Rect(left, row.y + 24f, 96f, 18f), self ? role + " · 你" : role, mutedStyle);
            GUILayout.Space(3f);
        }
    }
}
