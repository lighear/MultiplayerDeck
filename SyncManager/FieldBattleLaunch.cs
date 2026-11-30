using System;
using System.Collections.Generic;
using GameDataEditor;
using HarmonyLib;
using System.Linq;
using UnityEngine;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;

namespace MultiplayerDeck
{
    internal static class FieldBattleLaunch
    {
        private static ILobby lobby;
        private static BattleStartMessage outgoing, pending;
        private static readonly HashSet<string> seen = new HashSet<string>();
        private static bool queued, receiving;
        private static string starting;
        private static BattleStartMessage proposal;
        private static string acceptedProposal;
        private static RandomEventUI proposedEvent, enteringEvent;
        private static float retryAt;

        internal static bool WaitingForChoice => pending != null && ChoiceOpen(enteringEvent);

        internal static bool ChoiceOpen(RandomEventUI originatingEvent = null)
        {
            if (NetworkEventPanel.Visible) return true;
            bool Open(UI ui) => ui != null && ui != originatingEvent && !ui.Destoryed && ui.gameObject.activeInHierarchy;
            var field = FieldSystem.instance;
            if (field != null && field.RandomEventUITrans != null &&
                field.RandomEventUITrans.GetComponentsInChildren<RandomEventUI>().Any(Open)) return true;
            // Events may stack a chest selection, then a reward inventory, on top of the original window.
            return Open(UIManager.NowActiveUI) || UIManager.WaitUi.Any(ui => ui != null && ui != originatingEvent && !ui.Destoryed) ||
                UIManager.AllUI.Any(ui => Open(ui) && (ui.EventUI || ui is RandomEventUI || ui is SelectItemUI || ui is RewardInven)) ||
                (UIManager.inst?.TextDialogue != null && UIManager.GetIsdialogue);
        }

        private static void CheckLobby()
        {
            if (lobby == TogetherManager.ActiveLobby) return;
            lobby = TogetherManager.ActiveLobby;
            outgoing = pending = proposal = null;
            proposedEvent = enteringEvent = null;
            acceptedProposal = null;
            starting = null;
            queued = false;
            seen.Clear();
        }

        [HarmonyPatch(typeof(FieldSystem), "BattleStart")]
        private static class RequestEncounter
        {
            private static bool Prefix(ref GDEEnemyQueueData QueueData, string MapKey, bool NomalBattle, bool Curse,
                string RewardKey, string Preset, bool NoGameover)
            {
                if (MultiplayerDeck_Plugin.IsLobbyOwner && SharedBossEvents.ChoosingBoss && QueueData != null)
                {
                    string key = SharedBossEvents.ResolveBoss(QueueData.Key);
                    if (key != QueueData.Key) QueueData = new GDEEnemyQueueData(key);
                }
                return Propose(new BattleStartMessage { QueueData = QueueData?.Key, Map = MapKey, NormalBattle = NomalBattle,
                    RegionBoss = SharedBossEvents.ChoosingBoss,
                    Cursed = Curse, RewardKey = RewardKey, Preset = Preset, NoGameover = NoGameover });
            }
        }

        [HarmonyPatch(typeof(FieldSystem), nameof(FieldSystem.BattleStart_MapEnemy))]
        private static class RandomEncounter
        {
            private static bool Prefix(string MapKey, bool Curse, string RewardKey, string Preset) =>
                Propose(new BattleStartMessage { RollOnHost = true, Map = MapKey, NormalBattle = true,
                    Cursed = Curse, RewardKey = RewardKey, Preset = Preset });
        }

        private static bool Propose(BattleStartMessage request)
        {
            CheckLobby();
            if (lobby == null || lobby.IsOwner() || receiving) return true;
            if (proposal == null && pending == null && starting == null && !FieldSystem.instance.BattleStartFlag)
            {
                request.Id = Guid.NewGuid().ToString("N");
                request.Stage = PlayData.TSavedata.StageNum;
                request.StageKey = StageSystem.instance?.Map?.StageData?.Key;
                request.MapGeneration = StageMapTransfer.CurrentGeneration;
                proposal = request;
                var parent = FieldSystem.instance.RandomEventUITrans;
                proposedEvent = UIManager.AllUI.OfType<RandomEventUI>()
                    .Concat(parent == null ? Array.Empty<RandomEventUI>() : parent.GetComponentsInChildren<RandomEventUI>(true))
                    .FirstOrDefault(ui => ui != null && !ui.Destoryed &&
                        ((ui.MainScript is RE_MaidsHouse && request.QueueData == GDEItemKeys.EnemyQueue_S1_MaidHouse) ||
                         (ui.MainScript is RE_ShiranuiEvent && request.QueueData == GDEItemKeys.EnemyQueue_Shiranui_Queue) ||
                         (ui.MainScript is RE_GrandCasino && request.QueueData == GDEItemKeys.EnemyQueue_Casino_Queue)));
            }
            return false;
        }

