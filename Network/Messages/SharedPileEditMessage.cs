using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    public class SharedPileEditMessage : NetworkMessage
    {
        internal string Battle;
        internal int Sequence, Version;
        internal SharedPiles Before, After;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Battle); w.Write(Sequence); w.Write(Version);
            if (Sequence > 0) { Before.Write(w); After.Write(w); }
        }
        public override void Deserialize(BinaryReader r)
        {
            Battle = r.ReadString(); Sequence = r.ReadInt32(); Version = r.ReadInt32();
            if (Sequence > 0) { Before = SharedPiles.Read(r); After = SharedPiles.Read(r); }
        }
        public override void Handle(RemotePlayer sender) => BattleSyncManager.Instance.ReceiveEdit(sender, this);
    }
}
