using GameDataEditor;
using MultiplayerDeck.Network;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace MultiplayerDeck
{
    public static class StageMapSerializer
    {
        private static XmlSerializer mapSerializer;
        private static XmlSerializer Serializer => mapSerializer ?? (mapSerializer = new XmlSerializer(typeof(NetStageMapPacket), ExtraTypes));

        [Serializable]
        public class NetStageMapPacket
        {
            public string StageKey;
            public int StageNum;
            public Data_Map MapData;
            public EventGuard[] Guards;
            public MapSite[] Shops;
        }

        public class MapSite
        {
            public int X, Y;
            public string ObjectKey;
        }

        public class EventGuard : MapSite
        {
            public string Queue;
        }

        public static NetStageMapPacket CreateMapPacket()
        {

            var mapData = new Data_Map();
            mapData.Save();     // 依赖StageSystem.instance.Map
            var shops = new List<MapSite>();
            foreach (var site in StageSystem.instance.Map.EventTileList)
            {
                int x = (int)site.Pos.x, y = (int)site.Pos.y;
                var tile = mapData.MapTileInfo[x][y];
                if (!(tile.BaseEvent is FieldStoreSave) && !(tile.BaseEvent is SpecialStoreSave)) continue;
                shops.Add(new MapSite { X = x, Y = y, ObjectKey = site.TileEventObject.ObjectData?.Key });
                tile.BaseEvent = null;
            }

            return new NetStageMapPacket
            {
                StageKey = mapData.StageDataKey,
                StageNum = PlayData.TSavedata.StageNum,
                MapData = mapData,
                Shops = shops.ToArray(),
                Guards = StageSystem.instance.Map.EventTileList
                    .Where(t => t.TileEventObject != null && t.TileEventObject.Monster)
                    .Select(t => new EventGuard { X = (int)t.Pos.x, Y = (int)t.Pos.y,
                        Queue = t.TileEventObject.MonsterEvent?.Queue?.Key,
                        ObjectKey = t.TileEventObject.ObjectData?.Key }).ToArray()
            };
        }

        /// <summary>
        /// 序列化地图数据为 XML 字节数组（不含消息头，由 MessageDispatcher 处理）。
        /// </summary>
        public static byte[] SerializeMapPayload(NetStageMapPacket packet)
        {
            using (var payloadStream = new MemoryStream())
            {
                using (var gzip = new GZipStream(payloadStream, CompressionMode.Compress, true))
                    Serializer.Serialize(gzip, packet);
                return payloadStream.ToArray();
            }
        }

        /// <summary>
        /// 从 XML 字节数组反序列化地图数据（不含消息头）。
        /// </summary>
        public static NetStageMapPacket DeserializeMapPacketFromPayload(byte[] payload)
        {
            using (var payloadStream = new MemoryStream(payload))
            using (var gzip = new GZipStream(payloadStream, CompressionMode.Decompress))
            using (var reader = System.Xml.XmlReader.Create(gzip, new System.Xml.XmlReaderSettings { MaxCharactersInDocument = 16 * 1024 * 1024 }))
            {
                return (NetStageMapPacket)Serializer.Deserialize(reader);
            }
        }

        public static Type[] BuildMapExtraTypes()
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a =>
                {
                    try { return a.GetTypes(); }
                    catch { return Type.EmptyTypes; }
                })
                .Where(t =>
                    t.IsClass &&
                    !t.IsAbstract &&
                    (
                        typeof(TileType).IsAssignableFrom(t) ||
                        typeof(BaseEventClass).IsAssignableFrom(t)
                    ))
                .ToArray();
        }

        private static Type[] extraTypes;
        private static Type[] ExtraTypes
        {
            get
            {
                if (extraTypes == null)
                {
                    extraTypes = BuildMapExtraTypes();
                }
                return extraTypes;
            }
        }

        public static HexMap LoadRemoteMap(NetStageMapPacket packet)
        {
            if (packet == null || packet.MapData == null)
                throw new Exception("Invalid map packet");

            var stageData = new GDEStageData(packet.StageKey);

            PlayData.TSavedata.Data_StageMapData = packet.MapData;
            PlayData.TSavedata.NowStageMapKey = packet.StageKey;

            var map = packet.MapData.GeneratorMap_Load(stageData);
            // StageSystem otherwise overwrites the freshly initialized shelf with the tile's saved event.
            foreach (var shop in packet.Shops ?? Array.Empty<MapSite>())
                map.MapObject[shop.X, shop.Y].SaveMapTileData = null;
            return map;
        }
    }
}
