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
        private readonly Queue<EnemyChange> pending = new Queue<EnemyChange>();
        private readonly Dictionary<(ulong,string), int> accepted = new Dictionary<(ulong,string), int>();
        private readonly Dictionary<(ulong,string,int), int> predictedInstances = new Dictionary<(ulong,string,int), int>();
        private string authority = "";
        private int acknowledged, revision;
        private float pollAt;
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
            if (Applying || lobby.IsOwner() || enemy == null || !roster.TryIdentify(enemy, out var id)) return 0;
            change.Enemy = id;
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
                Client = nonce, Battle = authority, Queue = battle.MainQueueData.Key,
                Sequence = acknowledged + 1, Change = send ? pending.Peek() : null
            });
        }

        internal static void HandleRequest(RemotePlayer sender, EnemyCombatRequest request)
        {
            var active = Current;
            if (lastFinished != null && lastFinished != active && request.Battle == lastFinished.nonce && sender != null &&
                lastFinished.accepted.ContainsKey((sender.steamUser.m_SteamID, request.Client)))
            {
                lastFinished.SendSnapshot(request.Client, request.Sequence, lastFinished.finalState);
                return;
            }
            active?.Answer(sender, request);
        }

        private List<EnemyState> Capture() => roster.Actors.Select(pair => Buffs.Capture(pair.Key, pair.Value)).ToList();

        internal void PublishDeath(BattleChar enemy)
        {
            if (!lobby.IsOwner() || !roster.TryIdentify(enemy, out _) || enemy.HP > 0) return;
            var state = Capture();
            if (state.All(s => s.Hp <= 0)) { finalState = state; lastFinished = this; }
            foreach (var client in accepted) SendSnapshot(client.Key.Item2, client.Value, state);
        }

        private void Answer(RemotePlayer sender, EnemyCombatRequest request)
        {
            if (!lobby.IsOwner() || sender == null || !Guid.TryParseExact(request.Client, "N", out _) ||
                request.Queue != battle.MainQueueData?.Key || !TogetherManager.players.Any(p => p.IsUser(sender.steamUser))) return;
            var client = (sender.steamUser.m_SteamID, request.Client);
            accepted.TryGetValue(client, out int ack);
            accepted[client] = ack;
            if (request.Battle == nonce && request.Change != null && request.Sequence == ack + 1)
            {
                var change = request.Change;
                if (roster.Actors.TryGetValue(change.Enemy, out var actor) && actor != null && !actor.IsDead)
                {
                    if (change.Kind == EnemyChangeKind.Health)
                    {
                        long hp = (long)actor.HP + change.Amount;
                        Applying = true;
                        try { actor.HP = (int)Math.Min(actor.GetStat.maxhp, Math.Max(change.Nonlethal ? 1L : 0L, hp)); }
                        finally { Applying = false; }
                    }
                    else
                    {
                        if (change.Instance < 0) predictedInstances.TryGetValue((client.Item1, client.Item2, -change.Instance), out change.Instance);
                        Buffs.ApplyCommand(actor, change);
                        if (change.Kind == EnemyChangeKind.Apply && EnemyBuffReplica.Supports(change.Key))
                        {
                            var buff = actor.BuffReturn(change.Key, false);
                            if (buff != null) predictedInstances[(client.Item1,client.Item2,request.Sequence)] = Buffs.AssignId(buff);
                        }
                    }
                }
                accepted[client] = ++ack;
            }
            SendSnapshot(request.Client, ack, Capture());
        }

        private void SendSnapshot(string client, int ack, List<EnemyState> state)
        {
            MessageDispatcher.Send(new EnemyCombatSnapshot {
                Client = client, Battle = nonce, Revision = ++revision, Accepted = ack,
                Enemies = state
            });
        }

        internal void Receive(RemotePlayer sender, EnemyCombatSnapshot snapshot)
        {
            if (lobby.IsOwner() || sender == null || !sender.IsUser(lobby.ownerID) || snapshot.Client != nonce ||
                (authority.Length > 0 && snapshot.Battle != authority) || snapshot.Revision <= revision) return;
            authority = snapshot.Battle;
            revision = snapshot.Revision;
            if (pending.Count > 0 && snapshot.Accepted == acknowledged + 1)
            {
                pending.Dequeue();
                acknowledged++;
                pollAt = 0;
            }
            Applying = true;
            try
            {
                foreach (var state in snapshot.Enemies)
                {
                    if (!roster.Actors.TryGetValue(state.Enemy, out var enemy) || enemy == null || enemy.IsDead) continue;
                    // Keep local predictions until the specific mutation is acknowledged.
                    if (!pending.Any(c => c.Enemy == state.Enemy && c.Kind != EnemyChangeKind.Health))
                        Buffs.Reconcile(enemy, state);
                    if (enemy.HP != state.Hp && !pending.Any(c => c.Enemy == state.Enemy && c.Kind == EnemyChangeKind.Health))
                        enemy.HP = state.Hp;
                }
            }
            finally { Applying = false; }
        }
    }
}
