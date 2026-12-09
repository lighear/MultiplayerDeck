using System.IO;
using UnityEngine;

namespace MultiplayerDeck.Network.Messages
{
    /// <summary>怪物清除消息。</summary>
    public class MonsterClearMessage : NetworkMessage
    {
        public float X;
        public float Y;

        public override void Serialize(BinaryWriter bw)
        {
            bw.Write(X);
            bw.Write(Y);
        }

        public override void Deserialize(BinaryReader br)
        {
            X = br.ReadSingle();
            Y = br.ReadSingle();
        }

        public override void Handle(RemotePlayer sender)
        {
            StageSyncManager.Instance.MonsterClear(new Vector2(X, Y));
        }
    }

    public sealed class EventGuardClearMessage : NetworkMessage
    {
        public int X, Y, Generation;
        public string Stage;
        public override void Serialize(BinaryWriter w) { w.Write(X); w.Write(Y); w.Write(Generation); w.Write(Stage); }
        public override void Deserialize(BinaryReader r) { X = r.ReadInt32(); Y = r.ReadInt32(); Generation = r.ReadInt32(); Stage = r.ReadString(); }
        public override void Handle(RemotePlayer sender)
        {
            var map = StageSystem.instance?.Map;
            if (map?.MapObject == null || map.StageData.Key != Stage || StageMapTransfer.CurrentGeneration != Generation ||
                X < 0 || X >= map.MapObject.GetLength(0) || Y < 0 || Y >= map.MapObject.GetLength(1)) return;
            var site = map.MapObject[X, Y].TileEventObject;
            if (site != null && site.Monster && site.MonsterEvent != null)
            {
                AdventureCheckpoint.RememberGuard(site);
                site.MonsterEvent.MonsterEnd();
            }
        }
    }
}
