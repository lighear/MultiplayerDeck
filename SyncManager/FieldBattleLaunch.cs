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
        private static BattleStartMessage lastConfirmedNode;
        private static string PreviousNodeId => lastConfirmedNode != null && OnEncounterMap(lastConfirmedNode) ? lastConfirmedNode.Id : null;
        private static Vector2? stepFrom;
        private static MapTile proposalOrigin;
        private static string nodeNotice;
        private static float noticeUntil;
        private static Rigidbody2D heldBody;
        private static RigidbodyConstraints2D heldAxes;
        private static string acceptedProposal;
        private static RandomEventUI proposedEvent, enteringEvent;
        private static float retryAt;
        private static MapTile sourceNode;
        private static HexMap nodeBattleMap;
        private static bool returningFromNode;
        internal static FieldSystem ReturningField;
        internal static bool BlocksTravel => BattleSystem.instance != null ||
            (FieldSystem.instance != null && (FieldSystem.instance.BattleStartFlag || ReturningField == FieldSystem.instance)) ||
            (lobby != null && lobby == TogetherManager.ActiveLobby && (pending != null || proposal != null || starting != null));

        internal static bool WaitingForChoice => pending != null && ChoiceOpen(enteringEvent);
        internal static bool WaitingAtNode => lobby != null && lobby == TogetherManager.ActiveLobby && !lobby.IsOwner() &&
            (proposal?.NodeX >= 0 || pending?.NodeX >= 0);
        internal static string NodeNotice => lobby == TogetherManager.ActiveLobby && Time.unscaledTime < noticeUntil ? nodeNotice : null;
        internal static bool InNodeBattle => nodeBattleMap != null;
        internal static bool ReservedNode(Vector2 pos) => pending?.NodeX >= 0 && pending.NodeX == pos.x && pending.NodeY == pos.y && OnEncounterMap(pending);

        private static void HoldMovement()
        {
            var body = FieldSystem.instance?.Playercontrol?.rigiedbody;
            if (body == null || heldBody != null) return;
            heldBody = body;
            heldAxes = RigidbodyConstraints2D.FreezePosition & ~body.constraints;
            body.velocity = Vector2.zero;
            body.constraints |= heldAxes;
        }

        internal static void ReleaseMovementIfFinished()
        {
            if (heldBody == null || WaitingAtNode) return;
            heldBody.constraints &= ~heldAxes;
            heldBody = null;
        }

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

        internal static string LocationReason()
        {
            var field = FieldSystem.instance;
            if (field == null) return "Loading";
            string WindowReason(UI ui)
            {
                if (ui == null || ui.Destoryed || !ui.gameObject.activeInHierarchy) return null;
                if (ui is RewardInven) return "Reward";
                if (ui is SelectItemUI) return "Items";
                if (ui is StoreUIMain || ui is BuyWindow) return "Shop";
                if (ui is CharStatV4 || ui is ArkUpgrade || ui is SelectSkillList) return "Upgrade";
                return null;
            }
            // A reward inventory can remain open above the event after NowActiveUI is cleared.
            string reason = WindowReason(UIManager.NowActiveUI) ?? UIManager.AllUI.Select(WindowReason).LastOrDefault(r => r != null);
            if (reason != null) return reason;
            if (UIManager.NowActiveUI is RandomEventUI || NetworkEventPanel.Visible ||
                (UIManager.inst?.TextDialogue != null && UIManager.GetIsdialogue) ||
                field.RandomEventUITrans?.GetComponentInChildren<RandomEventUI>() != null) return "Event";
            if (ChoiceOpen(enteringEvent)) return "Choice";
            return field.BattleStartFlag || pending != null || starting != null ? "Loading" : "Map";
        }

        private static readonly List<EventObject> encounterGuards = new List<EventObject>();
        internal static void RememberGuard(EventObject site)
        {
            if (site == null || !site.Monster) return;
            encounterGuards.Add(site);
            if (site.MainChain != null)
                encounterGuards.AddRange(site.MainChain.MainObjectEvent.Where(e => e != null && e.Monster));
        }

        internal static void SaveFieldCheckpoint()
        {
            if (PlayData.TSavedata?.GameStarted != true || PlayData.TSavedata.IsLoaded ||
                FieldSystem.instance == null || StageSystem.instance?.Map?.MapObject == null || BattleSystem.instance != null) return;
            var cleared = encounterGuards.Where(e => e != null && !e.Monster && e.Tile?.MyMap == StageSystem.instance.Map).Distinct().ToList();
            try
            {
                foreach (var site in cleared) site.Monster = true;
                SaveManager.savemanager.ProgressOneSave();
            }
            finally { foreach (var site in cleared) site.Monster = false; }
        }

        internal static void ForgetGuards() => encounterGuards.Clear();

        private static void CheckLobby()
        {
            if (lobby == TogetherManager.ActiveLobby) return;
            lobby = TogetherManager.ActiveLobby;
            ForgetGuards();
            outgoing = pending = proposal = lastConfirmedNode = null;
            proposedEvent = enteringEvent = null;
            acceptedProposal = null;
            proposalOrigin = null;
            nodeNotice = null;
            starting = null;
            queued = false;
            seen.Clear();
        }

        // PlayerCollider assigns the new hex before it calls UpdateMove.
        [HarmonyPatch(typeof(StageSystem), nameof(StageSystem.PlayerCollider))]
        private static class TrackStep
        {
            private static void Prefix(StageSystem __instance)
            {
                if (TogetherManager.ActiveLobby == null || MultiplayerDeck_Plugin.IsLobbyOwner) return;
                stepFrom = __instance.PlayerPos;
            }
            private static void Postfix() => stepFrom = null;
        }

        // Vanilla turns the touched tile into a road as soon as BattleStart returns,
        // even if the peer only proposed the encounter. Consume it on acceptance instead.
        [HarmonyPatch(typeof(StageSystem), nameof(StageSystem.UpdateMove))]
        private static class TouchNode
        {
            private static bool Prefix(StageSystem __instance, bool ___peacemode)
            {
                if (TogetherManager.ActiveLobby == null || ___peacemode) return true;
                var pos = __instance.PlayerPos;
                var tile = __instance.Map.MapObject[(int)pos.x, (int)pos.y];
                if (!(tile.Info.Type is TileTypes.Monster)) return true;
                __instance.SightView(pos);
                tile.Info.Open = true;
                if (!returningFromNode && BattleSystem.instance == null) StartNode(tile);
                return false;
            }
        }

        private static void StartNode(MapTile tile)
        {
            var monster = (TileTypes.Monster)tile.Info.Type;
            var map = tile.MyMap.StageData.BattleMap.Key;
            var previous = sourceNode;
            sourceNode = tile;
            try
            {
                if (monster.Queue == null) FieldSystem.instance.BattleStart_MapEnemy(map, tile.Info.Cursed);
                else FieldSystem.instance.BattleStart(monster.Queue, map, tile.Info.Cursed);
            }
            finally { sourceNode = previous; }
        }

        private static void SetNode(BattleStartMessage message)
        {
            if (sourceNode == null) return;
            message.NodeX = (int)sourceNode.Pos.x;
            message.NodeY = (int)sourceNode.Pos.y;
        }

        private static MapTile FindNode(BattleStartMessage message)
        {
            var tiles = StageSystem.instance?.Map?.MapObject;
            return tiles != null && message.NodeX >= 0 && message.NodeX < tiles.GetLength(0) &&
                message.NodeY >= 0 && message.NodeY < tiles.GetLength(1) ? tiles[message.NodeX, message.NodeY] : null;
        }

        internal static void ConsumeNode(MapTile tile)
        {
            if (!(tile.Info.Type is TileTypes.Monster) && !(tile.Info.Type is TileTypes.Road)) return;
            tile.Info.Type = new TileTypes.Road();
            tile.Info.Cursed = false;
            tile.MyMap.EventTileList.Remove(tile);
            if (tile.MonsterEffect != null) UnityEngine.Object.Destroy(tile.MonsterEffect);
            tile.MonsterEffect = null;
        }

        [HarmonyPatch]
        private static class ReturnToField
        {
            // Vanilla deletes the monster at each player's feet and checks that tile
            // for a new encounter. Only movement after returning should trigger another node.
            private static System.Reflection.MethodBase TargetMethod() =>
                AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(FieldSystem), nameof(FieldSystem.BattleEnd)));

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var delete = AccessTools.Method(typeof(StageSystem), nameof(StageSystem.MonsterTileDelete));
                var update = AccessTools.Method(typeof(StageSystem), nameof(StageSystem.UpdateMove));
                foreach (var op in instructions)
                {
                    if (op.Calls(delete) || op.Calls(update))
                    {
                        op.operand = AccessTools.Method(typeof(ReturnToField), op.Calls(delete) ? nameof(Delete) : nameof(Refresh));
                        op.opcode = System.Reflection.Emit.OpCodes.Call;
                    }
                    yield return op;
                }
            }

            private static void Delete(StageSystem stage, Vector2 pos)
            {
                if (nodeBattleMap == null || nodeBattleMap != stage.Map) stage.MonsterTileDelete(pos);
            }

            private static void Refresh(StageSystem stage)
            {
                returningFromNode = nodeBattleMap != null && nodeBattleMap == stage.Map;
                nodeBattleMap = null;
                try { stage.UpdateMove(); }
                finally { returningFromNode = false; }
            }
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
            if (lobby == null || receiving) return true;
            if (FinalBossEntrance.StartingLocally(request.QueueData) || lobby.IsOwner())
            {
                if (pending?.NodeX >= 0) return false;
                if (!FieldSystem.instance.BattleStartFlag) SaveFieldCheckpoint();
                return true;
            }
            if (proposal == null && pending == null && starting == null && !FieldSystem.instance.BattleStartFlag)
            {
                request.Id = Guid.NewGuid().ToString("N");
                request.Stage = PlayData.TSavedata.StageNum;
                request.StageKey = StageSystem.instance?.Map?.StageData?.Key;
                request.MapGeneration = StageMapTransfer.CurrentGeneration;
                SetNode(request);
                proposal = request;
                if (request.NodeX >= 0)
                {
                    request.PreviousNodeId = PreviousNodeId;
                    proposalOrigin = stepFrom.HasValue && stepFrom.Value != sourceNode.Pos
                        ? sourceNode.MyMap.MapObject[(int)stepFrom.Value.x, (int)stepFrom.Value.y] : null;
                    HoldMovement();
                }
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

        // BattleStart_MapEnemy rolls the queue and starts loading the scene in one call.
        // Use its enemy pools, RNG stream and bounded rerolls before anyone loads.
        private static BattleStartMessage ReserveNode(MapTile tile, BattleStartMessage request)
        {
            var monster = (TileTypes.Monster)tile.Info.Type;
            var stage = tile.MyMap.StageData;
            var save = PlayData.TSavedata;
            var history = save.EnemyQueueList.ToList();
            int count = save.StageBattleNum;
            var queue = monster.Queue;
            bool random = queue == null;
            if (random)
            {
                var pool = save.StageBattleNum >= stage.StrongEnemyNum && stage.EventEnemy.Count > 0
                    ? stage.EventEnemy : stage.FieldEnemy;
                queue = pool.Random(RandomClassKey.Enemy);
                for (int i = 0; i < 10; i++)
                {
                    queue = pool.Random(RandomClassKey.Enemy);
                    if (history.Contains(queue.Key)) continue;
                    history.Add(queue.Key);
                    break;
                }
                count++;
            }
            var encounter = new BattleStartMessage {
                Id = request.Id, Stage = request.Stage, StageKey = request.StageKey, MapGeneration = request.MapGeneration,
                NodeX = request.NodeX, NodeY = request.NodeY, QueueData = queue.Key, Map = stage.BattleMap.Key,
                // StageSystem passes the tile flag as BattleStart's third argument for fixed queues.
                NormalBattle = random || tile.Info.Cursed, Cursed = random && tile.Info.Cursed, RewardKey = "", Preset = "",
                Mist = BloodMistMessage.Capture(), EncounterCount = count, EncounterHistory = history.ToArray()
            };
            Debug.Log($"[FieldBattle] Reserved id={encounter.Id} node={tile.Pos} queue={queue.Key} count={count}");
            return encounter;
        }

        private static void AcceptNode(BattleStartMessage message)
        {
            bool conflict = proposal?.NodeX >= 0 && (proposal.NodeX != message.NodeX || proposal.NodeY != message.NodeY);
            if (conflict && proposalOrigin != null && proposalOrigin.MyMap == StageSystem.instance.Map)
            {
                var stage = StageSystem.instance;
                var center = proposalOrigin.HexTileComponent.PosEnter.bounds.center;
                var body = FieldSystem.instance.Playercontrol.rigiedbody;
                body.velocity = Vector2.zero;
                stage.Player.transform.position = new Vector3(center.x, center.y, stage.Player.transform.position.z);
                body.position = center;
                stage.PlayerPos = proposalOrigin.Pos;
                Debug.Log($"[FieldBattle] Retained node=({proposal.NodeX},{proposal.NodeY}) returned={stage.PlayerPos} accepted={message.Id}");
            }
            nodeNotice = conflict ? "MD_RoomStyles_NodeRetained" : proposal?.Id == message.Id ? null : "MD_RoomStyles_BattleInvite";
            noticeUntil = Time.unscaledTime + 5f;
            HoldMovement();
        }

        internal static void Announce(BattleStartMessage message)
        {
            CheckLobby();
            SharedBossEvents.EncounterStarted(message.QueueData);
            starting = message.QueueData;
            nodeBattleMap = sourceNode?.MyMap;
            if (FinalBossEntrance.StartingLocally(message.QueueData))
            {
                FinalBossEntrance.Started();
                outgoing = null;
                return;
            }
            SetNode(message);
            if (sourceNode != null)
            {
                ConsumeNode(sourceNode);
                Debug.Log("[FieldBattle] Consumed node=" + sourceNode.Pos + " stage=" +
                    sourceNode.MyMap.StageData.Key + " queue=" + message.QueueData);
            }
            if (lobby.IsOwner()) pending = null;
            if (receiving && !lobby.IsOwner()) { outgoing = null; return; }
            message.Id = acceptedProposal ?? Guid.NewGuid().ToString("N");
            message.Stage = PlayData.TSavedata.StageNum;
            message.MapGeneration = StageMapTransfer.CurrentGeneration;
            message.StageKey = StageSystem.instance?.Map?.StageData?.Key;
            if (lobby.IsOwner())
            {
                message.EncounterCount = PlayData.TSavedata.StageBattleNum;
                message.EncounterHistory = PlayData.TSavedata.EnemyQueueList.ToArray();
                if (message.NodeX >= 0) lastConfirmedNode = message;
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
                !Guid.TryParseExact(message.Id, "N", out _)) return;
            if (!TogetherManager.players.Any(p => p.IsUser(player.steamUser))) return;
            if (!lobby.IsOwner())
            {
                if (!player.IsUser(lobby.ownerID) || message.RollOnHost) return;
            }
            else if (player.IsUser(lobby.ownerID)) return;
            else if (pending != null || starting != null || BattleSystem.instance != null || FieldSystem.instance?.BattleStartFlag == true) return;
            if (seen.Contains(message.Id)) return;
            // A delayed proposal from before A must not start B after everyone returns.
            if (lobby.IsOwner() && message.NodeX >= 0 &&
                (message.PreviousNodeId != PreviousNodeId || !(FindNode(message)?.Info.Type is TileTypes.Monster)))
            {
                MessageDispatcher.SendTo(new NodeRequestCancelled { Id = message.Id }, player.steamUser.m_SteamID);
                return;
            }
            var battle = BattleSystem.instance;
            if (message.NodeX < 0 && !message.RollOnHost && (starting == message.QueueData || (battle != null && !battle.ClearEnabled &&
                battle.MainQueueData?.Key == message.QueueData)))
            {
                if (!lobby.IsOwner()) message.Mist?.Apply(true);
                return;
            }
            // A peer may still be settling the previous boss when the host rolls the blood mist encounter.
            seen.Add(message.Id);
            if (!lobby.IsOwner())
            {
                if (message.NodeX >= 0) AcceptNode(message);
                enteringEvent = proposal?.Id == message.Id ? proposedEvent : null;
                proposal = null;
                proposalOrigin = null;
            }
            pending = lobby.IsOwner() && message.NodeX >= 0 ? ReserveNode(FindNode(message), message) : message;
            if (pending.NodeX >= 0) lastConfirmedNode = pending;
            if (lobby.IsOwner() && pending.NodeX >= 0)
            {
                MessageDispatcher.Send(pending);
                retryAt = Time.unscaledTime + 1f;
            }
            Tick();
        }

        internal static void CancelNodeRequest(RemotePlayer sender, string id)
        {
            if (WaitingAtNode && sender != null && sender.IsUser(lobby.ownerID) && proposal?.Id == id)
                proposal = null;
        }

        internal static void Tick()
        {
            CheckLobby();
            if (proposal != null && (!OnEncounterMap(proposal) ||
                (proposal.NodeX >= 0 && !(FindNode(proposal)?.Info.Type is TileTypes.Monster)))) proposal = null;
            if (pending != null && !OnEncounterMap(pending)) pending = null;
            if (pending?.NodeX >= 0 && lobby.IsOwner() && Time.unscaledTime >= retryAt)
            {
                retryAt = Time.unscaledTime + 1f;
                MessageDispatcher.Send(pending);
            }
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
                ReleaseMovementIfFinished();
                Debug.Log("[FieldBattle] Entering " + request.QueueData + " on " + request.StageKey);
                if (!room.IsOwner()) request.Mist?.Apply(true);
                receiving = true;
                var previousNode = sourceNode;
                acceptedProposal = room.IsOwner() ? request.Id : null;
                try
                {
                    sourceNode = FindNode(request);
                    SaveFieldCheckpoint();
                    if (room.IsOwner() && request.RollOnHost)
                        FieldSystem.instance.BattleStart_MapEnemy(request.Map, request.Cursed, request.RewardKey, request.Preset);
                    else
                    {
                        if (request.EncounterHistory != null && (!room.IsOwner() || request.NodeX >= 0))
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
                finally { sourceNode = previousNode; receiving = false; acceptedProposal = null; }
            }
        }
    }
}