        internal static void Announce(BattleStartMessage message)
        {
            CheckLobby();
            SharedBossEvents.EncounterStarted(message.QueueData);
            starting = message.QueueData;
            if (receiving && !lobby.IsOwner()) { outgoing = null; return; }
            message.Id = acceptedProposal ?? Guid.NewGuid().ToString("N");
            message.Stage = PlayData.TSavedata.StageNum;
            message.MapGeneration = StageMapTransfer.CurrentGeneration;
            message.StageKey = StageSystem.instance?.Map?.StageData?.Key;
            if (lobby.IsOwner())
            {
                message.EncounterCount = PlayData.TSavedata.StageBattleNum;
                message.EncounterHistory = PlayData.TSavedata.EnemyQueueList.ToArray();
            }
            outgoing = message;
            MessageDispatcher.Send(message);
        }

        internal static void Retry(string queue)
        {
            CheckLobby();
            starting = null;
            if (outgoing?.QueueData == queue) MessageDispatcher.Send(outgoing);
        }

        private static bool OnEncounterMap(BattleStartMessage request)
        {
            if (PlayData.TSavedata?.StageNum != request.Stage || StageMapTransfer.CurrentGeneration != request.MapGeneration) return false;
            string key = StageSystem.instance?.Map?.StageData?.Key;
            if (request.NormalBattle && string.IsNullOrEmpty(key)) return false;
            return (key ?? "") == (request.StageKey ?? "");
        }

        internal static void Receive(RemotePlayer player, BattleStartMessage message)
        {
            CheckLobby();
            if (lobby == null || player == null || !OnEncounterMap(message) ||
                !Guid.TryParseExact(message.Id, "N", out _) || seen.Contains(message.Id)) return;
            if (!TogetherManager.players.Any(p => p.IsUser(player.steamUser))) return;
            if (!lobby.IsOwner())
            {
                if (!player.IsUser(lobby.ownerID) || message.RollOnHost) return;
                enteringEvent = proposal?.Id == message.Id ? proposedEvent : null;
                proposal = null;
            }
            else if (player.IsUser(lobby.ownerID) || pending != null || starting != null || BattleSystem.instance != null) return;
            var battle = BattleSystem.instance;
            if (!message.RollOnHost && (starting == message.QueueData || (battle != null && !battle.ClearEnabled &&
                battle.MainQueueData?.Key == message.QueueData)))
            {
                if (!lobby.IsOwner()) message.Mist?.Apply(true);
                return;
            }
            // A peer may still be settling the previous boss when the host rolls the blood mist encounter.
            seen.Add(message.Id);
            pending = message;
            Tick();
        }

        internal static void Tick()
        {
            CheckLobby();
            if (proposal != null && !OnEncounterMap(proposal)) proposal = null;
            if (pending != null && !OnEncounterMap(pending)) pending = null;
            if (proposal != null && Time.unscaledTime >= retryAt)
            {
                retryAt = Time.unscaledTime + 1f;
                MessageDispatcher.Send(proposal);
            }
            if (pending == null || queued || !OnEncounterMap(pending) || BattleSystem.instance != null ||
                FieldSystem.instance == null || StageSystem.instance == null || ChoiceOpen(enteringEvent)) return;
            var request = pending;
            var room = lobby;
            queued = true;
            FieldSystem.DelayInput(Start());
            System.Collections.IEnumerator Start()
            {
                // Let native close callbacks register any follow-up window first.
                yield return null;
                if (room != TogetherManager.ActiveLobby) yield break;
                queued = false;
                if (request != pending) yield break;
                if (!OnEncounterMap(request) || BattleSystem.instance != null || FieldSystem.instance == null || FieldSystem.instance.BattleStartFlag || ChoiceOpen(enteringEvent)) yield break;
                pending = null;
                enteringEvent = null;
                Debug.Log("[FieldBattle] Entering " + request.QueueData + " on " + request.StageKey);
                if (!room.IsOwner()) request.Mist?.Apply(true);
                receiving = true;
                acceptedProposal = room.IsOwner() ? request.Id : null;
                try
                {
                    if (room.IsOwner() && request.RollOnHost)
                        FieldSystem.instance.BattleStart_MapEnemy(request.Map, request.Cursed, request.RewardKey, request.Preset);
                    else
                    {
                        if (!room.IsOwner() && request.EncounterHistory != null)
                        {
                            PlayData.TSavedata.StageBattleNum = request.EncounterCount;
                            PlayData.TSavedata.EnemyQueueList.Clear();
                            PlayData.TSavedata.EnemyQueueList.AddRange(request.EncounterHistory);
                        }
                        string queue = room.IsOwner() && request.RegionBoss ? SharedBossEvents.ResolveBoss(request.QueueData) : request.QueueData;
                        FieldSystem.instance.BattleStart(new GDEEnemyQueueData(queue),
                            request.Map, request.NormalBattle, request.Cursed, request.RewardKey, request.Preset, request.NoGameover);
                    }
                }
                finally { receiving = false; acceptedProposal = null; }
            }
        }
    }
}
