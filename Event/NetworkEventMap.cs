using System;
using System.Collections.Generic;
using System.Linq;
using ChronoArkMod;
using ChronoArkMod.ModData.Settings;
using GameDataEditor;
using HarmonyLib;
using UnityEngine;

namespace MultiplayerDeck
{
    // Stored in the ordinary tile list, so map transfer and saved games carry the same event.
    public sealed class NetworkEventTile : TileTypes.BlockEvent
    {
        public string EventId;
        public string InstanceId;
        public string SharedState;
        public string LocalState;

        public override void Add(ref HexMap map, Vector2 pos)
        {
            var tile = map.MapObject[(int)pos.x, (int)pos.y];
            tile.Info.Type = this;
            map.EventTileList.Add(tile);
        }
    }

    public static class NetworkEventRegistry
    {
        internal sealed class Entry
        {
            internal string Title, Artwork;
            internal Action<EventObject> Open;
            internal NetworkEventPanel Rules;
            internal Type StateType = typeof(EventState);
        }
        internal static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>();
        private static string pendingArtwork;

        static NetworkEventRegistry()
        {
            Register<AscensionAltar, AltarState>("MultiplayerDeck.Altar", "MD_NetworkEventMap_Altar", GDEItemKeys.RandomEvent_RE_Devilsbeacon);
            Register<SharedVault, VaultState>("MultiplayerDeck.Vault", "MD_NetworkEventMap_Vault", GDEItemKeys.RandomEvent_RE_TimeVault);
            Register<MatterConverter, ConverterState>("MultiplayerDeck.Converter", "MD_NetworkEventMap_Converter", GDEItemKeys.RandomEvent_RE_BloodFestival);
            Register<BountyBoard, BountyBoardState>("MultiplayerDeck.BountyBoard", "MD_NetworkEventMap_Bounty", GDEItemKeys.RandomEvent_RE_PotionCafe);
            Register<SkillFusion, FusionState>("MultiplayerDeck.SkillFusion", "MD_NetworkEventMap_Fusion", GDEItemKeys.RandomEvent_RE_SacrificeSkill);
            Register<RelayRoulette, RelayRouletteState>("MultiplayerDeck.RelayRoulette", "MD_NetworkEventMap_Roulette", GDEItemKeys.RandomEvent_RE_Casinoroulette);
        }

        public static void Register<TPanel, TState>(string id, string title, string vanillaArtwork)
            where TPanel : NetworkEventPanel, new() where TState : EventState, new()
        {
            Register(id, title, vanillaArtwork, obj => NetworkEventPanel.Open(obj, new TPanel()));
            Entries[id].Rules = new TPanel();
            Entries[id].StateType = typeof(TState);
        }

