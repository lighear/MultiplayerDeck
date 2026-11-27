using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    public class RequestForBattleStartDeckMessage : NetworkMessage
    {
        public string Battle, Queue;
        public override void Serialize(BinaryWriter writer) { writer.Write(Battle); writer.Write(Queue); }
        public override void Deserialize(BinaryReader reader) { Battle = reader.ReadString(); Queue = reader.ReadString(); }
        public override void Handle(RemotePlayer sender) => BattleSyncManager.Instance.battleStartDeckManager.Request(sender, Battle, Queue);
    }
}
