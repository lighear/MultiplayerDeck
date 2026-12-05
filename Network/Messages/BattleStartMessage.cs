using System.IO;
using UnityEngine;

namespace MultiplayerDeck.Network.Messages
{
    internal sealed class NodeRequestCancelled : NetworkMessage
    {
        internal string Id;
        public override void Serialize(BinaryWriter writer) => writer.Write(Id);
        public override void Deserialize(BinaryReader reader) => Id = reader.ReadString();
        public override void Handle(RemotePlayer sender) => FieldBattleLaunch.CancelNodeRequest(sender, Id);
    }

    /// <summary>战斗开始消息。</summary>
    public class BattleStartMessage : NetworkMessage
    {
        public string Id;
        public int Stage, MapGeneration;
        public string StageKey;
        public BloodMistMessage Mist;
        public string QueueData, Map;
        public bool NormalBattle;
        public bool Cursed;
        public string RewardKey;
        public string Preset;
        public bool NoGameover;
        internal bool RollOnHost;
        internal bool RegionBoss;
        internal int EncounterCount;
        internal string[] EncounterHistory;
        internal int NodeX = -1, NodeY = -1;
        internal string PreviousNodeId;

        public override void Serialize(BinaryWriter bw)
        {
            bw.Write(Id); bw.Write(Stage); bw.Write(MapGeneration); bw.Write(StageKey ?? "");
            bw.Write(QueueData ?? string.Empty);
            bw.Write(Map ?? string.Empty);
            bw.Write(NormalBattle);
            bw.Write(Cursed);
            bw.Write(RewardKey ?? string.Empty);
            bw.Write(Preset ?? string.Empty);
            bw.Write(NoGameover);
            bw.Write(Mist != null);
            Mist?.Serialize(bw);
            bw.Write(RollOnHost);
            bw.Write(EncounterCount);
            bw.Write(EncounterHistory?.Length ?? 0);
            if (EncounterHistory != null)
                foreach (string key in EncounterHistory) bw.Write(key);
            bw.Write(RegionBoss);
            if (NodeX >= 0)
            {
                bw.Write(NodeX); bw.Write(NodeY);
                if (!string.IsNullOrEmpty(PreviousNodeId)) bw.Write(PreviousNodeId);
            }
        }

        public override void Deserialize(BinaryReader br)
        {
            Id = br.ReadString(); Stage = br.ReadInt32(); MapGeneration = br.ReadInt32(); StageKey = br.ReadString();
            QueueData = br.ReadString(); Map = br.ReadString();
            NormalBattle = br.ReadBoolean();
            Cursed = br.ReadBoolean();
            RewardKey = br.ReadString();
            Preset = br.ReadString();
            NoGameover = br.ReadBoolean();
            if (br.ReadBoolean()) { Mist = new BloodMistMessage(); Mist.Deserialize(br); }
            if (br.BaseStream.Position == br.BaseStream.Length) return;
            RollOnHost = br.ReadBoolean();
            EncounterCount = br.ReadInt32();
            int count = br.ReadInt32();
            if (count < 0 || count > br.BaseStream.Length - br.BaseStream.Position)
                throw new InvalidDataException("Invalid encounter history");
            EncounterHistory = new string[count];
            for (int i = 0; i < count; i++) EncounterHistory[i] = br.ReadString();
            if (br.BaseStream.Position < br.BaseStream.Length) RegionBoss = br.ReadBoolean();
            if (br.BaseStream.Position < br.BaseStream.Length) { NodeX = br.ReadInt32(); NodeY = br.ReadInt32(); }
            if (NodeX >= 0 && br.BaseStream.Position < br.BaseStream.Length) PreviousNodeId = br.ReadString();
        }

        public override void Handle(RemotePlayer sender) => FieldBattleLaunch.Receive(sender, this);
    }
}
