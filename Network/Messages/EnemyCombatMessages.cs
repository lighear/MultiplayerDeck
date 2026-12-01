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
        public int Sequence, BuffCursor, PainCursor;
        public EnemyChange Change;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Client); w.Write(Battle); w.Write(Queue); w.Write(Sequence);
            w.Write(JsonConvert.SerializeObject(Change));
            w.Write(BuffCursor);
            w.Write(PainCursor);
        }
        public override void Deserialize(BinaryReader r)
        {
            Client = r.ReadString(); Battle = r.ReadString(); Queue = r.ReadString(); Sequence = r.ReadInt32();
            Change = JsonConvert.DeserializeObject<EnemyChange>(r.ReadString());
            BuffCursor = r.ReadInt32();
            PainCursor = r.ReadInt32();
        }
        public override void Handle(RemotePlayer sender) => EnemyCombatSession.HandleRequest(sender, this);
    }

    public enum EnemyChangeKind { Apply, RemoveStacks, Remove, Health, ClaimTargetMark, Spawn, SacrificeHit, Uncurse }

    public class EnemyChange
    {
        public EnemyChangeKind Kind;
        public EnemyBirth Birth;
        public string Enemy, Key, Source;
        public int Amount;
        [JsonIgnore] internal ulong AppliedBy;
        public string Layer, SourceEnemy;
        public string[] Removed;
        public float Defense, Attack, Healing, DotHit;
        public bool Nonlethal;
        [JsonIgnore] internal bool Remote;
        [JsonIgnore] internal int RemainingHits;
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

    public class EnemyBirth
    {
        public string Key;
        public string CurseKey;
        public float X, Y, Z;
        public bool Custom, Curse;
    }

    public class EnemyState
    {
        public string Enemy;
        public int Hp, MaxHp;
        public EnemyBirth Birth;
    }

    public class EnemyPainNumber
    {
        public string Enemy;
        public int Number, Damage;
        public bool Critical;
    }

    public class EnemyCombatSnapshot : NetworkMessage
    {
        public string Client, Battle;
        public int Revision, Accepted;
        public int KillingHit;
        public List<EnemyState> Enemies;
        public List<EnemyBuffEvent> Events;
        public List<EnemyPainNumber> PainNumbers;
        public bool HostCleared;
        public string[] OpeningCurses;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Client); w.Write(Battle); w.Write(Revision); w.Write(Accepted);
            w.Write(JsonConvert.SerializeObject(Enemies));
            w.Write(JsonConvert.SerializeObject(Events));
            w.Write(KillingHit);
            w.Write(HostCleared);
            w.Write(JsonConvert.SerializeObject(OpeningCurses));
            w.Write(JsonConvert.SerializeObject(PainNumbers));
        }
        public override void Deserialize(BinaryReader r)
        {
            Client = r.ReadString(); Battle = r.ReadString(); Revision = r.ReadInt32(); Accepted = r.ReadInt32();
            Enemies = JsonConvert.DeserializeObject<List<EnemyState>>(r.ReadString());
            Events = JsonConvert.DeserializeObject<List<EnemyBuffEvent>>(r.ReadString());
            KillingHit = r.ReadInt32();
            HostCleared = r.ReadBoolean();
            OpeningCurses = JsonConvert.DeserializeObject<string[]>(r.ReadString());
            PainNumbers = JsonConvert.DeserializeObject<List<EnemyPainNumber>>(r.ReadString());
        }
        public override void Handle(RemotePlayer sender) => EnemyCombatSession.Current?.Receive(sender, this);
    }
}
