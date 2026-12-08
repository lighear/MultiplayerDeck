using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    public class RequestForBattleStartDeckMessage : NetworkMessage
    {
        public string Battle, Queue;
        public bool Combined, HigherEnemyAttack;
        public int Entered;
        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(Battle); writer.Write(Queue); writer.Write(Combined);
            writer.Write(Entered);
            writer.Write(HigherEnemyAttack);
        }

        public override void Deserialize(BinaryReader reader)
        {
            Battle = reader.ReadString(); Queue = reader.ReadString(); Combined = reader.ReadBoolean();
            Entered = reader.BaseStream.Position < reader.BaseStream.Length ? reader.ReadInt32() : 1;
            HigherEnemyAttack = reader.BaseStream.Position < reader.BaseStream.Length && reader.ReadBoolean();
        }

        public override void Handle(RemotePlayer sender) => BattleSyncManager.Instance.battleStartDeckManager.Request(sender, Battle, Queue, Combined, Entered, HigherEnemyAttack);
    }
}
