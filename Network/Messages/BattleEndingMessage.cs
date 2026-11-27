using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    public sealed class BattleEndingMessage : NetworkMessage
    {
        public string Battle;
        public bool Final, Confirmed;
        public BattleSystem.BattleEndType Ending;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Battle); w.Write(Final); w.Write(Confirmed); w.Write((int)Ending);
        }
        public override void Deserialize(BinaryReader r)
        {
            Battle = r.ReadString(); Final = r.ReadBoolean(); Confirmed = r.ReadBoolean();
            Ending = (BattleSystem.BattleEndType)r.ReadInt32();
        }
        public override void Handle(RemotePlayer sender)
        {
            if (System.Enum.IsDefined(typeof(BattleSystem.BattleEndType), Ending)) SharedBattleEnding.Receive(sender, this);
        }
    }
}
