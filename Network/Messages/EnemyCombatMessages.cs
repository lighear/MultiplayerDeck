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
        public long ActionPosition;
        public EnemyChange Change;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Client); w.Write(Battle); w.Write(Queue); w.Write(Sequence);
            w.Write(JsonConvert.SerializeObject(Change));
            w.Write(BuffCursor);
            w.Write(PainCursor);
            w.Write(ActionPosition);
        }
        public override void Deserialize(BinaryReader r)
        {
            Client = r.ReadString(); Battle = r.ReadString(); Queue = r.ReadString(); Sequence = r.ReadInt32();
            Change = JsonConvert.DeserializeObject<EnemyChange>(r.ReadString());
            BuffCursor = r.ReadInt32();
            PainCursor = r.ReadInt32();
            if (r.BaseStream.Position < r.BaseStream.Length) ActionPosition = r.ReadInt64();
        }
        public override void Handle(RemotePlayer sender) => EnemyCombatSession.HandleRequest(sender, this);
    }

    public enum EnemyChangeKind { Apply, RemoveStacks, Remove, Health, ClaimTargetMark, Spawn, SacrificeHit, Uncurse, MirrorShield, SoulPulse, SoulProgress, SoulBurst, TyrantDamage, BossTransition, AzarRelease, AzarDuelPlayed, AzarDestroySword }

    public enum BossTransitionStep { None, Threshold, DorchiDeath, KingLast, KingEnding, ClownBomb, ClownSecondBomb,
        FanaticSecondPhase, ProgramFirstRecovery, ProgramRecovery }

    public class EnemyChange
    {
        public EnemyChangeKind Kind;
        public EnemyBirth Birth;
        public string Enemy, Key, Source;
        public int Amount;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int Turn;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public BossTransitionStep BossStep;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int BossPhase;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] internal ulong AppliedBy;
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
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public AzarPhaseState Azar;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int LastBossEvent;
    }

    public class AzarPhaseState
    {
        public int Phase;
        public bool UpFirst, Barrier, Released, Finisher;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public ulong[] Duelists;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int DuelTotal;
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public int ThirdPhaseTurn;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string[] GuardChoices;
    }

    public class EnemyPainNumber
    {
        public string Enemy;
        public int Number, Damage;
        public bool Critical;
    }

    public sealed class TeammateHit : NetworkMessage
    {
        private string battleId, enemy;
        private int damage;
        private bool critical, pain;
        private UnityEngine.Vector3 position;

        internal static void Send(BattleChar target, UnityEngine.Vector3 position, int damage, bool critical, bool pain)
        {
            var opening = BattleSyncManager.Instance.battleStartDeckManager;
            if (!opening.Active || !opening.deckReceived || !EnemyRoster.For(BattleSystem.instance).TryIdentify(target, out var id)) return;
            MessageDispatcher.Send(new TeammateHit { battleId = opening.BattleId, enemy = id, position = position,
                damage = damage, critical = critical, pain = pain });
        }

        public override void Serialize(BinaryWriter w)
        {
            w.Write(battleId); w.Write(enemy); w.Write(damage); w.Write(critical); w.Write(pain);
            w.Write(position.x); w.Write(position.y); w.Write(position.z);
        }
        public override void Deserialize(BinaryReader r)
        {
            battleId = r.ReadString(); enemy = r.ReadString(); damage = r.ReadInt32(); critical = r.ReadBoolean(); pain = r.ReadBoolean();
            position = new UnityEngine.Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        }
        public override void Handle(RemotePlayer sender)
        {
            var battle = BattleSystem.instance;
            var opening = BattleSyncManager.Instance.battleStartDeckManager;
            if (battle == null || !opening.Active || opening.BattleId != battleId) return;
            EnemyRoster.For(battle).Actors.TryGetValue(enemy, out var target);
            var view = Misc.UIInst(battle.EffectViewOb);
            view.transform.position = target != null && !target.IsDead ? target.GetTopPos() : position;
            view.GetComponent<EffectView>().InputDamage(damage, critical, false, pain);
        }
    }

    public class EnemyCombatSnapshot : NetworkMessage
    {
        public string Client, Battle;
        public int Revision, Accepted, PreparedTurn, WaveReadyTurn;
        public long ActionPosition;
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
            w.Write(ActionPosition);
            w.Write(PreparedTurn);
            w.Write(WaveReadyTurn);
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
            if (r.BaseStream.Position < r.BaseStream.Length) { ActionPosition = r.ReadInt64(); PreparedTurn = r.ReadInt32(); }
            if (r.BaseStream.Position < r.BaseStream.Length) WaveReadyTurn = r.ReadInt32();
        }
        public override void Handle(RemotePlayer sender) => EnemyCombatSession.Current?.Receive(sender, this);
    }
}
