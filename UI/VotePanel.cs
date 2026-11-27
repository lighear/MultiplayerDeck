using UnityEngine;
using System.Collections.Generic;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private void DrawVotePanel()
        {
            IReadOnlyList<VoteManager.VoteSession> sessions = VoteManager.Instance.GetActiveVotes();
            GUILayout.BeginVertical(boxStyle);
            if (sessions.Count == 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("暂无投票", mutedStyle);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                return;
            }

            foreach (VoteManager.VoteSession session in sessions)
            {
                DrawVoteSession(session);
            }
            GUILayout.EndVertical();
        }

        private void DrawVoteSession(VoteManager.VoteSession session)
        {
            GUILayout.BeginVertical(boxStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GetVoteTitle(session.voteTheme), subTitleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(string.Format("{0}/{1}", VoteManager.Instance.GetYesVoteCount(session.voteTheme), session.GetTotalPlayerCount()), mutedStyle, GUILayout.Width(50f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUI.enabled = VoteManager.Instance.UnlockYesVoteButton(session.voteTheme);
            if (GUILayout.Button("同意", GUILayout.Height(28f)))
            {
                VoteManager.Instance.Vote(session.voteTheme);
            }
            GUI.enabled = VoteManager.Instance.HasLocalPlayerVotedYes(session.voteTheme);
            if (GUILayout.Button("撤回", GUILayout.Height(28f)))
            {
                VoteManager.Instance.Vote(session.voteTheme, true);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private static string GetVoteTitle(VoteManager.VoteTheme voteTheme)
        {
            switch (voteTheme)
            {
                case VoteManager.VoteTheme.TurnEnd:
                    return "结束回合";
                case VoteManager.VoteTheme.NextStage:
                    return "进入下一层";
                case VoteManager.VoteTheme.FirstStage:
                    return "进入迷雾庭院";
                case VoteManager.VoteTheme.EnterCrimson:
                    return "进入荒野";
                case VoteManager.VoteTheme.EnterAzar:
                    return "挑战阿扎尔";
                default:
                    return voteTheme.ToString();
            }
        }
    }
}
