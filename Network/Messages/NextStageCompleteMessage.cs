using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    public class NextStageCompleteMessage : NetworkMessage
    {
        public int Generation;
        public bool Final;
        public override void Serialize(BinaryWriter writer) { writer.Write(Generation); writer.Write(Final); }
        public override void Deserialize(BinaryReader reader) { Generation = reader.ReadInt32(); Final = reader.ReadBoolean(); }
        public override void Handle(RemotePlayer sender) => StageMapTransfer.ReceiveReady(sender, Generation, Final);
    }
}
