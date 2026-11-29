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
        public int Sequence, BuffCursor;
        public EnemyChange Change;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Client); w.Write(Battle); w.Write(Queue); w.Write(Sequence);
            w.Write(JsonConvert.SerializeObject(Change));
            w.Write(BuffCursor);
        }
        public override void Deserialize(BinaryReader r)
        {
            Client = r.ReadString(); Battle = r.ReadString(); Queue = r.ReadString(); Sequence = r.ReadInt32();
            Change = JsonConvert.DeserializeObject<EnemyChange>(r.ReadString());
            BuffCursor = r.ReadInt32();
        }
        public override void Handle(RemotePlayer sender) => EnemyCombatSession.HandleRequest(sender, this);
    }

    public enum EnemyChangeKind { Apply, RemoveStacks, Remove, Health, ClaimTargetMark }

    public class EnemyChange
    {
        public EnemyChangeKind Kind;
        public string Enemy, Key, Source;
        public int Amount;
        [JsonIgnore] internal ulong AppliedBy;
        public string Layer, SourceEnemy;
        public string[] Removed;
        public float Defense, Attack, Healing;
        public bool Nonlethal;
        [JsonIgnore] internal bool Remote;
    }

    public class EnemyBuffEvent
    {
        public int Number;
        public string Origin;
        public EnemyChange Change;
        public TargetMarkDraw MarkDraw;
    }

    public class TargetMarkDraw
    {
        public ulong Recipient;
        public int Ticket, PileVersion;
        public bool FromDiscard;
        public SkillNetworkDTO Card;
    }

    public class EnemyState
    {
        public string Enemy;
        public int Hp, MaxHp;
    }

    public class EnemyCombatSnapshot : NetworkMessage
    {
        public string Client, Battle;
        public int Revision, Accepted;
        public int KillingHit;
        public List<EnemyState> Enemies;
        public List<EnemyBuffEvent> Events;
        public string[] WitchSummons;
        public bool WitchCleared;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Client); w.Write(Battle); w.Write(Revision); w.Write(Accepted);
            w.Write(JsonConvert.SerializeObject(Enemies));
            w.Write(JsonConvert.SerializeObject(Events));
            w.Write(KillingHit);
            if (WitchSummons != null)
            {
                w.Write(WitchCleared);
                w.Write(JsonConvert.SerializeObject(WitchSummons));
            }
        }
        public override void Deserialize(BinaryReader r)
        {
            Client = r.ReadString(); Battle = r.ReadString(); Revision = r.ReadInt32(); Accepted = r.ReadInt32();
            Enemies = JsonConvert.DeserializeObject<List<EnemyState>>(r.ReadString());
            Events = JsonConvert.DeserializeObject<List<EnemyBuffEvent>>(r.ReadString());
            if (r.BaseStream.Position < r.BaseStream.Length) KillingHit = r.ReadInt32();
            if (r.BaseStream.Position < r.BaseStream.Length)
            {
                WitchCleared = r.ReadBoolean();
                WitchSummons = JsonConvert.DeserializeObject<string[]>(r.ReadString());
            }
        }
        public override void Handle(RemotePlayer sender) => EnemyCombatSession.Current?.Receive(sender, this);
    }
}
