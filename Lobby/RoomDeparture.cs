using System;
using System.Collections.Generic;
using System.Linq;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MultiplayerDeck
{
    internal enum DeparturePhase : byte { Room, Selecting, Launched, Resuming }
    internal enum MemberProgress : byte { Idle, Ready, Selected, ResumeReady }

    internal static class RoomDeparture
    {
        private static ILobby room;
        private static ILobby startedRoom;
        internal static bool Started => startedRoom != null && startedRoom == TogetherManager.ActiveLobby;

        internal static void MemberLeft(ulong id)
        {
            if (phase == DeparturePhase.Room && members.Remove(id)) syncAt = 0;
        }

        private static bool StartRoom()
        {
            if (Started) return true;
            if (room.IsOwner())
            {
                if (room is SteamLobby steam)
                {
                    if (!steam.CloseAdmission()) return false;
                }
                else room.SetJoinable(false);
            }
            startedRoom = room;
            return true;
        }
        private static ulong owner;
        private static string round;
        private static DeparturePhase phase;
        internal static string ResumeRound => phase == DeparturePhase.Resuming ? round : null;
        private static MemberProgress local;
        private static readonly Dictionary<ulong, MemberProgress> members = new Dictionary<ulong, MemberProgress>();
        private static readonly Dictionary<ulong, long> lastIntent = new Dictionary<ulong, long>();
        private static long localRevision;
        private static bool loading, recruitmentStarted, pickerShown, visitedStage;
        private static ArkCode openingArk;
        private static CharSelectMainUIV2 recruitmentWindow;
        private static Character[] partyBeforeSelection;
        private static TempSaveData votedSave;
        private static int votedSlot;
        private static readonly System.Reflection.FieldInfo menuStarting = HarmonyLib.AccessTools.Field(typeof(MainSceneScript), "Startflag");
        private static float syncAt, inspectAt;

        internal static bool AtTitle => SceneManager.GetActiveScene().name == "Main";
        private static bool InRun => FieldSystem.instance != null && PlayData.TSavedata?.GameStarted == true;
        internal static bool OnAdventureMap => !AtTitle && InRun && BattleSystem.instance == null && !FieldSystem.instance.BattleStartFlag;
        internal static bool ShowInRoom => room != null && (NeedsResumeConfirmation ||
            phase == DeparturePhase.Room && (OnAdventureMap || !InRun) || phase == DeparturePhase.Selecting && !InRun);
        internal static bool CanToggle => !InRun && ShowInRoom && round != null && local != MemberProgress.Selected &&
            (phase == DeparturePhase.Room || local == MemberProgress.Idle) && BlockReason == null;
        internal static bool AmReady => local == MemberProgress.Ready || local == MemberProgress.Selected;

        internal static string BlockReason
        {
            get
            {
                if (SaveManager.NowData == null || (!AtTitle && FieldSystem.instance == null)) return Loc.Text("MD_RoomDeparture_WaitForSave");
                var story = SaveManager.NowData.storydata;
                if (story.MainStoryProgress == 8 && !story.IsStory5Init)
                    return Loc.Text("MD_RoomDeparture_FinishStory");
                return null;
            }
        }

        internal static MemberProgress Progress(RemotePlayer player)
        {
            if (TogetherManager.currentUser != null && player.IsUser(TogetherManager.currentUser.steamUser)) return local;
            return members.TryGetValue(player.steamUser.m_SteamID, out var value) ? value : MemberProgress.Idle;
        }

        internal static string MemberLabel(RemotePlayer player)
        {
            var progress = Progress(player);
            if (progress == MemberProgress.ResumeReady) return Loc.Text("MD_RoomDeparture_ResumeReady");
            if (progress == MemberProgress.Selected) return Loc.Text("MD_RoomDeparture_Selected");
            if (progress == MemberProgress.Ready) return phase == DeparturePhase.Room ? Loc.Text("MD_RoomDeparture_Ready") : Loc.Text("MD_RoomDeparture_Selecting");
            return Loc.Text("MD_RoomDeparture_NotReady");
        }

        internal static string Status
        {
            get
            {
                if (phase == DeparturePhase.Launched && !InRun) return Loc.Text("MD_RoomDeparture_EnteringCourtyard");
                if (local == MemberProgress.Selected && !InRun)
                    return Loc.Text("MD_RoomDeparture_AwaitSelection");
                if (phase == DeparturePhase.Selecting && local == MemberProgress.Ready)
                    return Loc.Text("MD_RoomDeparture_ChooseParty");
                return null;
            }
        }

        internal static string StatusDetail => phase == DeparturePhase.Launched ? Loc.Text("MD_RoomDeparture_EveryoneReady") :
            local == MemberProgress.Selected ? Loc.Format("MD_RoomDeparture_Confirmed", TogetherManager.players.Count(p => Progress(p) == MemberProgress.Selected), TogetherManager.players.Count) :
            Loc.Text("MD_RoomDeparture_ChooseStartingSkill");

        private static bool Selecting => phase == DeparturePhase.Selecting && AmReady && room == TogetherManager.ActiveLobby;
        internal static bool Choosing => Selecting && local == MemberProgress.Ready;

        // GoArk starts a delayed coroutine. Both the Ark (including skip-animation mods)
        // and the room can request it before the first picker exists.
        internal static System.Collections.IEnumerator OpenRecruitment(ArkCode ark, System.Collections.IEnumerator native)
        {
            if (Selecting)
            {
                if (local == MemberProgress.Selected || recruitmentStarted || openingArk == ark ||
                    Object.FindObjectOfType<CharSelectMainUIV2>() != null || Object.FindObjectOfType<UI_ModeSelect>() != null) yield break;
                recruitmentStarted = true;
            }
            openingArk = ark;
            try { while (native.MoveNext()) yield return native.Current; }
            finally { if (openingArk == ark) openingArk = null; }
        }

        internal static void PickerOpened(CharSelectMainUIV2 picker)
        {
            if (!Choosing || picker == null || ReferenceEquals(picker, recruitmentWindow)) return;
            recruitmentStarted = pickerShown = true;
            recruitmentWindow = picker;
            partyBeforeSelection = PlayData.TSavedata?.Party?.ToArray() ?? Array.Empty<Character>();
        }

        internal static void ReturnFromPicker()
        {
            if (!Choosing) return;
            recruitmentStarted = pickerShown = false;
            recruitmentWindow = null;
            partyBeforeSelection = null;
        }

        private static void ResetRound(string id)
        {
            ResumeEncounterMessage.Reset();
            round = id;
            members.Clear();
            lastIntent.Clear();
            localRevision = DateTime.UtcNow.Ticks;
            phase = DeparturePhase.Room;
            local = MemberProgress.Idle;
            votedSave = null;
            recruitmentWindow = null;
            partyBeforeSelection = null;
            loading = recruitmentStarted = pickerShown = visitedStage = false;
            syncAt = inspectAt = 0;
        }

        private static void CheckRoom()
        {
            var active = TogetherManager.ActiveLobby;
            ulong currentOwner = active?.ownerID.m_SteamID ?? 0;
            if (room == active && owner == currentOwner) return;
            if (room != active) startedRoom = null;
            room = active;
            owner = currentOwner;
            ResetRound(room?.IsOwner() == true ? Guid.NewGuid().ToString("N") : null);
        }

        internal static void ToggleReady()
        {
            if (!CanToggle) return;
            votedSave = !AmReady && HasSave ? ResumeSource : null;
            votedSlot = SaveManager.NowSaveSlot.SaveSlotNum;
            SetLocal(AmReady ? MemberProgress.Idle : MemberProgress.Ready);
        }

        internal static bool ResumeVoted => local == MemberProgress.ResumeReady;
        internal static bool HasSave => AtTitle && TitleSave() != null;
        private static TempSaveData checkedPlaceholder, courtyardSave;
        private static string checkedPath;
        private static TempSaveData TitleSave()
        {
            var manager = SaveManager.savemanager;
            if (SaveManager.NowData == null || manager == null) return null;
            var save = manager.TempSave;
            if (save == null || save.DeletedFile || save.QuickRestart) return null;
            if (save.Party?.Count > 0) return save;
            if (TogetherManager.ActiveLobby == null) return null;
            // TempSaveLoad replaces stage zero with an empty object on startup.
            if (checkedPlaceholder != save || checkedPath != manager.DataPath2_Steam)
            {
                checkedPlaceholder = save;
                checkedPath = manager.DataPath2_Steam;
                var file = System.IO.File.Exists(checkedPath) ? manager.TempSaveCheck() : null;
                courtyardSave = file?.Party?.Count > 0 && file.GameStarted && !file.DeletedFile && !file.QuickRestart &&
                    file.StageNum == 0 && file.NowStageMapKey == GameDataEditor.GDEItemKeys.Stage_Stage1_1 &&
                    file.Data_StageMapData?.StageDataKey == file.NowStageMapKey ? file : null;
            }
            return courtyardSave;
        }

        private static TempSaveData ResumeSource => OnAdventureMap ? PlayData.TSavedata : AtTitle ? TitleSave() : null;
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

        private static void SetLocal(MemberProgress value)
        {
            local = value;
            localRevision++;
            if (room.IsOwner()) members[owner] = value;
            else SendIntent();
            syncAt = 0;
        }

        private static void SendIntent() => MessageDispatcher.Send(new DepartureIntent {
            Round = round, Revision = localRevision, Progress = local
        });

        internal static void SelectionFinished()
        {
            CheckRoom();
            if (phase == DeparturePhase.Selecting && local == MemberProgress.Ready)
            {
                SetLocal(MemberProgress.Selected);
                Debug.Log("[RoomDeparture] Confirmed party: " + string.Join(", ", PlayData.TSavedata.Party.Select(c => c.KeyData)));
            }
        }

        internal static void Receive(RemotePlayer sender, DepartureIntent intent)
        {
            CheckRoom();
            if (room == null || !room.IsOwner() || sender == null || intent.Round != round ||
                !TogetherManager.players.Any(p => p.IsUser(sender.steamUser))) return;
            ulong id = sender.steamUser.m_SteamID;
            if (lastIntent.TryGetValue(id, out long revision) && intent.Revision <= revision) return;
            lastIntent[id] = intent.Revision;
            members.TryGetValue(id, out var old);
            if (intent.Progress == old || (phase == DeparturePhase.Room && intent.Progress == MemberProgress.Selected) ||
                (phase == DeparturePhase.Selecting && (intent.Progress == MemberProgress.ResumeReady || intent.Progress < old)) ||
                phase == DeparturePhase.Launched || phase == DeparturePhase.Resuming) return;
            members[id] = intent.Progress;
            syncAt = 0;
        }

        internal static void Receive(RemotePlayer sender, DepartureSnapshot state)
        {
            CheckRoom();
            if (room == null || room.IsOwner() || sender == null || !sender.IsUser(room.ownerID)) return;
            if (round != state.Round) ResetRound(state.Round);
            if (state.Phase < phase) return;
            phase = state.Phase;
            if (phase != DeparturePhase.Room) StartRoom();
            members.Clear();
            foreach (var member in state.Members) members[member.Key] = member.Value;
            // The host may have committed the earlier vote while the local player switched to Continue.
            if (phase == DeparturePhase.Selecting && ResumeVoted) { votedSave = null; SetLocal(MemberProgress.Idle); }
        }

        internal static void Tick(ref bool roomOpen)
        {
            CheckRoom();
            if (room == null || TogetherManager.currentUser == null) return;
            if (BattleSystem.instance != null) StartRoom();
            if ((phase == DeparturePhase.Room && ResumeVoted && (RoomPresence.Visible || !SameSlot || votedSave != ResumeSource)) ||
                (!loading && local == MemberProgress.Ready && (phase == DeparturePhase.Room || phase == DeparturePhase.Selecting) &&
                (!CanStartVotedSlot || (phase == DeparturePhase.Room && RoomPresence.Visible))))
            {
                votedSave = null;
                SetLocal(MemberProgress.Idle);
            }
            if (RoomPresence.Visible) return;
            if (phase == DeparturePhase.Resuming)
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
                    return;
                }
            }
            if (phase == DeparturePhase.Launched)
            {
                if (InRun) visitedStage = true;
                if (room.IsOwner() && visitedStage && !InRun && (AtTitle || Object.FindObjectOfType<ArkCode>() != null))
                    ResetRound(Guid.NewGuid().ToString("N"));
                else return;
            }
            if (room.IsOwner() && Time.unscaledTime >= syncAt)
            {
                syncAt = Time.unscaledTime + 1f;
                var players = TogetherManager.players;
                foreach (var id in members.Keys.Where(id => !players.Any(p => p.steamUser.m_SteamID == id)).ToArray())
                    members.Remove(id);
                if (phase == DeparturePhase.Room && players.Count >= 2 && room.GetMemberCount() == players.Count)
                {
                    if (players.All(p => Progress(p) == MemberProgress.Ready) && StartRoom())
                        phase = DeparturePhase.Selecting;
                    else if (players.All(p => Progress(p) == MemberProgress.ResumeReady) && StartRoom())
                        phase = DeparturePhase.Resuming;
                }
                if (phase == DeparturePhase.Selecting && players.Count > 0 && players.All(p => Progress(p) == MemberProgress.Selected) &&
                    StageSyncManager.Instance.EnterCourtyard()) phase = DeparturePhase.Launched;
                MessageDispatcher.Send(new DepartureSnapshot { Round = round, Phase = phase, Members = members });
            }
            else if (!room.IsOwner() && round != null && Time.unscaledTime >= syncAt)
            {
                syncAt = Time.unscaledTime + 1f;
                members.TryGetValue(TogetherManager.currentUser.steamUser.m_SteamID, out var acknowledged);
                if (acknowledged != local) SendIntent();
            }
            if (phase != DeparturePhase.Selecting || local != MemberProgress.Ready || Time.unscaledTime < inspectAt) return;
            inspectAt = Time.unscaledTime + .25f;
            if (!loading)
            {
                var menu = Object.FindObjectOfType<MainSceneScript>();
                if ((menu == null || menu.Cam == null) && FieldSystem.instance == null) return;
                if (AtTitle && (menu == null || menu.Cam == null || (bool)menuStarting.GetValue(menu) || !CanStartVotedSlot)) return;
                loading = true;
                roomOpen = false;
                Debug.Log("[RoomDeparture] Opening recruitment from " + SceneManager.GetActiveScene().name);
                if (menu != null)
                {
                    if (votedSave != null)
                    {
                        // Same current-adventure reset as KeepPlaying_DeleteData.Apply.
                        menu.IsKeepPlaying = false;
                        SaveManager.savemanager.TempSave = new TempSaveData();
                        SaveManager.DeleteOneSave();
                        votedSave = null;
                    }
                    menu.StartFunc();
                }
                return;
            }
            if (FieldSystem.instance == null || UIManager.inst == null || InRun) return;
            if (recruitmentWindow != null && recruitmentWindow.gameObject.activeInHierarchy) return;
            var picker = Object.FindObjectOfType<CharSelectMainUIV2>();
            if (picker != null) { PickerOpened(picker); return; }
            if (pickerShown)
            {
                // A replacement picker can commit the native roster and close without
                // finishing Co_Apply. Skin selection and cancel also close the picker,
                // so closing alone is insufficient evidence of a committed party.
                var party = PlayData.TSavedata?.Party;
                if (party?.Count > 0 && party.All(c => c != null) && !party.SequenceEqual(partyBeforeSelection) &&
                    Object.FindObjectOfType<SkinSkillSelectWindow>() == null)
                    SelectionFinished();
                return;
            }
            var mode = Object.FindObjectOfType<UI_ModeSelect>();
            if (mode != null) { mode.PartySelect(); return; }
            var ark = Object.FindObjectOfType<ArkCode>();
            if (ark != null && openingArk == null && !recruitmentStarted) ark.GoArk();
        }
    }
}
