using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace MultiplayerDeck.Network.Messages
{
    // A request and its response carry the same client battle nonce. A command stays at
    // the head of the sender's queue until the host acknowledges its sequence number.
    public class EnemyCombatRequest : NetworkMessage
    {
        public string Client, Battle, Queue;
        public int Sequence;
        public EnemyChange Change;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Client); w.Write(Battle); w.Write(Queue); w.Write(Sequence);
            w.Write(JsonConvert.SerializeObject(Change));
        }
        public override void Deserialize(BinaryReader r)
        {
            Client = r.ReadString(); Battle = r.ReadString(); Queue = r.ReadString(); Sequence = r.ReadInt32();
            Change = JsonConvert.DeserializeObject<EnemyChange>(r.ReadString());
        }
        public override void Handle(RemotePlayer sender) => EnemyCombatSession.HandleRequest(sender, this);
    }

    public enum EnemyChangeKind { Apply, RemoveStacks, Remove, Health }

    public class EnemyChange
    {
        public EnemyChangeKind Kind;
        public string Enemy, Key, Source;
        public int Amount, Instance;
        public float Defense;
        public bool Nonlethal;
    }

    public class EnemyBuffState
    {
        public string Key;
        public int Instance, Lifetime;
        public float Defense;
        public int[] Remaining;
        public string[] Sources;
    }

    public class EnemyState
    {
        public string Enemy;
        public int Hp;
        public List<EnemyBuffState> Buffs = new List<EnemyBuffState>();
    }

    public class EnemyCombatSnapshot : NetworkMessage
    {
        public string Client, Battle;
        public int Revision, Accepted;
        public List<EnemyState> Enemies;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Client); w.Write(Battle); w.Write(Revision); w.Write(Accepted);
            w.Write(JsonConvert.SerializeObject(Enemies));
        }
        public override void Deserialize(BinaryReader r)
        {
            Client = r.ReadString(); Battle = r.ReadString(); Revision = r.ReadInt32(); Accepted = r.ReadInt32();
            Enemies = JsonConvert.DeserializeObject<List<EnemyState>>(r.ReadString());
        }
        public override void Handle(RemotePlayer sender) => EnemyCombatSession.Current?.Receive(sender, this);
    }
}
