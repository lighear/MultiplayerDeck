using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MultiplayerDeck.Network.Messages
{
    // Reconcile the loaded checkpoints once. A normal battle consumes its tile before
    // victory, so a fresh snapshot taken during a later encounter would be ambiguous.
    public sealed class ResumeEncounterMessage : NetworkMessage
    {
        private string round, layout;
        private byte[] roads;
        private bool reply;
        private static ResumeEncounterMessage local;
        private static HexMap loaded;
        private static readonly HashSet<ulong> received = new HashSet<ulong>();
        private static float retry;

        internal static void Reset()
        {
            local = null;
            loaded = null;
            received.Clear();
        }

        internal static void Tick(string currentRound)
        {
            if (string.IsNullOrEmpty(currentRound) || !RoomDeparture.OnAdventureMap || FieldBattleLaunch.BlocksTravel) return;
            var stage = StageSystem.instance;
            if (stage == null || !stage.enabled || stage.Map?.MapObject == null || PlayData.TSavedata.IsLoaded) return;
            if (local?.round != currentRound)
            {
                loaded = stage.Map;
                var tiles = loaded.MapObject;
                var key = new StringBuilder().Append(PlayData.TSavedata.StageNum).Append('|').Append(loaded.StageData.Key)
                    .Append('|').Append(tiles.GetLength(0)).Append('x').Append(tiles.GetLength(1));
                int stride = (tiles.Length + 7) / 8;
                var flags = new byte[stride * 2];
                int index = 0;
                foreach (var tile in tiles)
                {
                    var type = tile.Info.Type;
                    bool road = type is TileTypes.Road;
                    key.Append('|').Append(road || type is TileTypes.Monster ? "path" : type?.GetType().FullName);
                    if (road) flags[index / 8] |= (byte)(1 << (index % 8));
                    var site = tile.TileEventObject;
                    if (site != null && !site.Monster && tile.SaveMapTileData?.BaseEvent != null &&
                        !tile.SaveMapTileData.BaseEvent.EventMonster)
                        flags[stride + index / 8] |= (byte)(1 << (index % 8));
                    index++;
                }
                using (var hash = SHA256.Create())
                    local = new ResumeEncounterMessage { round = currentRound, roads = flags,
                        layout = Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(key.ToString()))) };
                retry = 0;
                received.Clear();
            }
            if (stage.Map != loaded || Time.unscaledTime < retry) return;
            retry = Time.unscaledTime + 1f;
            foreach (var player in TogetherManager.players)
                if (!player.IsUser(TogetherManager.currentUser.steamUser) && !received.Contains(player.steamUser.m_SteamID))
                    MessageDispatcher.SendTo(local, player.steamUser.m_SteamID);
        }

        public override void Handle(RemotePlayer sender)
        {
            if (sender == null || local == null || round != RoomDeparture.ResumeRound || round != local.round ||
                StageSystem.instance?.Map != loaded || !TogetherManager.players.Any(p => p.IsUser(sender.steamUser))) return;
            if (!reply)
                MessageDispatcher.SendTo(new ResumeEncounterMessage { round = round, layout = local.layout, roads = local.roads, reply = true }, sender.steamUser.m_SteamID);
            if (FieldBattleLaunch.BlocksTravel || !RoomDeparture.OnAdventureMap || !received.Add(sender.steamUser.m_SteamID) ||
                layout != local.layout || roads.Length != local.roads.Length) return;
            int index = 0, cleared = 0;
            foreach (var tile in loaded.MapObject)
            {
                if (tile.Info.Type is TileTypes.Monster && (roads[index / 8] & (1 << (index % 8))) != 0)
                {
                    FieldBattleLaunch.ConsumeNode(tile);
                    cleared++;
                }
                else if (tile.TileEventObject?.Monster == true && tile.TileEventObject.MonsterEvent != null &&
                    (roads[roads.Length / 2 + index / 8] & (1 << (index % 8))) != 0)
                {
                    tile.TileEventObject.MonsterEvent.MonsterEnd();
                    cleared++;
                }
                index++;
            }
            if (cleared == 0) return;
            Debug.Log($"[FieldBattle] Restored {cleared} cleared monster nodes on {loaded.StageData.Key}");
            SaveManager.savemanager.ProgressOneSave();
        }

        public override void Serialize(BinaryWriter w)
        {
            w.Write(round); w.Write(layout); w.Write(reply); w.Write(roads.Length); w.Write(roads);
        }

        public override void Deserialize(BinaryReader r)
        {
            round = r.ReadString(); layout = r.ReadString(); reply = r.ReadBoolean();
            int size = r.ReadInt32();
            if (size <= 0 || size != r.BaseStream.Length - r.BaseStream.Position) throw new InvalidDataException("Invalid encounter map size");
            roads = r.ReadBytes(size);
        }
    }
}
