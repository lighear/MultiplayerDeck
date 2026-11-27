using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    /// <summary>
    /// 地图同步消息。payload 用 XML 序列化的 StageMapSerializer.NetStageMapPacket。
    /// </summary>
    public class StageMapMessage : NetworkMessage
    {
        public int Generation;
        public byte[] Payload;

        public override void Serialize(BinaryWriter bw)
        {
            bw.Write(Generation);
            bw.Write(Payload.Length);
            bw.Write(Payload);
        }

        public override void Deserialize(BinaryReader br)
        {
            Generation = br.ReadInt32();
            int len = br.ReadInt32();
            if (len <= 0 || len != br.BaseStream.Length - br.BaseStream.Position) throw new InvalidDataException("Invalid map length");
            Payload = br.ReadBytes(len);
        }

        public override void Handle(RemotePlayer sender) => StageMapTransfer.Receive(sender, this);
    }
}
