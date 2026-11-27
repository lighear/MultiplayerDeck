using UnityEngine;
using System.Collections.Generic;
using System.Linq;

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

            var waiting = TogetherManager.players.Where(p => !VoteManager.Instance.HasPlayerVotedYes(p, session.voteTheme)).Select(p => p.userName);
            GUILayout.Label("等待 " + string.Join("、", waiting), mutedStyle);
            GUILayout.BeginHorizontal();
            bool voted = VoteManager.Instance.HasLocalPlayerVotedYes(session.voteTheme);
            GUI.enabled = voted || VoteManager.Instance.UnlockYesVoteButton(session.voteTheme);
            string action = voted ? "已同意 · 撤回" : "同意" + GetVoteTitle(session.voteTheme);
            if (GUILayout.Button(action, GUILayout.Height(32f))) VoteManager.Instance.Vote(session.voteTheme, voted);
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
