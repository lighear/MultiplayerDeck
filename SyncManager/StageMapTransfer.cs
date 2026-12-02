using System.Collections.Generic;
using System.Linq;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    internal static class StageMapTransfer
    {
        private static ILobby room;
        private static int generation, applied;
        private static StageMapMessage outbound;
        private static StageMapSerializer.NetStageMapPacket incoming;
        private static HexMap loadedMap;
        private static readonly HashSet<ulong> ready = new HashSet<ulong>();
        private static float retryAt;
        private static bool entering, consumed, complete;

        private static void CheckRoom()
        {
            if (room == TogetherManager.ActiveLobby) return;
            room = TogetherManager.ActiveLobby;
            generation = applied = 0;
            outbound = null;
            incoming = null;
            loadedMap = null;
            ready.Clear();
            entering = consumed = complete = false;
        }

        internal static int CurrentGeneration
        {
            get { CheckRoom(); return applied; }
        }

        internal static void Publish()
        {
            CheckRoom();
            var map = StageMapSerializer.CreateMapPacket();
            outbound = new StageMapMessage { Generation = ++generation, Payload = StageMapSerializer.SerializeMapPayload(map) };
            applied = generation;
            ready.Clear();
            complete = false;
            retryAt = 0;
            Debug.Log("[StageSync] Host map " + generation + " " + map.StageKey + ", compressed bytes " + outbound.Payload.Length);
            Tick();
        }

        internal static void Receive(RemotePlayer sender, StageMapMessage message)
        {
            CheckRoom();
            if (room == null || room.IsOwner() || sender == null || !sender.IsUser(room.ownerID) ||
                message.Generation <= 0 || message.Generation < generation) return;
            if (message.Generation == generation)
            {
                if (applied == generation) SendReady();
                return;
            }
            var map = StageMapSerializer.DeserializeMapPacketFromPayload(message.Payload);
            if (map?.MapData == null || string.IsNullOrEmpty(map.StageKey)) return;
            incoming = map;
            loadedMap = null;
            generation = message.Generation;
            entering = consumed = complete = false;
            retryAt = 0;
            Debug.Log("[StageSync] Received map " + generation + " " + map.StageKey);
        }

        internal static StageMapSerializer.NetStageMapPacket Incoming
        {
            get { CheckRoom(); return incoming; }
        }

        internal static bool TryLoad(ref HexMap map)
        {
            if (Incoming == null || consumed) return false;
            map = loadedMap = StageMapSerializer.LoadRemoteMap(incoming);
            consumed = true;
            return true;
        }

        internal static StageMapSerializer.EventGuard GuardAt(HexMap map, MapTile tile)
        {
            if (Incoming == null || map != loadedMap) return null;
            return incoming.Guards?.FirstOrDefault(g => g.X == (int)tile.Pos.x && g.Y == (int)tile.Pos.y);
        }

        internal static string SiteKey(HexMap map, MapTile tile)
        {
            if (Incoming == null || map != loadedMap) return null;
            return GuardAt(map, tile)?.ObjectKey ?? incoming.Shops?.FirstOrDefault(
                s => s.X == (int)tile.Pos.x && s.Y == (int)tile.Pos.y)?.ObjectKey;
        }

        internal static bool RestoreEncounters(HexMap map)
        {
            if (Incoming == null || loadedMap != map) return false;
            // GeneratorMap_Load already restored TileInfo.Cursed by coordinate. Event guards
            // need their scene objects as well, including guards without a vanilla BaseEvent save.
            var guards = incoming.Guards;
            foreach (var tile in map.EventTileList)
            {
                var site = tile.TileEventObject;
                if (site == null) continue;
                var guard = GuardAt(map, tile);
                if (guards == null ? tile.SaveMapTileData?.BaseEvent?.EventMonster != true : guard == null) continue;
                if (site.MonsterEvent == null) site.MonsterInit();
                if (!string.IsNullOrEmpty(guard?.Queue)) site.MonsterEvent.Queue = new GameDataEditor.GDEEnemyQueueData(guard.Queue);
                if (tile.MonsterEffect == null) StageSystem.instance.MonsterTileEffect(tile);
            }
            return true;
        }

        internal static void ClientStageStarted()
        {
            if (!consumed || incoming == null || StageSystem.instance?.Map?.StageData?.Key != incoming.StageKey) return;
            applied = generation;
            incoming = null;
            loadedMap = null;
            Debug.Log("[StageSync] Applied map " + applied + " " + StageSystem.instance.Map.StageData.Key);
            SendReady();
        }

        private static void SendReady() => MessageDispatcher.Send(new NextStageCompleteMessage { Generation = applied });

        internal static void ReceiveReady(RemotePlayer sender, int number, bool final)
        {
            CheckRoom();
            if (room == null || number != applied || number <= 0 || sender == null) return;
            if (room.IsOwner() && !final && TogetherManager.players.Any(p => p.IsUser(sender.steamUser)))
            {
                bool first = ready.Add(sender.steamUser.m_SteamID);
                if (complete) MessageDispatcher.Send(new NextStageCompleteMessage { Generation = applied, Final = true });
                else if (first) retryAt = 0;
            }
            else if (!room.IsOwner() && final && sender.IsUser(room.ownerID))
            {
                complete = true;
                VoteManager.Instance.syncing = false;
            }
        }

        internal static void Tick()
        {
            CheckRoom();
            if (room == null || complete || Time.unscaledTime < retryAt) return;
            retryAt = Time.unscaledTime + 1f;
            if (room.IsOwner())
            {
                if (outbound == null) return;
                if (TogetherManager.players.Any(p => !p.IsUser(room.ownerID) && !ready.Contains(p.steamUser.m_SteamID)))
                {
                    MessageDispatcher.Send(outbound);
                    return;
                }
                complete = true;
                VoteManager.Instance.syncing = false;
                MessageDispatcher.Send(new NextStageCompleteMessage { Generation = applied, Final = true });
            }
            else if (incoming != null && !entering && BattleSystem.instance == null && FieldSystem.instance != null &&
                PlayData.TSavedata?.Party?.Count > 0)
            {
                entering = incoming.StageNum == 0 && incoming.StageKey == GameDataEditor.GDEItemKeys.Stage_Stage1_1 && !PlayData.TSavedata.GameStarted
                    ? StageSyncManager.Instance.EnterCourtyard() : StageSyncManager.Instance.GotoNextStage();
            }
            else if (applied == generation && applied > 0) SendReady();
        }
    }
}
