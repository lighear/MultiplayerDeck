using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using MultiplayerDeck.Network.Messages;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private void DrawVotePanel()
        {
            IReadOnlyList<VoteManager.VoteSession> sessions = VoteManager.Instance.GetActiveVotes();
            if (sessions.Count == 0) return;
            Divider();
            foreach (VoteManager.VoteSession session in sessions)
            {
                DrawVoteSession(session);
            }
        }

        private void DrawVoteSession(VoteManager.VoteSession session)
        {
            GUILayout.BeginVertical(boxStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GetVoteTitle(session.voteTheme), subTitleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(string.Format("{0}/{1}", VoteManager.Instance.GetYesVoteCount(session.voteTheme), session.GetTotalPlayerCount()), mutedStyle, GUILayout.Width(50f));
            GUILayout.EndHorizontal();

            var waiting = TogetherManager.players.Where(p => !VoteManager.Instance.HasPlayerVotedYes(p, session.voteTheme)).Select(p => p.userName);
            GUILayout.Label(string.Format(Loc.Text("MD_VotePanel_Waiting"), string.Join("、", waiting)), mutedStyle);
            GUILayout.BeginHorizontal();
            DrawVoteAction(session, null);
            GUILayout.EndHorizontal();
            if (VoteManager.Instance.HasLocalPlayerVotedYes(session.voteTheme)) DrawReminder(session, null);
            GUILayout.EndVertical();
        }

        private void DrawVoteAction(VoteManager.VoteSession session, Rect? bounds)
        {
            var manager = VoteManager.Instance;
            var theme = session.voteTheme;
            bool voted = manager.HasLocalPlayerVotedYes(theme);
            string label = string.Format(voted ? Loc.Text("MD_VotePanel_Withdraw") : Loc.Text("MD_VotePanel_Agree"), GetVoteTitle(theme));
            bool enabled = GUI.enabled;
            bool reminded = !voted && Time.unscaledTime < session.ReminderUntil;
            var oldColor = GUI.color;
            if (reminded)
            {
                label = Loc.Format("MD_Vote_Reminded", session.ReminderFrom, GetVoteTitle(theme));
                GUI.color = Color.Lerp(Color.white, amber, .55f + .35f * Mathf.Sin(Time.unscaledTime * 6));
            }
            GUI.enabled = enabled && (voted || manager.UnlockYesVoteButton(theme));
            bool clicked;
            if (bounds.HasValue)
            {
                label += "  " + manager.GetYesVoteCount(theme) + "/" + session.GetTotalPlayerCount();
                clicked = GUI.Button(bounds.Value, label, entryStyle);
            }
            else clicked = GUILayout.Button(label, entryStyle);
            GUI.enabled = enabled;
            GUI.color = oldColor;
            if (clicked) manager.Vote(theme, voted);
        }

        private void DrawReminder(VoteManager.VoteSession session, Rect? bounds)
        {
            string label = Loc.Text("MD_Vote_Remind");
            if (!(bounds.HasValue ? GUI.Button(bounds.Value, label, smallButton) : GUILayout.Button(label, smallButton))) return;
            foreach (var player in TogetherManager.players.Where(p => !VoteManager.Instance.HasPlayerVotedYes(p, session.voteTheme)))
            {
                ulong id = player.steamUser.m_SteamID;
                MessageDispatcher.SendTo(new VoteReminder { Theme = session.voteTheme, Recipient = id }, id);
            }
        }

        private static string GetVoteTitle(VoteManager.VoteTheme voteTheme)
        {
            switch (voteTheme)
            {
                case VoteManager.VoteTheme.TurnEnd:
                    return Loc.Text("MD_VotePanel_EndTurn");
                case VoteManager.VoteTheme.NextStage:
                    return Loc.Text("MD_VotePanel_NextStage");
                case VoteManager.VoteTheme.EnterCrimson:
                    return Loc.Text("MD_VotePanel_EnterCrimson");
                case VoteManager.VoteTheme.EnterAzar:
                    return Loc.Text("MD_VotePanel_EnterAzar");
                default:
                    return voteTheme.ToString();
            }
        }
    }
}
