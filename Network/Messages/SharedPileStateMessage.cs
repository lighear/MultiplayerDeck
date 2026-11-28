using System.Collections.Generic;
using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    public class SharedPileStateMessage : NetworkMessage
    {
        internal string Battle;
        internal int Version;
        internal int DrawnThrough;
        internal SharedPiles Piles;
        internal Dictionary<ulong,int> Accepted = new Dictionary<ulong,int>();
        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(Battle);
            writer.Write(Version);
            writer.Write(Accepted.Count);
            foreach (var pair in Accepted) { writer.Write(pair.Key); writer.Write(pair.Value); }
            Piles.Write(writer);
            writer.Write(DrawnThrough);
        }
        public override void Deserialize(BinaryReader reader)
        {
            Battle = reader.ReadString();
            Version = reader.ReadInt32();
            int count = reader.ReadInt32();
            if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 12)
                throw new InvalidDataException("Invalid deck acknowledgements");
            for (int i = 0; i < count; i++) Accepted.Add(reader.ReadUInt64(), reader.ReadInt32());
            Piles = SharedPiles.Read(reader);
            if (reader.BaseStream.Position < reader.BaseStream.Length) DrawnThrough = reader.ReadInt32();
        }
        public override void Handle(RemotePlayer sender) => BattleSyncManager.Instance.ReceivePiles(sender, this);
    }
}
