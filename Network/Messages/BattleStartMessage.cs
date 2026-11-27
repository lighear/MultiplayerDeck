using System.IO;
using UnityEngine;

namespace MultiplayerDeck.Network.Messages
{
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
        }

        public override void Handle(RemotePlayer sender) => FieldBattleLaunch.Receive(sender, this);
    }
}