        public static void Register(string id, string title, string vanillaArtwork, Action<EventObject> open)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(title) || string.IsNullOrEmpty(vanillaArtwork) || open == null)
                throw new ArgumentException("An event needs an ID, a title, artwork and an interaction.");
            Entries.Add(id, new Entry { Title = title, Artwork = vanillaArtwork, Open = open });
        }

        internal static string PickEvent(System.Random random)
        {
            var mod = ModManager.getModInfo("MultiplayerDeck");
            var pool = new List<(string Id, int End)>();
            int total = 0;
            foreach (string id in Entries.Keys)
            {
                var slider = mod.GetSetting<SliderSetting>("EventWeight." + id);
                float weight = slider?.Value ?? 1f;
                int units = Mathf.RoundToInt(Mathf.Clamp01(weight) * 10f);
                if (units <= 0) continue;
                total += units;
                pool.Add((id, total));
            }
            if (total == 0) return null;
            int roll = random.Next(total);
            return pool.First(entry => roll < entry.End).Id;
        }

        [HarmonyPatch(typeof(HexGenerator), nameof(HexGenerator.GeneratorMap))]
        private static class PlaceEvent
        {
            private static readonly System.Random random = new System.Random();
            private static void Postfix(HexMap __result)
            {
                if (!MultiplayerDeck_Plugin.IsLobbyOwner || PlayData.TSavedata.IsLoaded || __result == null) return;
                string stage = __result.StageData.Key;
                if (stage != GDEItemKeys.Stage_Stage1_2 && stage != GDEItemKeys.Stage_Stage2_1 &&
                    stage != GDEItemKeys.Stage_Stage2_2 && stage != GDEItemKeys.Stage_Stage3) return;
                if (__result.EventTileList.Any(t => t.Info.Type is NetworkEventTile)) return;
                string id = PickEvent(random);
                if (id == null) return;
                var site = FindSite(__result);
                if (site == null)
                {
                    Debug.LogWarning("[MultiplayerDeck] No accessible event site on " + stage);
                    return;
                }
                var tile = new NetworkEventTile { EventId = id,
                    InstanceId = Guid.NewGuid().ToString("N"), MonsterEvent = false };
                tile.Add(ref __result, site.Pos);
            }

            // Use an unoccupied wall beside an existing route. A road is also usable if removing
            // that single cell leaves the entire original walkable component connected.
            private static MapTile FindSite(HexMap map)
            {
                var occupied = new HashSet<MapTile>(map.EventTileList);
                var reachable = Flood(map, null);
                var options = map.MapObject.Cast<MapTile>().Where(t => !occupied.Contains(t) &&
                    !t.Info.Type.DontDelete && (t.Info.Type.GetType() == typeof(TileTypes.Block) ||
                    t.Info.Type.GetType() == typeof(TileTypes.Road)) &&
                    Neighbors(map, t).Any(reachable.Contains))
                    .OrderByDescending(t => t.Info.Type.Wall)
                    .ThenByDescending(t => reachable.Contains(t.NeighborTile(Direction.South)))
                    .ThenByDescending(t => map.EventTileList.Min(e => MapTile.Distance(e.Pos, t.Pos)))
                    .ThenBy(t => random.Next());
                foreach (var t in options)
                    if (!reachable.Contains(t) || Flood(map, t).Count == reachable.Count - 1) return t;
                return null;
            }

            private static HashSet<MapTile> Flood(HexMap map, MapTile exclude)
            {
                var visited = new HashSet<MapTile> { map.StartTile };
                var queue = new Queue<MapTile>(visited);
                while (queue.Count != 0)
                    foreach (var next in Neighbors(map, queue.Dequeue()))
                        if (next != exclude && !next.Info.Type.Wall && visited.Add(next)) queue.Enqueue(next);
                return visited;
            }

            private static IEnumerable<MapTile> Neighbors(HexMap map, MapTile tile)
            {
                foreach (var pos in MapTile.MapRange(tile.Pos, 1, map.Size))
                    if (pos != tile.Pos) yield return map.MapObject[(int)pos.x, (int)pos.y];
            }
        }

        [HarmonyPatch(typeof(StageSystem), nameof(StageSystem.IsoSetEventObject))]
        private static class ShowOnMap
        {
            private static bool Prefix(ref GDEFieldObjectData TempObject, HexMap hexmap, int i)
            {
                pendingArtwork = null;
                var tile = hexmap.EventTileList[i];
                if (!(tile.Info.Type is NetworkEventTile mark) || !Entries.TryGetValue(mark.EventId, out var entry)) return true;
                pendingArtwork = entry.Artwork;
                // Use the game's already-revealed random-event prefab and skip its two-choice picker.
                tile.HexTileComponent.PosEnter.isTrigger = false;
                TempObject = new GDEFieldObjectData(GDEItemKeys.FieldObject_O_S_F_Jar);
                tile.SaveMapTileData = new Data_MapTileData { IsEventList = true, MainTileInfo = tile.Info,
                    BaseEvent = new RandomEvent_Changed_Save { IsrandomObject = true, EventString = entry.Artwork } };
                return false;
            }
        }

        // Original events may only supply artwork for the stage in which they normally appear.
        [HarmonyPatch(typeof(FieldEventSelectButton), nameof(FieldEventSelectButton.RDEventChange))]
        private static class ArtworkForStage
        {
            private static void Prefix(GDERandomEventData EventData, bool Trigger)
            {
                if (Trigger || EventData.Key != pendingArtwork) return;
                pendingArtwork = null;
                string image = First(EventData.MainImage_Path, EventData.MainImage_2Stage_Path, EventData.MainImage_3Stage_Path);
                string model = First(EventData.EventFieldObject_Path, EventData.EventFieldObject_2Stage_Path, EventData.EventFieldObject_3Stage_Path);
                if (string.IsNullOrEmpty(EventData.MainImage_Path)) EventData.MainImage_Path = image;
                if (string.IsNullOrEmpty(EventData.MainImage_2Stage_Path)) EventData.MainImage_2Stage_Path = image;
                if (string.IsNullOrEmpty(EventData.MainImage_3Stage_Path)) EventData.MainImage_3Stage_Path = image;
                if (string.IsNullOrEmpty(EventData.EventFieldObject_Path)) EventData.EventFieldObject_Path = model;
                if (string.IsNullOrEmpty(EventData.EventFieldObject_2Stage_Path)) EventData.EventFieldObject_2Stage_Path = model;
                if (string.IsNullOrEmpty(EventData.EventFieldObject_3Stage_Path)) EventData.EventFieldObject_3Stage_Path = model;
            }

            private static string First(params string[] paths) => paths.FirstOrDefault(p => !string.IsNullOrEmpty(p));
        }

        [HarmonyPatch(typeof(RandomEvent_Changed), nameof(RandomEvent_Changed.Active))]
        private static class Interact
        {
            private static bool Prefix(RandomEvent_Changed __instance)
            {
                var obj = __instance.MyEventObj;
                if (!(obj?.Tile?.Info.Type is NetworkEventTile tile)) return true;
                if (MultiplayerDeck_Plugin.IsMultiplayer && Entries.TryGetValue(tile.EventId, out var entry))
                    entry.Open(obj);
                else obj.ReturnMap();
                return false;
            }
        }

        // Some game builds collect save types before plugins initialize.
        [HarmonyPatch(typeof(SaveManager), "GetTempSaveDataSerializer")]
        private static class SaveTypes
        {
            private static Type[] original, extended;
            private static void Prefix(ref Type[] extraTypes)
            {
                if (extraTypes == null || Array.IndexOf(extraTypes, typeof(NetworkEventTile)) >= 0) return;
                if (original != extraTypes)
                {
                    original = extraTypes;
                    extended = extraTypes.Concat(new[] { typeof(NetworkEventTile) }).ToArray();
                }
                extraTypes = extended;
            }
        }
    }
}
