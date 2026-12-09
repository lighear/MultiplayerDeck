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
            if (VoteManager.Instance.HasLocalPlayerVotedYes(session.voteTheme) && !VoteManager.TravelPaused(session.voteTheme)) DrawReminder(session, null);
            DrawVoteAction(session, null);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawVoteAction(VoteManager.VoteSession session, Rect? bounds)
        {
            var manager = VoteManager.Instance;
            var theme = session.voteTheme;
            bool voted = manager.HasLocalPlayerVotedYes(theme);
            bool automatic = theme == VoteManager.VoteTheme.TurnEnd && SharedBattleEnding.SittingOut;
            string label = automatic ? GetVoteTitle(theme) :
                string.Format(voted ? Loc.Text("MD_VotePanel_Withdraw") : Loc.Text("MD_VotePanel_Agree"), GetVoteTitle(theme));
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !automatic && (voted || manager.UnlockYesVoteButton(theme));
            bool clicked;
            if (bounds.HasValue)
            {
                label += "  " + manager.GetYesVoteCount(theme) + "/" + session.GetTotalPlayerCount();
                clicked = GUI.Button(bounds.Value, label, entryStyle);
            }
            else clicked = GUILayout.Button(label, entryStyle);
            GUI.enabled = enabled;
            if (clicked) manager.Vote(theme, voted);
        }

        private const float ReminderWidth = 76f;
        private void DrawReminder(VoteManager.VoteSession session, Rect? bounds)
        {
            if (SharedBattleEnding.SittingOut && session.voteTheme == VoteManager.VoteTheme.TurnEnd) return;
            string label = Loc.Text("MD_Vote_Remind");
            if (!(bounds.HasValue ? GUI.Button(bounds.Value, label, entryStyle) : GUILayout.Button(label, entryStyle, GUILayout.Width(ReminderWidth)))) return;
            VoteReminder.Send(session.voteTheme);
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
                case VoteManager.VoteTheme.AzarBattle:
                    return Loc.Text("MD_VotePanel_EnterAzar");
                case VoteManager.VoteTheme.MasterBattle:
                case VoteManager.VoteTheme.MasterFinalBattle:
                    return Loc.Text("MD_VotePanel_MasterBattle");
                default:
                    return voteTheme.ToString();
            }
        }
    }
}
