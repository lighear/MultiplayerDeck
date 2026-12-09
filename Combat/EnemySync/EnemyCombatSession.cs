using System;
using System.Collections.Generic;
using System.Linq;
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
        internal readonly EnemySpawnSync Spawns;
        private bool hostCleared;
        internal bool HostRosterDefeated { get; private set; }
        internal bool? HostVictory => !lobby.IsOwner() && SharedBattleEnding.Coordinates(battle) ? hostCleared : (bool?)null;
        private readonly Dictionary<ulong, long> actionPositions = new Dictionary<ulong, long>();
        private long localPosition, confirmedPosition;
        internal int PreparedTurn, EndActionStart, WaveReadyTurn;
        internal bool EndingTurn;
        internal int AzarThirdTurn;
        private long CommonPosition => TogetherManager.players.Select(p => p.IsUser(lobby.ownerID) ? localPosition :
            actionPositions.TryGetValue(p.steamUser.m_SteamID, out var pos) ? pos : 0).DefaultIfEmpty().Min();

        internal System.Collections.IEnumerator WaitForActions(int turn, int speed, bool nextTurn)
        {
            long position = ((long)turn << 32) + ((long)speed - int.MinValue);
            localPosition = Math.Max(localPosition, position);
            pollAt = 0;
            while (Current == this && !battle.BattleEndBool && !hostCleared &&
                ((IsHost ? CommonPosition : confirmedPosition) < position || (nextTurn && !IsHost && PreparedTurn <= turn)))
                yield return null;
            if (nextTurn && IsHost && Current == this)
            {
                PreparedTurn = turn + 1;
                var azar = BattleEvent_LBFirst.MainP;
                if (azar != null && azar.Phase == 2 && azar.PhaseEnd) Duels.ThirdPhaseTurn = PreparedTurn;
            }
        }

        internal bool IsHost => lobby.IsOwner();
        internal bool Acknowledged(int request) => acknowledged >= request;
        private readonly Queue<EnemyChange> pending = new Queue<EnemyChange>();
        private readonly Dictionary<(ulong,string), int> accepted = new Dictionary<(ulong,string), int>();
        private readonly List<EnemyBuffEvent> buffEvents = new List<EnemyBuffEvent>();
        private readonly Dictionary<string, int> lastBossEvents = new Dictionary<string, int>();
        private readonly HashSet<Buff> resolvedMarks = new HashSet<Buff>();
        private readonly Dictionary<int,ulong> markClaims = new Dictionary<int,ulong>();
        private readonly Dictionary<string,(int Buffs, int Pain)> clientCursors = new Dictionary<string,(int, int)>();
        private readonly List<EnemyPainNumber> painNumbers = new List<EnemyPainNumber>();
        private readonly Dictionary<string,int> lastKillingHit = new Dictionary<string,int>();
        private readonly Dictionary<int,(P_Hein Passive, SkillParticle Particle)> heinHits =
            new Dictionary<int,(P_Hein, SkillParticle)>();

        internal void TrackHeinHit(int sequence, P_Hein passive, SkillParticle particle) =>
            heinHits[sequence] = (passive, particle);
        private int buffCursor, painCursor;
        internal bool ApplyingBuff { get; private set; }
        private string authority = "";
        private int acknowledged, revision;
        private float pollAt;
        internal readonly EnemyBuffReplica Buffs = new EnemyBuffReplica();
        internal readonly WildernessTyrantSync Tyrant = new WildernessTyrantSync();
        internal readonly AzarPhaseSync.DuelProgress Duels = new AzarPhaseSync.DuelProgress();
        internal bool Applying { get; private set; }

        private EnemyCombatSession(BattleSystem battle, ILobby lobby)
        {
            this.battle = battle;
            this.lobby = lobby;
            roster = EnemyRoster.For(battle);
            Spawns = new EnemySpawnSync(battle, roster, this);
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

        internal bool BeginUncurse()
        {
            var change = CaptureUncurse();
            if (!battle.CurseBattle && change.Removed.Length == 0) return false;
            if (IsHost) Remember(nonce, change);
            else pending.Enqueue(change);
            return true;
        }

        private EnemyChange CaptureUncurse()
        {
            roster.Observe(battle);
            return new EnemyChange { Kind = EnemyChangeKind.Uncurse, Removed = roster.Actors
                .Where(p => p.Value != null && !p.Value.IsDead && p.Value.Buffs.Any(b => b is B_CursedMob && !b.DestroyBuff))
                .Select(p => p.Key).ToArray() };
        }

        private void ReceiveUncurse(EnemyChange change)
        {
            battle.CurseBattle = false;
            foreach (var id in change.Removed)
            {
                if (!roster.Actors.TryGetValue(id, out var enemy) || enemy == null || enemy.IsDead) continue;
                foreach (var curse in enemy.Buffs.OfType<B_CursedMob>().Where(b => !b.DestroyBuff).ToArray())
                {
                    curse.Uncurse();
                    enemy.BuffRemove(curse.BuffData.Key);
                }
            }
            foreach (var enemy in battle.EnemyList)
            {
                var guard = enemy.BuffReturn(GameDataEditor.GDEItemKeys.Buff_P_Guard_LifeShare, false);
                if (guard != null) guard.PlusStat.maxhp = 0;
            }
        }

        internal int RequestSpawn(string id, EnemyBirth birth)
        {
            pending.Enqueue(new EnemyChange { Kind = EnemyChangeKind.Spawn, Enemy = id, Birth = birth });
            pollAt = 0;
            return acknowledged + pending.Count;
        }

        internal int Report(BattleChar enemy, EnemyChange change)
        {
            if ((change.Kind == EnemyChangeKind.Health ? Applying : ApplyingBuff) || enemy == null) return 0;
            if (!roster.TryIdentify(enemy, out var id))
            {
                roster.Observe(battle);
                if (!roster.TryIdentify(enemy, out id)) return 0;
            }
            if (!Spawns.CanReport(id)) return 0;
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
            if (IsHost) Duels.RefreshParticipants();
            if (!BattleSyncManager.Instance.battleStartDeckManager.deckReceived || lobby.IsOwner() || Time.unscaledTime < pollAt || battle.MainQueueData == null) return;
            pollAt = Time.unscaledTime + 0.45f;
            bool send = pending.Count > 0 && authority.Length > 0;
            MessageDispatcher.Send(new EnemyCombatRequest {
                Client = nonce, Battle = authority, Queue = battle.MainQueueData.Key, BuffCursor = buffCursor, PainCursor = painCursor,
                ActionPosition = pending.Count == 0 ? localPosition : 0,
                Sequence = acknowledged + 1, Change = send ? pending.Peek() : null
            });
        }

        internal static void HandleRequest(RemotePlayer sender, EnemyCombatRequest request)
        {
            var active = Current;
            if (lastFinished != null && lastFinished != active && request.Battle == lastFinished.nonce && sender != null &&
                lastFinished.accepted.ContainsKey((sender.steamUser.m_SteamID, request.Client)))
            {
                lastFinished.SendSnapshot(sender.steamUser.m_SteamID, request.Client, lastFinished.accepted[(sender.steamUser.m_SteamID, request.Client)], lastFinished.finalState, (request.BuffCursor, request.PainCursor));
                return;
            }
            active?.Answer(sender, request);
        }

        private List<EnemyState> Capture() => roster.Actors.Select(pair => new EnemyState {
            Enemy = pair.Key, Birth = Spawns.Describe(pair.Key),
            Hp = pair.Value == null || pair.Value.IsDead ? 0 : pair.Value.HP,
            MaxHp = pair.Value == null ? 0 : pair.Value.GetStat.maxhp,
            Azar = AzarPhaseSync.Capture(pair.Value, Duels),
            LastBossEvent = lastBossEvents.TryGetValue(pair.Key, out var eventNumber) ? eventNumber : 0
        }).ToList();

        internal void PublishDeath(BattleChar enemy)
        {
            if (!lobby.IsOwner() || !roster.TryIdentify(enemy, out _) || !enemy.IsDead) return;
            var state = Capture();
            if (state.All(s => s.Hp <= 0)) { finalState = state; lastFinished = this; }
            foreach (var client in accepted) SendSnapshot(client.Key.Item1, client.Key.Item2, client.Value, state, clientCursors[client.Key.Item2]);
        }

        private void Answer(RemotePlayer sender, EnemyCombatRequest request)
        {
            if (!lobby.IsOwner() || sender == null || !Guid.TryParseExact(request.Client, "N", out _) ||
                request.Queue != battle.MainQueueData?.Key || !TogetherManager.players.Any(p => p.IsUser(sender.steamUser))) return;
            var client = (sender.steamUser.m_SteamID, request.Client);
            var cursors = request.Battle == nonce ? (request.BuffCursor, request.PainCursor) : (0, 0);
            clientCursors[request.Client] = cursors;
            if (request.Battle == nonce && request.ActionPosition > 0) actionPositions[client.Item1] = request.ActionPosition;
            accepted.TryGetValue(client, out int ack);
            accepted[client] = ack;
            if (request.Battle == nonce && request.Change != null && request.Sequence == ack + 1)
            {
                var change = request.Change;
                if (change.Kind == EnemyChangeKind.Spawn)
                {
                    if (!SharedBattleEnding.ClearedLocally(battle)) Spawns.Accept(client.Item1, change.Enemy, change.Birth);
                }
                else if (change.Kind == EnemyChangeKind.Uncurse)
                {
                    var acceptedUncurse = CaptureUncurse();
                    ReceiveUncurse(acceptedUncurse);
                    Remember(nonce, acceptedUncurse);
                }
                else if (change.Kind == EnemyChangeKind.ClaimTargetMark)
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
                    if (change.Kind == EnemyChangeKind.Health && (change.BossPhase == 0 || change.BossPhase == BossHealthTransitions.Phase(actor)))
                    {
                        ForgottenKingSync.AcceptFinisher(actor, change);
                        long hp = (long)actor.HP + change.Amount;
                        Applying = true;
                        try { actor.HP = (int)Math.Min(actor.GetStat.maxhp, Math.Max(change.Nonlethal ? 1L : 0L, hp)); }
                        finally { Applying = false; }
                        if (change.Amount < 0 && actor.IsDead) lastKillingHit[request.Client] = request.Sequence;
                    }
                    else if (change.Kind == EnemyChangeKind.AzarDuelPlayed) Duels.Accept(actor, client.Item1);
                    else if (change.Kind == EnemyChangeKind.AzarDestroySword && actor.Info.KeyData == GameDataEditor.GDEItemKeys.Enemy_LBossFirst_Summons_0)
                        actor.Dead();
                    else if (change.Kind == EnemyChangeKind.AzarRelease) Duels.Resolve(actor, client.Item1);
                    else if (change.Kind == EnemyChangeKind.TyrantDamage)
                    {
                        Tyrant.Add(actor, change);
                        Remember(request.Client, change);
                    }
                    else if (change.Kind == EnemyChangeKind.SacrificeHit) EnemyCombatPatches.ResolveSacrifice(actor, change);
                    else if (change.Kind == EnemyChangeKind.SoulPulse) SharedSoulStigma.Pulse(this, actor, change);
                    // Native EnemyAwake depends only on the enemy. Let the host run it
                    // once per accepted shield trigger and replicate the resulting buffs.
                    else if (change.Kind == EnemyChangeKind.MirrorShield) new EItem.MirrorShield().EnemyAwake(actor);
                    else if ((change.Kind == EnemyChangeKind.Apply || change.Kind == EnemyChangeKind.Remove || change.Kind == EnemyChangeKind.RemoveStacks) &&
                        EnemyBuffReplica.Supports(change.Key) && string.IsNullOrEmpty(change.SourceEnemy))
                    {
                        change.AppliedBy = client.Item1;
                        if (change.Key == "B_Blockdebuff" && change.Kind == EnemyChangeKind.RemoveStacks &&
                            actor.BuffReturn(change.Key, false) is Buff resistance)
                            change.Removed = Buffs.LayerIds(resistance.StackInfo.Take(1));
                        ApplyBuff(actor, change);
                        Remember(request.Client, change);
                    }
                }
                accepted[client] = ++ack;
            }
            SendSnapshot(client.Item1, request.Client, ack, Capture(), cursors);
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
            if (change.Kind == EnemyChangeKind.BossTransition)
            {
                lastBossEvents[change.Enemy] = buffEvents.Count;
                Debug.Log($"[BossSync] Host #{buffEvents.Count} {change.Enemy} {change.Key} {change.BossStep}");
            }
        }

        private void ApplyBuff(BattleChar actor, EnemyChange change)
        {
            ApplyingBuff = true;
            try
            {
                var added = Buffs.ApplyCommand(actor, change, roster);
                if (added?.BuffData.Debuff == true)
                    foreach (var curtain in battle.IReturn<B_TW_Blue_2_T>())
                        curtain?.Buffadded(added.Usestate_L, actor, added);
            }
            finally { ApplyingBuff = false; }
        }

        internal void RecordPainNumber(BattleChar target, int damage, bool critical)
        {
            if (roster.TryIdentify(target, out var id))
                painNumbers.Add(new EnemyPainNumber { Number = painNumbers.Count + 1, Enemy = id, Damage = damage, Critical = critical });
        }

        private void ReceivePainNumbers(List<EnemyPainNumber> numbers)
        {
            foreach (var number in numbers)
            {
                if (number.Number <= painCursor) continue;
                if (number.Number != painCursor + 1 || !roster.Actors.TryGetValue(number.Enemy, out var target)) break;
                if (target != null && !target.IsDead)
                {
                    var view = Misc.UIInst(battle.EffectViewOb);
                    view.transform.position = target.GetTopPos();
                    view.GetComponent<EffectView>().InputDamage(number.Damage, number.Critical, false, true);
                }
                painCursor++;
            }
        }

        private void SendSnapshot(ulong recipient, string client, int ack, List<EnemyState> state, (int Buffs, int Pain) cursors)
        {
            lastKillingHit.TryGetValue(client, out int killingHit);
            MessageDispatcher.SendTo(new EnemyCombatSnapshot {
                ActionPosition = CommonPosition, PreparedTurn = PreparedTurn, WaveReadyTurn = WaveReadyTurn,
                Client = client, Battle = nonce, Revision = ++revision, Accepted = ack, KillingHit = killingHit,
                Events = buffEvents.Skip(Math.Max(0, cursors.Buffs)).Take(16).ToList(), Enemies = state,
                PainNumbers = painNumbers.Skip(Math.Max(0, cursors.Pain)).ToList(),
                HostCleared = SharedBattleEnding.ClearedLocally(battle), OpeningCurses = Spawns.OpeningCurses
            }, recipient);
        }

        internal void Receive(RemotePlayer sender, EnemyCombatSnapshot snapshot)
        {
            if (lobby.IsOwner() || sender == null || !sender.IsUser(lobby.ownerID) || snapshot.Client != nonce ||
                (authority.Length > 0 && snapshot.Battle != authority) || snapshot.Revision <= revision) return;
            authority = snapshot.Battle;
            revision = snapshot.Revision;
            confirmedPosition = snapshot.ActionPosition;
            PreparedTurn = snapshot.PreparedTurn;
            Spawns.ReceiveOpening(snapshot.OpeningCurses);
            (P_Hein Passive, SkillParticle Particle) kill = default;
            if (pending.Count > 0 && snapshot.Accepted == acknowledged + 1)
            {
                pending.Dequeue();
                acknowledged++;
                if (snapshot.KillingHit == acknowledged) heinHits.TryGetValue(acknowledged, out kill);
                (BountyBattle.Current as KillBounty)?.Acknowledge(acknowledged, snapshot.KillingHit == acknowledged);
                heinHits.Remove(acknowledged);
                pollAt = 0;
            }
            Applying = true;
            try
            {
                foreach (var state in snapshot.Enemies)
                    if (state.Azar != null && roster.Actors.TryGetValue(state.Enemy, out var boss))
                        AzarPhaseSync.Apply(boss, state.Azar, battle, this);
                Spawns.Apply(snapshot.Enemies, acknowledged, snapshot.HostCleared);
                ReceivePainNumbers(snapshot.PainNumbers);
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
                    if (item.Change.Kind == EnemyChangeKind.Uncurse)
                    {
                        if (!Spawns.OpeningComplete) break;
                        ReceiveUncurse(item.Change);
                        buffCursor++;
                        continue;
                    }
                    if (!roster.Actors.TryGetValue(item.Change.Enemy, out var target)) break;
                    if (target != null && !target.IsDead)
                    {
                        if (item.Change.Kind == EnemyChangeKind.BossTransition)
                        {
                            if (!BossHealthTransitions.Receive(target, item.Change)) break;
                            Debug.Log($"[BossSync] Applied #{item.Number} {item.Change.Enemy} {item.Change.Key} {item.Change.BossStep}");
                        }
                        else if (item.Change.Kind == EnemyChangeKind.TyrantDamage)
                        {
                            if (item.Origin != nonce) Tyrant.Add(target, item.Change);
                        }
                        else if (item.Change.Kind == EnemyChangeKind.SacrificeHit) EnemyCombatPatches.ResolveSacrifice(target, item.Change);
                        else if (item.Change.Kind == EnemyChangeKind.SoulProgress || item.Change.Kind == EnemyChangeKind.SoulBurst)
                            SharedSoulStigma.Receive(this, target, item.Change);
                        else if (item.Origin != nonce || (item.Change.Key == "B_Blockdebuff" && item.Change.Kind == EnemyChangeKind.RemoveStacks))
                            ApplyBuff(target, item.Change);
                        else Buffs.ConfirmLocal(target, item.Change, roster);
                    }
                    buffCursor++;
                }
                // The event journal is paged. A newer HP or victory snapshot must not
                // retire the actor before its final scripted transition has been delivered.
                hostCleared = snapshot.HostCleared && snapshot.Enemies.All(s => s.LastBossEvent <= buffCursor);
                HostRosterDefeated = hostCleared && snapshot.Enemies.Count > 0 && snapshot.Enemies.All(s => s.Hp <= 0);
                foreach (var state in snapshot.Enemies)
                {
                    if (!roster.Actors.TryGetValue(state.Enemy, out var enemy) || enemy == null || enemy.IsDead) continue;
                    if (state.Hp <= 0 && state.LastBossEvent > buffCursor) continue;
                    EnemyMaximumHealth.Receive(enemy.Info, state.MaxHp);
                    // Keep local predictions until the specific mutation is acknowledged.
                    if (enemy.HP != state.Hp && (state.Hp <= 0 || !pending.Any(c => c.Enemy == state.Enemy && c.Kind == EnemyChangeKind.Health)))
                        enemy.HP = state.Hp;
                }
            }
            finally { Applying = false; }
            WaveReadyTurn = snapshot.WaveReadyTurn;
            kill.Passive?.KillEffect(kill.Particle);
        }
    }
}
