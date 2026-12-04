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
            string roomName = string.IsNullOrEmpty(lobby.name) ? Loc.Format("MD_LanLobby_RoomName", lobby.owner) : lobby.name;
            GUILayout.BeginHorizontal();
            GUILayout.Label(roomName, subTitleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(TogetherManager.IsLanMode ? Loc.Text("MD_ConnectionPanel_Lan") : "Steam", mutedStyle);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUILayout.Label(Loc.Format("MD_RoomMembers_Members", TogetherManager.players.Count, lobby.GetCapacity()), mutedStyle);
            foreach (var player in TogetherManager.players) DrawPlayerRow(player);

            if (TogetherManager.IsLanMode && host && !RoomDeparture.Started)
            {
                GUILayout.Space(5f);
                GUILayout.BeginHorizontal();
                string address = InviteAddress + ":" + NetworkHelper.lan.Port;
                GUILayout.TextField(address, inputStyle);
                if (GUILayout.Button(Loc.Text("MD_RoomMembers_CopyAddress"), entryStyle, GUILayout.Width(112))) GUIUtility.systemCopyBuffer = address;
                GUILayout.EndHorizontal();
            }
            else if (!TogetherManager.IsLanMode && !RoomDeparture.Started && GUILayout.Button(Loc.Text("MD_RoomMembers_Invite"), entryStyle))
                Steamworks.SteamFriends.ActivateGameOverlayInviteDialog(lobby.GetID());

            if (RoomDeparture.ShowInRoom && BattleSystem.instance == null)
            {
                Divider();
                if (RoomDeparture.ResumeVoteVisible) DrawResumeAction();
                if (RoomDeparture.RestartVoteVisible) DrawRestartAction();
                else if (!RoomDeparture.ResumeVoteVisible)
                {
                    if (RoomDeparture.Status == null) DrawReadyAction();
                    else GUILayout.Label(RoomDeparture.Status + " · " + RoomDeparture.StatusDetail, mutedStyle);
                }
            }
            if (FieldBattleLaunch.WaitingForChoice) GUILayout.Label(Loc.Text("MD_RoomMembers_BattleJoin"), mutedStyle);
            DrawVotePanel();
            Divider();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Loc.Text("MD_RoomMembers_Leave"), smallButton)) NetworkHelper.LeaveLobby();
            if (host && GUILayout.Button(Loc.Text("MD_RoomMembers_Disband"), smallButton)) NetworkHelper.DisbandLobby();
            GUILayout.FlexibleSpace();
            if (playtest && !practiceStarted && BattleSystem.instance == null && TogetherManager.players.Count >= 2 &&
                GUILayout.Button(Loc.Text("MD_RoomMembers_Practice"), smallButton)) BeginPractice();
            GUILayout.EndHorizontal();
        }

        private void DrawReadyAction()
        {
            int count = TogetherManager.players.Count(p => RoomDeparture.Progress(p) == MemberProgress.Ready || RoomDeparture.Progress(p) == MemberProgress.Selected);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(Loc.Format("MD_RoomMembers_ReadyCount", count, TogetherManager.players.Count), subTitleStyle);
            GUILayout.Label(RoomDeparture.BlockReason ?? (TogetherManager.players.Count < 2 ?
                Loc.Text("MD_RoomMembers_WaitForPlayers") : Loc.Text("MD_RoomMembers_ReadyHint")), mutedStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            bool previous = GUI.enabled;
            GUI.enabled = previous && RoomDeparture.CanToggle;
            bool ready = RoomDeparture.AmReady;
            if (GUILayout.Button(ready ? Loc.Text("MD_RoomMembers_Unready") : Loc.Text("MD_RoomMembers_Ready"), ready ? entryStyle : primaryButton,
                GUILayout.Width(124), GUILayout.Height(40))) RoomDeparture.ToggleReady();
            GUI.enabled = previous;
            GUILayout.EndHorizontal();
        }

        private void DrawResumeAction()
        {
            int votes = TogetherManager.players.Count(p => RoomDeparture.Progress(p) == MemberProgress.ResumeReady);
            GUILayout.Label(Loc.Format("MD_RoomMembers_ResumeCount", votes, TogetherManager.players.Count), subTitleStyle);
            GUILayout.Label(RoomDeparture.OnAdventureMap ? Loc.Text("MD_RoomMembers_WaitForLoad") :
                RoomDeparture.HasSave ? Loc.Text("MD_RoomMembers_LoadHint") : Loc.Text("MD_RoomMembers_SelectSlot"), mutedStyle);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && RoomDeparture.CanVoteResume;
            bool mayWithdraw = RoomDeparture.ResumeVoted && !RoomDeparture.NeedsResumeConfirmation;
            string action = RoomDeparture.NeedsResumeConfirmation ? Loc.Text("MD_RoomMembers_ConfirmLoad") : mayWithdraw ? Loc.Text("MD_RoomMembers_WithdrawLoad") : Loc.Text("MD_RoomMembers_VoteLoad");
            if (GUILayout.Button(action, mayWithdraw ? entryStyle : primaryButton))
                RoomDeparture.ToggleResume();
            GUI.enabled = enabled;
        }

        private void DrawRestartAction()
        {
            int votes = TogetherManager.players.Count(p => RoomDeparture.Progress(p) == MemberProgress.Ready);
            GUILayout.Label(Loc.Format("MD_RoomMembers_RestartCount", votes, TogetherManager.players.Count), subTitleStyle);
            GUILayout.Label(RoomDeparture.BlockReason ?? Loc.Text("MD_RoomMembers_RestartHint"), mutedStyle);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && RoomDeparture.CanToggle;
            bool voted = RoomDeparture.AmReady;
            if (GUILayout.Button(Loc.Text(voted ? "MD_RoomMembers_WithdrawRestart" : "MD_RoomMembers_VoteRestart"), voted ? entryStyle : primaryButton))
                RoomDeparture.ToggleReady();
            GUI.enabled = enabled;
        }

        private void DrawPlayerRow(RemotePlayer player)
        {
            Rect row = GUILayoutUtility.GetRect(1f, 46f, GUILayout.ExpandWidth(true));
            Fill(row, surface, 4f);
            var avatar = new Rect(row.x + 8f, row.y + 6f, 34f, 34f);
            string name = string.IsNullOrEmpty(player.userName) ? Loc.Text("MD_ExchangeRecipientPicker_Unnamed") : player.userName;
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
                if (GUI.Button(new Rect(right, row.y + 9f, 77f, 27f), Loc.Text("MD_RoomMembers_Inspect"), smallButton)) OpenParty(player);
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
                status = votes > 1 ? Loc.Format("MD_RoomMembers_Votes", votes) : Loc.Text("MD_RoomMembers_Yes");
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
            string role = player.IsUser(TogetherManager.ActiveLobby.ownerID) ? Loc.Text("MD_RoomMembers_Host") : Loc.Text("MD_RoomMembers_Member");
            GUI.Label(new Rect(left, row.y + 24f, 96f, 18f), self ? Loc.Format("MD_RoomMembers_Self", role) : role, mutedStyle);
            GUILayout.Space(3f);
        }
    }
}
