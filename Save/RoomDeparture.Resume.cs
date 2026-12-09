using System;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MultiplayerDeck
{
    internal static partial class RoomDeparture
    {
        internal static bool ResumeVoted => local == MemberProgress.ResumeReady;
        internal static bool HasSave => AtTitle && AdventureCheckpoint.TitleSave() != null;
        private static TempSaveData ResumeSource => OnAdventureMap ? PlayData.TSavedata : AtTitle ? AdventureCheckpoint.TitleSave() : null;
        private static bool SameSlot => SaveManager.NowSaveSlot.SaveSlotNum == votedSlot;
        private static bool CanStartVotedSlot => AtTitle ? SameSlot && votedSave == ResumeSource : votedSave == null;
        internal static bool RestartVoteVisible => AtTitle && (HasSave || ResumeVoteVisible) &&
            (phase == DeparturePhase.Room || phase == DeparturePhase.Selecting && local == MemberProgress.Idle);
        // A slot change or withdrawal can cross the host's final vote packet.
        // Let that participant confirm the current slot instead of loading it without consent.
        internal static bool NeedsResumeConfirmation => phase == DeparturePhase.Resuming && !loading && AtTitle &&
            TogetherManager.currentUser != null && members.TryGetValue(TogetherManager.currentUser.steamUser.m_SteamID, out var decision) &&
            decision == MemberProgress.ResumeReady && (!ResumeVoted || !SameSlot || votedSave != ResumeSource);
        internal static bool ResumeVoteVisible => NeedsResumeConfirmation || phase == DeparturePhase.Room &&
            (ResumeSource != null || members.ContainsValue(MemberProgress.ResumeReady));
        internal static bool CanVoteResume => room != null && round != null && (phase == DeparturePhase.Room || NeedsResumeConfirmation) && ResumeSource != null;

        internal static bool NativeLoadStarting()
        {
            var menu = Object.FindObjectOfType<MainSceneScript>();
            return menu != null && (bool)menuStarting.GetValue(menu);
        }

        internal static void ToggleResume()
        {
            if (!CanVoteResume) return;
            votedSlot = SaveManager.NowSaveSlot.SaveSlotNum;
            if (NeedsResumeConfirmation)
            {
                votedSave = ResumeSource;
                local = MemberProgress.ResumeReady;
                return;
            }
            votedSave = ResumeVoted ? null : ResumeSource;
            SetLocal(votedSave == null ? MemberProgress.Idle : MemberProgress.ResumeReady);
        }

        private static bool TickResume(ref bool roomOpen)
        {
            ResumeEncounterMessage.Tick(round);
            if (InRun && !AtTitle)
            {
                visitedStage = true;
                if (!loading && ResumeVoted) { loading = true; roomOpen = false; }
            }
            if (room.IsOwner() && visitedStage && AtTitle) ResetRound(Guid.NewGuid().ToString("N"));
            else
            {
                if (room.IsOwner() && Time.unscaledTime >= syncAt)
                {
                    syncAt = Time.unscaledTime + 1f;
                    MessageDispatcher.Send(new DepartureSnapshot { Round = round, Phase = phase, Members = members });
                }
                if (!loading && ResumeVoted && HasSave && SameSlot && votedSave == ResumeSource)
                {
                    var menu = Object.FindObjectOfType<MainSceneScript>();
                    if (menu != null && menu.Cam != null && !(bool)menuStarting.GetValue(menu))
                    {
                        loading = true;
                        roomOpen = false;
                        SaveManager.savemanager.TempSave = votedSave;
                        menu.StartFunc(); // Same load path as KeepPlayingUI.StartGame.
                    }
                }
                return true;
            }
            return false;
        }
    }
}
