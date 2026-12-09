using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MultiplayerDeck
{
    public class VoteManager
    {
        public enum VoteTheme
        {
            TurnEnd,
            NextStage,
            EnterCrimson = 3, // Wire value 2 was the original courtyard vote.
            EnterAzar,
            AzarBattle,
            MasterBattle,
            MasterFinalBattle
        }

        public class VoteSession
        {
            public VoteTheme voteTheme;
            public Dictionary<ulong, bool> playerVotes = new Dictionary<ulong, bool>();
            public Action onVoteComplete;
            public bool isActive;
            internal string ReminderFrom;
            internal float ReminderUntil;
            internal byte SentReminderNote;
            internal float LastReminderSent = float.NegativeInfinity;

            public bool IsCompleted
            {
                get
                {
                    if (!isActive)
                    {
                        return true;
                    }
                    return AreAllPlayersVoted() && playerVotes.Values.All(vote => vote);
                }
            }

            private bool AreAllPlayersVoted()
            {
                return playerVotes.Count >= GetTotalPlayerCount();
            }

            public int GetTotalPlayerCount()
            {
                if (TogetherManager.ActiveLobby != null)
                {
                    return Math.Max(1, TogetherManager.players.Count);
                }
                return 1;
            }
        }

        private static VoteManager _instance;
        public static VoteManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new VoteManager();
                }
                return _instance;
            }
        }

        private readonly Dictionary<VoteTheme, VoteSession> activeVotes = new Dictionary<VoteTheme, VoteSession>();
        private readonly Dictionary<VoteTheme, Action> voteCallbacks = new Dictionary<VoteTheme, Action>();

        public event Action<VoteSession> OnVoteStarted;
        public event Action<VoteSession> OnVoteUpdated;
        public event Action<VoteSession> OnVoteEnded;

        public bool syncing;
        private BattleActWindow votedHand;
        private bool deferredTravel;

        internal static bool TravelPaused(VoteTheme theme) => theme != VoteTheme.TurnEnd && FieldBattleLaunch.BlocksTravel;

        public IReadOnlyList<VoteSession> GetActiveVotes()
        {
            return activeVotes.Values.Where(vote => vote != null && vote.isActive).OrderBy(vote => vote.voteTheme).ToList();
        }

        public bool HasActiveVote(VoteTheme voteTheme)
        {
            VoteSession session;
            return activeVotes.TryGetValue(voteTheme, out session) && session != null && session.isActive;
        }

        internal VoteSession LatestReminder()
        {
            VoteSession latest = null;
            float until = Time.unscaledTime;
            foreach (var session in activeVotes.Values)
            {
                if (!session.isActive || session.ReminderUntil <= until || HasLocalPlayerVotedYes(session.voteTheme)) continue;
                latest = session;
                until = session.ReminderUntil;
            }
            return latest;
        }

        public VoteSession GetVote(VoteTheme voteTheme)
        {
            VoteSession session;
            if (activeVotes.TryGetValue(voteTheme, out session) && session != null && session.isActive)
            {
                return session;
            }
            return null;
        }

        public void StartVote(VoteTheme voteTheme)
        {
            StartVoteInternal(voteTheme, GetCallbackForTheme(voteTheme), true);
        }

        public void StartVote(VoteTheme voteTheme, Action onVoteComplete)
        {
            StartVoteInternal(voteTheme, onVoteComplete, true);
        }

        public void StartVoteFromNetwork(VoteTheme voteTheme)
        {
            if (syncing || !Enum.IsDefined(typeof(VoteTheme), voteTheme))
            {
                return;
            }
            StartVoteInternal(voteTheme, GetCallbackForTheme(voteTheme), false);
        }

        private VoteSession StartVoteInternal(VoteTheme voteTheme, Action onVoteComplete, bool broadcast)
        {
            if (voteTheme == VoteTheme.EnterCrimson && WildernessVisited) return null;
            VoteSession existing = GetVote(voteTheme);
            if (existing != null)
            {
                return existing;
            }

            if (onVoteComplete != null)
            {
                voteCallbacks[voteTheme] = onVoteComplete;
            }

            VoteSession session = new VoteSession
            {
                voteTheme = voteTheme,
                onVoteComplete = onVoteComplete ?? GetCallbackForTheme(voteTheme),
                isActive = true
            };

            foreach (RemotePlayer player in TogetherManager.players)
            {
                session.playerVotes[player.steamUser.m_SteamID] = false;
            }
            if (TogetherManager.currentUser != null && !session.playerVotes.ContainsKey(TogetherManager.currentUser.steamUser.m_SteamID))
            {
                session.playerVotes[TogetherManager.currentUser.steamUser.m_SteamID] = false;
            }

            activeVotes[voteTheme] = session;
            Debug.Log("[VoteManager] Started vote for: " + voteTheme);

            if (broadcast)
            {
                MessageDispatcher.Send(new VoteStartMessage { Theme = voteTheme });
            }

            OnVoteStarted?.Invoke(session);
            OnVoteUpdated?.Invoke(session);
            return session;
        }

        public void Vote(VoteTheme voteTheme, bool cancel = false)
        {
            if (!cancel && FinalBossEntrance.IsEntrance(voteTheme) && FinalBossEntrance.Find(voteTheme) == null) return;
            if (!cancel && TravelPaused(voteTheme)) return;
            if (voteTheme == VoteTheme.TurnEnd && cancel && SharedBattleEnding.SittingOut) return;
            if (voteTheme == VoteTheme.TurnEnd && !cancel && (AllyCastSession.Locked || EnemyCombatSession.Current?.EndingTurn == true)) return;
            VoteSession session = GetVote(voteTheme);
            if (session == null)
            {
                Debug.LogWarning("[VoteManager] No active vote session for: " + voteTheme);
                return;
            }

            if (TogetherManager.currentUser == null)
            {
                Debug.LogWarning("[VoteManager] Cannot vote before current user is initialized.");
                return;
            }

            ulong playerId = TogetherManager.currentUser.steamUser.m_SteamID;
            if (voteTheme == VoteTheme.TurnEnd && BattleSystem.instance?.ActWindow != null)
            {
                if (!cancel) BattleSystem.instance.TargetSelectCancel();
                if (!cancel) BattleSystem.instance.ActWindow.On = false;
                votedHand = cancel ? null : BattleSystem.instance.ActWindow;
            }
            ApplyVote(session, playerId, cancel);
            if (cancel && voteTheme == VoteTheme.TurnEnd && BattleSystem.instance?.ActWindow != null)
                BattleSystem.instance.ActWindow.On = true;
            MessageDispatcher.Send(new VoteMessage { Theme = voteTheme, PlayerId = playerId, Cancel = cancel });
        }

        public void VoteFromNetwork(VoteTheme voteTheme, ulong playerId, bool cancel)
        {
            if (!Enum.IsDefined(typeof(VoteTheme), voteTheme)) return;
            VoteSession session = GetVote(voteTheme);
            if (session == null)
            {
                session = StartVoteInternal(voteTheme, GetCallbackForTheme(voteTheme), false);
            }

            if (session != null) ApplyVote(session, playerId, cancel);
        }

        private void ApplyVote(VoteSession session, ulong playerId, bool cancel)
        {
            session.playerVotes[playerId] = !cancel;
            Debug.Log("[VoteManager] Vote " + session.voteTheme + " player " + playerId + ": " + (cancel ? "No" : "Yes"));

            OnVoteUpdated?.Invoke(session);
            CheckVoteCompletion(session.voteTheme);
        }

        private void CheckVoteCompletion(VoteTheme voteTheme)
        {
            VoteSession session = GetVote(voteTheme);
            if (session == null)
            {
                return;
            }

            if (session.IsCompleted)
            {
                if (TravelPaused(voteTheme)) { deferredTravel = true; return; }
                CompleteVote(voteTheme);
            }
        }

        internal void ResumeTravel()
        {
            if (!deferredTravel || FieldBattleLaunch.BlocksTravel) return;
            deferredTravel = false;
            foreach (var session in GetActiveVotes())
                if (session.voteTheme != VoteTheme.TurnEnd) CheckVoteCompletion(session.voteTheme);
        }

        private void CompleteVote(VoteTheme voteTheme)
        {
            VoteSession session = GetVote(voteTheme);
            if (session == null)
            {
                return;
            }

            session.isActive = false;
            activeVotes.Remove(voteTheme);
            Debug.Log("[VoteManager] Vote completed. Type: " + voteTheme);
            if (voteTheme == VoteTheme.TurnEnd) votedHand = null;

            session.onVoteComplete?.Invoke();
            OnVoteEnded?.Invoke(session);
        }

        public void AbortVote(VoteTheme voteTheme)
        {
            VoteSession session = GetVote(voteTheme);
            if (session == null)
            {
                return;
            }

            session.isActive = false;
            activeVotes.Remove(voteTheme);
            OnVoteEnded?.Invoke(session);
        }

        public void AbortAllVotes()
        {
            deferredTravel = false;
            List<VoteSession> sessions = GetActiveVotes().ToList();
            activeVotes.Clear();
            if (votedHand != null && votedHand == BattleSystem.instance?.ActWindow) votedHand.On = true;
            votedHand = null;
            foreach (VoteSession session in sessions)
            {
                session.isActive = false;
                OnVoteEnded?.Invoke(session);
            }
        }

        public void SyncPlayersWithLobby()
        {
            foreach (VoteSession session in GetActiveVotes())
            {
                SyncPlayers(session);
                OnVoteUpdated?.Invoke(session);
                CheckVoteCompletion(session.voteTheme);
            }
        }

        private void SyncPlayers(VoteSession session)
        {
            HashSet<ulong> activePlayers = new HashSet<ulong>();
            foreach (RemotePlayer player in TogetherManager.players)
            {
                activePlayers.Add(player.steamUser.m_SteamID);
                if (!session.playerVotes.ContainsKey(player.steamUser.m_SteamID))
                {
                    session.playerVotes[player.steamUser.m_SteamID] = false;
                }
            }

            List<ulong> removedPlayers = session.playerVotes.Keys.Where(id => !activePlayers.Contains(id)).ToList();
            foreach (ulong playerId in removedPlayers)
            {
                session.playerVotes.Remove(playerId);
            }
        }

        public bool HasPlayerVotedYes(RemotePlayer player)
        {
            if (player == null)
            {
                return false;
            }

            return GetActiveVotes().Any(session => HasPlayerVotedYes(player, session.voteTheme));
        }

        public bool HasPlayerVotedYes(RemotePlayer player, VoteTheme voteTheme)
        {
            if (player == null)
            {
                return false;
            }

            VoteSession session = GetVote(voteTheme);
            if (session == null)
            {
                return false;
            }

            bool voted;
            return session.playerVotes.TryGetValue(player.steamUser.m_SteamID, out voted) && voted;
        }

        public bool HasLocalPlayerVotedYes(VoteTheme voteTheme)
        {
            return HasPlayerVotedYes(TogetherManager.GetCurrentUser(), voteTheme);
        }

        internal static bool WildernessVisited => PlayData.TSavedata != null &&
            (PlayData.TSavedata.GoRedWild || PlayData.TSavedata.CrimsonChest_0);

        public bool UnlockYesVoteButton(VoteTheme voteTheme)
        {
            if (TravelPaused(voteTheme) || HasLocalPlayerVotedYes(voteTheme))
            {
                return false;
            }
            if (FinalBossEntrance.IsEntrance(voteTheme)) return FinalBossEntrance.Find(voteTheme) != null;
            if (voteTheme == VoteTheme.EnterCrimson)
            {
                return !WildernessVisited && PlayData.TSavedata?.Crimson_Open == true;
            }
            if (voteTheme == VoteTheme.EnterAzar)
            {
                return PlayData.TSavedata?.UseNecklaceOn == true;
            }
            return true;
        }

        public int GetYesVoteCount(VoteTheme voteTheme)
        {
            VoteSession session = GetVote(voteTheme);
            if (session == null)
            {
                return 0;
            }

            return session.playerVotes.Values.Count(voted => voted);
        }

        private Action GetCallbackForTheme(VoteTheme voteTheme)
        {
            if (FinalBossEntrance.IsEntrance(voteTheme)) return () => FinalBossEntrance.Enter(voteTheme);
            Action callback;
            if (voteCallbacks.TryGetValue(voteTheme, out callback))
            {
                return callback;
            }

            switch (voteTheme)
            {
                case VoteTheme.TurnEnd:
                    return TurnEnd;
                case VoteTheme.NextStage:
                    return ServerGotoNextStage;
                case VoteTheme.EnterCrimson:
                    return GotoCrimsonWilderness;
                case VoteTheme.EnterAzar:
                    return GotoUltimateAzar;
                default:
                    return null;
            }
        }

        [HarmonyLib.HarmonyPatch(typeof(EventBattle_TrialofTime), nameof(EventBattle_TrialofTime.FixedUpdate))]
        private static class TrialTimer
        {
            private static bool Prefix() => !MultiplayerDeck_Plugin.IsMultiplayer || !Instance.HasLocalPlayerVotedYes(VoteTheme.TurnEnd);
        }

        private void TurnEnd()
        {
            if (BattleSystem.instance == null)
            {
                return;
            }


            BattleSystem.instance.TargetSelectCancel();
            BattleSystem.instance.ActWindow.WasteButton.Quit();
            BattleSystem.instance.ActWindow.On = false;
            BattleSystem.instance.ActWindow.TurnEndFlag = true;
            BattleSystem.instance.StartCoroutine(SharedBattleEnding.SittingOut ? EndTurnActions.SpectatorTurn(BattleSystem.instance) : BattleSystem.instance.EnemyTurn(true));
        }


        public static void ServerGotoNextStage()
        {
            if (MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                StageSyncManager.Instance.GotoNextStage();
            }
        }

        public static void GotoCrimsonWilderness()
        {
            StageSyncManager.Instance.GotoNextStage(crimson: true);
        }

        public static void GotoUltimateAzar()
        {
            StageSyncManager.Instance.GotoNextStage(azar: true);
        }
    }

    public class VoteUI
    {
        public GameObject Root { get; set; }
        public UnityEngine.UI.Text TitleText { get; set; }
        public UnityEngine.UI.Text StatusText { get; set; }
        public UnityEngine.UI.Button YesButton { get; set; }
        public UnityEngine.UI.Button NoButton { get; set; }
    }
}
