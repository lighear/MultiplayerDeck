using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameDataEditor;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    internal sealed class EnemyCombatSession
    {
        private static EnemyCombatSession current;
        private static EnemyCombatSession lastFinished;
        private List<EnemyState> finalState;
        private readonly BattleSystem battle;
        private readonly ILobby lobby;
        private readonly string nonce = Guid.NewGuid().ToString("N");
        private readonly EnemyRoster roster;
        private readonly List<string> witchSummons = new List<string>();
        private int scheduledSummons;
        private bool witchCleared;
        internal bool SyncWitch { get; private set; } = true;
        internal bool WaitingForWitchClear => SyncWitch && IsWitch && !witchCleared && !lobby.IsOwner();
        internal bool IsWitch => battle.MainQueueData?.Key == GDEItemKeys.EnemyQueue_Queue_Witch;

        internal static bool IsWitchSummon(string key) => key == GDEItemKeys.EnemyQueue_Queue_Witch_S1 ||
            key == GDEItemKeys.EnemyQueue_Queue_Witch_S2 || key == GDEItemKeys.EnemyQueue_Queue_Witch_S3;

        internal void RecordWitchSummon(string key) => witchSummons.Add(key);

        private void ReceiveWitchSummons(EnemyCombatSnapshot snapshot)
        {
            if (!IsWitch) return;
            SyncWitch = snapshot.WitchSummons != null;
            if (!SyncWitch) return;
            witchCleared = snapshot.WitchCleared;
            while (!witchCleared && scheduledSummons < snapshot.WitchSummons.Length)
            {
                string queue = snapshot.WitchSummons[scheduledSummons++];
                if (IsWitchSummon(queue)) BattleSystem.DelayInput(ReplaySummon(queue));
            }
        }

        private IEnumerator ReplaySummon(string queue)
        {
            if (!witchCleared && battle == BattleSystem.instance && lobby == TogetherManager.ActiveLobby)
                yield return battle.NewEnemy(queue);
        }
        private readonly Queue<EnemyChange> pending = new Queue<EnemyChange>();
        private readonly Dictionary<(ulong,string), int> accepted = new Dictionary<(ulong,string), int>();
        private readonly List<EnemyBuffEvent> buffEvents = new List<EnemyBuffEvent>();
        private readonly HashSet<Buff> resolvedMarks = new HashSet<Buff>();
        private readonly Dictionary<int,ulong> markClaims = new Dictionary<int,ulong>();
        private readonly Dictionary<string,int> clientCursors = new Dictionary<string,int>();
        private readonly Dictionary<string,int> lastKillingHit = new Dictionary<string,int>();
        private readonly Dictionary<int,(P_Hein Passive, SkillParticle Particle)> heinHits =
            new Dictionary<int,(P_Hein, SkillParticle)>();

        internal void TrackHeinHit(int sequence, P_Hein passive, SkillParticle particle) =>
            heinHits[sequence] = (passive, particle);
        private int buffCursor;
        internal bool ApplyingBuff { get; private set; }
        private string authority = "";
        private int acknowledged, revision;
        private float pollAt;
        internal bool InitializingHealth { get; set; }
        internal readonly EnemyBuffReplica Buffs = new EnemyBuffReplica();
        internal bool Applying { get; private set; }

        private EnemyCombatSession(BattleSystem battle, ILobby lobby)
        {
            this.battle = battle;
            this.lobby = lobby;
            roster = EnemyRoster.For(battle);
        }

        public static EnemyCombatSession Current
        {
            get
            {
                var battle = BattleSystem.instance;
                var lobby = TogetherManager.ActiveLobby;
                if (lastFinished != null && lastFinished.lobby != lobby) lastFinished = null;
                if (battle == null || lobby == null) return current = null;
                if (current == null || current.battle != battle || current.lobby != lobby)
                    current = new EnemyCombatSession(battle, lobby);
                return current;
            }
        }

        internal int Report(BattleChar enemy, EnemyChange change)
        {
            if ((change.Kind == EnemyChangeKind.Health ? Applying : ApplyingBuff) || enemy == null) return 0;
            if (!roster.TryIdentify(enemy, out var id))
            {
                roster.Observe(battle);
                if (!roster.TryIdentify(enemy, out id)) return 0;
            }
            change.Enemy = id;
            if (lobby.IsOwner())
            {
                if (change.Kind != EnemyChangeKind.Health) Remember(nonce, change);
                return 0;
            }
            pending.Enqueue(change);
            if (pending.Count == 1) pollAt = 0;
            return acknowledged + pending.Count;
        }

        internal void Tick()
        {
            roster.Observe(battle);
            if (!BattleSyncManager.Instance.battleStartDeckManager.deckReceived || lobby.IsOwner() || Time.unscaledTime < pollAt || battle.MainQueueData == null) return;
            pollAt = Time.unscaledTime + 0.45f;
            bool send = pending.Count > 0 && authority.Length > 0;
            MessageDispatcher.Send(new EnemyCombatRequest {
                Client = nonce, Battle = authority, Queue = battle.MainQueueData.Key, BuffCursor = buffCursor,
                Sequence = acknowledged + 1, Change = send ? pending.Peek() : null
            });
        }

        internal static void HandleRequest(RemotePlayer sender, EnemyCombatRequest request)
        {
            var active = Current;
            if (lastFinished != null && lastFinished != active && request.Battle == lastFinished.nonce && sender != null &&
                lastFinished.accepted.ContainsKey((sender.steamUser.m_SteamID, request.Client)))
            {
                lastFinished.SendSnapshot(request.Client, lastFinished.accepted[(sender.steamUser.m_SteamID, request.Client)], lastFinished.finalState, request.BuffCursor);
                return;
            }
            active?.Answer(sender, request);
        }

        private List<EnemyState> Capture() => roster.Actors.Select(pair => new EnemyState { Enemy = pair.Key, Hp = pair.Value == null || pair.Value.IsDead ? 0 : pair.Value.HP, MaxHp = pair.Value == null ? 0 : pair.Value.GetStat.maxhp }).ToList();

        internal void PublishDeath(BattleChar enemy)
        {
            if (!lobby.IsOwner() || !roster.TryIdentify(enemy, out _) || !enemy.IsDead) return;
            var state = Capture();
            if (state.All(s => s.Hp <= 0)) { finalState = state; lastFinished = this; }
            foreach (var client in accepted) SendSnapshot(client.Key.Item2, client.Value, state, clientCursors[client.Key.Item2]);
        }

        private void Answer(RemotePlayer sender, EnemyCombatRequest request)
        {
            if (!lobby.IsOwner() || sender == null || !Guid.TryParseExact(request.Client, "N", out _) ||
                request.Queue != battle.MainQueueData?.Key || !TogetherManager.players.Any(p => p.IsUser(sender.steamUser))) return;
            var client = (sender.steamUser.m_SteamID, request.Client);
            clientCursors[request.Client] = request.Battle == nonce ? request.BuffCursor : 0;
            accepted.TryGetValue(client, out int ack);
            accepted[client] = ack;
            if (request.Battle == nonce && request.Change != null && request.Sequence == ack + 1)
            {
                var change = request.Change;
                if (change.Kind == EnemyChangeKind.ClaimTargetMark)
                {
                    if (markClaims.TryGetValue(change.Amount, out var recipient) && recipient == client.Item1)
                    {
                        markClaims.Remove(change.Amount);
                        var draw = BattleSyncManager.Instance.TakeTargetMarkCard(recipient, change.Amount);
                        if (draw != null) AddMarkEvent(draw);
                    }
                }
                else if (roster.Actors.TryGetValue(change.Enemy, out var actor) && actor != null && !actor.IsDead)
                {
                    if (change.Kind == EnemyChangeKind.Health)
                    {
                        long hp = (long)actor.HP + change.Amount;
                        Applying = true;
                        try { actor.HP = (int)Math.Min(actor.GetStat.maxhp, Math.Max(change.Nonlethal ? 1L : 0L, hp)); }
                        finally { Applying = false; }
                        if (change.Amount < 0 && actor.IsDead) lastKillingHit[request.Client] = request.Sequence;
                    }
                    else if (EnemyBuffReplica.Supports(change.Key) && string.IsNullOrEmpty(change.SourceEnemy))
                    {
                        change.AppliedBy = client.Item1;
                        ApplyBuff(actor, change);
                        Remember(request.Client, change);
                    }
                }
                accepted[client] = ++ack;
            }
            SendSnapshot(request.Client, ack, Capture(), request.Battle == nonce ? request.BuffCursor : 0);
        }

        // True lets vanilla resolve a locally owned mark. Remote marks get a ticket
        // so the caster's draw restrictions run before the host removes the shared card.
        internal bool OnTargetMarkDeath(Buff buff)
        {
            if (!resolvedMarks.Add(buff)) return false;
            ulong player = Buffs.LastApplier(buff);
            if (player == 0 || player == lobby.ownerID.m_SteamID) return true;
            bool combined = BattleSyncManager.Instance.battleStartDeckManager.Combined;
            if (combined && BattleSyncManager.FindTargetMarkCard() == null) return false;
            int ticket = buffEvents.Count + 1;
            if (combined) markClaims.Add(ticket, player);
            AddMarkEvent(new TargetMarkDraw { Recipient = player, Ticket = ticket });
            return false;
        }

        private void AddMarkEvent(TargetMarkDraw draw) =>
            buffEvents.Add(new EnemyBuffEvent { Number = buffEvents.Count + 1, MarkDraw = draw });

        private void ReceiveMarkEvent(TargetMarkDraw draw)
        {
            bool mine = TogetherManager.currentUser.steamUser.m_SteamID == draw.Recipient;
            if (draw.Card != null)
            {
                BattleSyncManager.Instance.ReceiveTargetMarkCard(draw, mine);
            }
            else if (mine)
            {
                if (!BattleSyncManager.Instance.battleStartDeckManager.Combined || battle.AllyTeam.CantDraw)
                {
                    // 独立牌库在施加端抽回卡牌，共享牌库也由该端处理禁止抽牌的回调。
                    var card = BattleSyncManager.FindTargetMarkCard();
                    if (card != null) battle.AllyTeam.ForceDrawF(card);
                    return;
                }
                pending.Enqueue(new EnemyChange { Kind = EnemyChangeKind.ClaimTargetMark, Amount = draw.Ticket });
                pollAt = 0;
            }
        }

        private void Remember(string origin, EnemyChange change)
        {
            buffEvents.Add(new EnemyBuffEvent { Number = buffEvents.Count + 1, Origin = origin, Change = change });
        }

        private void ApplyBuff(BattleChar actor, EnemyChange change)
        {
            ApplyingBuff = true;
            try { Buffs.ApplyCommand(actor, change, roster); }
            finally { ApplyingBuff = false; }
        }

        private void SendSnapshot(string client, int ack, List<EnemyState> state, int cursor)
        {
            lastKillingHit.TryGetValue(client, out int killingHit);
            MessageDispatcher.Send(new EnemyCombatSnapshot {
                Client = client, Battle = nonce, Revision = ++revision, Accepted = ack, KillingHit = killingHit,
                Events = buffEvents.Skip(Math.Max(0, cursor)).Take(16).ToList(), Enemies = state,
                WitchSummons = IsWitch ? witchSummons.ToArray() : null,
                WitchCleared = IsWitch && SharedBattleEnding.ClearedLocally(battle)
            });
        }

        internal void Receive(RemotePlayer sender, EnemyCombatSnapshot snapshot)
        {
            if (lobby.IsOwner() || sender == null || !sender.IsUser(lobby.ownerID) || snapshot.Client != nonce ||
                (authority.Length > 0 && snapshot.Battle != authority) || snapshot.Revision <= revision) return;
            authority = snapshot.Battle;
            revision = snapshot.Revision;
            ReceiveWitchSummons(snapshot);
            (P_Hein Passive, SkillParticle Particle) kill = default;
            if (pending.Count > 0 && snapshot.Accepted == acknowledged + 1)
            {
                pending.Dequeue();
                acknowledged++;
                if (snapshot.KillingHit == acknowledged) heinHits.TryGetValue(acknowledged, out kill);
                heinHits.Remove(acknowledged);
                pollAt = 0;
            }
            Applying = true;
            try
            {
                foreach (var item in snapshot.Events)
                {
                    if (item.Number <= buffCursor) continue;
                    if (item.Number != buffCursor + 1) break;
                    if (item.MarkDraw != null)
                    {
                        ReceiveMarkEvent(item.MarkDraw);
                        buffCursor++;
                        continue;
                    }
                    if (!roster.Actors.TryGetValue(item.Change.Enemy, out var target)) break;
                    if (target != null && !target.IsDead)
                    {
                        if (item.Origin != nonce) ApplyBuff(target, item.Change);
                        else Buffs.ConfirmLocal(target, item.Change, roster);
                    }
                    buffCursor++;
                }
                foreach (var state in snapshot.Enemies)
                {
                    if (!roster.Actors.TryGetValue(state.Enemy, out var enemy) || enemy == null || enemy.IsDead) continue;
                    EnemyMaximumHealth.Receive(enemy.Info, state.MaxHp);
                    // Keep local predictions until the specific mutation is acknowledged.
                    if (enemy.HP != state.Hp && (state.Hp <= 0 || !pending.Any(c => c.Enemy == state.Enemy && c.Kind == EnemyChangeKind.Health)))
                        enemy.HP = state.Hp;
                }
                if (witchCleared)
                {
                    // A summon may already be queued locally when the host finishes the fight.
                    foreach (var pair in roster.Actors.ToArray())
                        if (pair.Value != null && !pair.Value.IsDead && !snapshot.Enemies.Any(s => s.Enemy == pair.Key))
                            pair.Value.HP = 0;
                }
            }
            finally { Applying = false; }
            kill.Passive?.KillEffect(kill.Particle);
        }
    }
}
