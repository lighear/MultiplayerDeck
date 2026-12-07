using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using GameDataEditor;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    internal sealed class EnemySpawnSync
    {
        private readonly BattleSystem battle;
        private readonly EnemyRoster roster;
        private readonly EnemyCombatSession session;
        private readonly Dictionary<string, EnemyBirth> births = new Dictionary<string, EnemyBirth>();
        private readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        private readonly Dictionary<string, BattleSystem.EnemyCreatInput> callbacks = new Dictionary<string, BattleSystem.EnemyCreatInput>();
        private readonly Dictionary<string, Prediction> predictions = new Dictionary<string, Prediction>();
        private static HashSet<string> enemyKeys;
        private bool openingReady;
        internal bool OpeningComplete => openingReady;
        private readonly List<string> openingCurses = new List<string>();
        private string[] receivedCurses;
        internal string[] OpeningCurses => openingReady ? openingCurses.ToArray() : null;
        internal void ReceiveOpening(string[] curses) { if (curses != null) receivedCurses = curses; }
        internal static bool OpeningRequest;

        private sealed class Prediction
        {
            internal int Request;
            internal float Created;
        }

        private sealed class Batch
        {
            internal string Id;
            internal int Index;
            internal bool Opening, Player;
        }

        // These scopes last one synchronous native call (or one MoveNext), never a Unity frame.
        private static Batch batch;
        internal static bool InOpening => batch?.Opening == true;
        private static Creation creating;
        private static Creation replay;
        internal sealed class Creation
        {
            internal EnemySpawnSync Owner;
            internal string Id;
            internal EnemyBirth Birth;
            internal Creation Previous;
            internal bool Player;
        }

        internal EnemySpawnSync(BattleSystem battle, EnemyRoster roster, EnemyCombatSession session)
        {
            this.battle = battle;
            this.roster = roster;
            this.session = session;
            openingReady = battle.TurnNum > 0;
        }

        internal EnemyBirth Describe(string id) => births.TryGetValue(id, out var value) ? value : null;
        internal bool CanReport(string id) => !predictions.TryGetValue(id, out var p) || p.Request > 0;

        private string Next(string source)
        {
            counts.TryGetValue(source, out int n);
            counts[source] = ++n;
            return source + "/" + n;
        }

        // A synchronous caller can retain the returned object. Match that caller's nth creation
        // even when another script summons the same species first on the other machine.
        private static string Caller()
        {
            foreach (var frame in new StackTrace().GetFrames())
            {
                var method = frame.GetMethod();
                var type = method?.DeclaringType;
                if (type == null || type == typeof(EnemySpawnSync) || type == typeof(BattleSystem) ||
                    type.DeclaringType == typeof(EnemySpawnPatches) || type == typeof(EnemySpawnPatches) ||
                    type.Namespace?.StartsWith("MonoMod.", StringComparison.Ordinal) == true ||
                    type.Namespace?.StartsWith("System.", StringComparison.Ordinal) == true) continue;
                return type.FullName + "." + method.Name;
            }
            return "native";
        }

        private string PlayerSource => "p/" + TogetherManager.currentUser.steamUser.m_SteamID;

        internal IEnumerator Factory(IEnumerator native, object[] arguments)
        {
            bool opening = OpeningRequest;
            bool player = EnemySpawnPatches.PlayerAction;
            var callback = arguments[arguments.Length - 1] as BattleSystem.EnemyCreatInput;
            // Only factories with a local continuation need a repeatable call-site identity.
            string id = opening ? null : player ? Next(PlayerSource) :
                callback != null ? Next("callback/" + callback.Method.DeclaringType?.FullName + "." + callback.Method.Name) :
                session.IsHost ? Next("spawn") : null;
            // Single-enemy coroutines can wait for a seat. This also keeps on-spawn passives
            // and a boss's own slot bookkeeping from running for a rejected summon.
            if (!opening && player && !session.IsHost && battle.TurnNum > 0 && arguments.Length > 1 && arguments[0] is string key)
            {
                bool custom = arguments[1] is Vector3;
                var pos = custom ? (Vector3)arguments[1] : Vector3.zero;
                return RequestActor(id + "/0", new EnemyBirth { Key = key, Custom = custom, X = pos.x, Y = pos.y, Z = pos.z }, callback);
            }
            if (!opening && !player && !session.IsHost)
            {
                return callback == null ? Empty() : AwaitActor(id + "/0", callback);
            }
            return Run(native, new Batch { Id = id, Opening = opening, Player = player });
        }

        private static IEnumerator Empty() { yield break; }

        private IEnumerator RequestActor(string id, EnemyBirth birth, BattleSystem.EnemyCreatInput callback)
        {
            if (!AwaitingActor) yield break;
            int ticket = session.RequestSpawn(id, birth);
            while (AwaitingActor && !session.Acknowledged(ticket)) yield return null;
            if (!AwaitingActor || !roster.Actors.TryGetValue(id, out var actor) ||
                actor == null || actor.IsDead) yield break;
            yield return new WaitForSeconds(0.25f);
            if (AwaitingActor && actor != null && !actor.IsDead) callback?.Invoke(actor);
        }

        private bool AwaitingActor => EnemyCombatSession.Current == session && !SharedBattleEnding.VictoryCommitted(battle);

        private IEnumerator Run(IEnumerator native, Batch scope)
        {
            try
            {
                if (scope.Opening && !session.IsHost)
                {
                    while (receivedCurses == null && EnemyCombatSession.Current == session) yield return null;
                    if (receivedCurses == null) yield break;
                }
                while (true)
                {
                    var previous = batch;
                    batch = scope;
                    bool more;
                    try { more = native.MoveNext(); }
                    finally { batch = previous; }
                    if (!more) break;
                    yield return native.Current;
                }
                if (scope.Opening) openingReady = true;
            }
            finally { (native as IDisposable)?.Dispose(); }
        }

        internal bool Begin(string key, Vector3 pos, bool custom, bool curse, ref BattleEnemy result, out Creation call)
        {
            call = null;
            var forced = replay;
            replay = null; // Nested spawns run through their own registration.
            var scope = creating == null ? batch : null;
            if (forced == null && scope?.Opening == true)
            {
                int index = scope.Index++;
                call = creating = new Creation { Owner = this, Birth = new EnemyBirth {
                    CurseKey = receivedCurses != null && index < receivedCurses.Length ? receivedCurses[index] : null } };
                return true;
            }
            bool player = forced == null && (scope?.Player ?? EnemySpawnPatches.PlayerAction);
            string id = forced?.Id ?? (scope != null ? scope.Id + "/" + scope.Index++ :
                player ? Next(PlayerSource) : Next("direct/" + Caller()));
            if (forced == null && roster.Actors.TryGetValue(id, out var existing))
            {
                result = existing as BattleEnemy;
                return false;
            }
            var birth = forced?.Birth ?? new EnemyBirth { Key = key, X = pos.x, Y = pos.y, Z = pos.z, Custom = custom, Curse = curse };
            call = new Creation { Owner = this, Id = id, Birth = birth, Previous = creating, Player = player };
            creating = call;
            if (session.IsHost || forced != null) births[id] = birth;
            else
            {
                predictions[id] = new Prediction { Created = Time.unscaledTime };
            }
            return true;
        }

        internal static void BindCreating(BattleEnemy actor)
        {
            if (creating?.Id != null) creating.Owner.roster.Bind(creating.Id, actor);
        }

        internal static void AttachCurse(BattleEnemy actor)
        {
            if (creating != null && !creating.Owner.session.IsHost && !string.IsNullOrEmpty(creating.Birth?.CurseKey))
                actor.BuffAdd(creating.Birth.CurseKey, actor);
        }

        internal static void End(Creation call, BattleEnemy result)
        {
            if (call == null) return;
            creating = call.Previous;
            var owner = call.Owner;
            if (owner.session.IsHost && result != null)
            {
                call.Birth.CurseKey = result.Buffs.OfType<B_CursedMob>().FirstOrDefault()?.BuffData.Key;
                if (call.Id == null) owner.openingCurses.Add(call.Birth.CurseKey);
            }
            if (call.Id == null) return;
            if (result == null)
            {
                owner.births.Remove(call.Id);
                owner.predictions.Remove(call.Id);
                owner.roster.Forget(call.Id);
                return;
            }
            owner.roster.Bind(call.Id, result);
            if (call.Player && owner.predictions.TryGetValue(call.Id, out var prediction))
                prediction.Request = owner.session.RequestSpawn(call.Id, call.Birth);
        }

        private IEnumerator AwaitActor(string id, BattleSystem.EnemyCreatInput callback)
        {
            // Some scripts use the callback's result immediately after yielding NewEnemy.
            // If only this peer rolled the call, let its action queue continue on timeout.
            float deadline = Time.unscaledTime + 3f;
            while (!births.ContainsKey(id) && battle == BattleSystem.instance && Time.unscaledTime < deadline)
                yield return null;
            if (battle != BattleSystem.instance) yield break;
            if (roster.Actors.TryGetValue(id, out var actor))
            {
                if (actor != null && !actor.IsDead) callback(actor);
            }
            else callbacks[id] = callback;
        }

        private BattleEnemy Create(string id, EnemyBirth birth)
        {
            var previous = replay;
            replay = new Creation { Id = id, Birth = birth };
            try
            {
                if (!birth.Custom && !session.IsHost) battle.AutoPosCalculate(1);
                var actor = battle.CreatEnemy(birth.Key, new Vector3(birth.X, birth.Y, birth.Z), birth.Custom, birth.Curse);
                battle.EnemyTeam.InitAliveCharFrameCount();
                battle.EnemyTeam.UpdateEnemyList();
                return actor;
            }
            finally { replay = previous; }
        }

        internal void Accept(ulong sender, string id, EnemyBirth birth)
        {
            if (birth?.Key == null || id == null || id.Length > 80 || !id.StartsWith("p/" + sender + "/", StringComparison.Ordinal) ||
                roster.Actors.ContainsKey(id) || battle.ClearEnabled || battle.BattleEndBool || !Finite(birth.X) || !Finite(birth.Y) || !Finite(birth.Z)) return;
            if (enemyKeys == null)
            {
                GDEDataManager.GetAllDataKeysBySchema(GDESchemaKeys.Enemy, out var keys);
                enemyKeys = new HashSet<string>(keys);
            }
            battle.EnemyTeam.InitAliveCharFrameCount();
            if (!enemyKeys.Contains(birth.Key)) return;
            var pos = new Vector3(birth.X, birth.Y, birth.Z);
            if (!birth.Custom)
            {
                int slot = battle.AutoPosCalculate(1);
                if (slot >= battle.EnemyAlignObjects.Count) return;
                pos = battle.EnemyAlignObjects[slot].localPosition;
            }
            // This encounter owns a custom slot table and can close it during a phase change.
            else if (birth.Key == GDEItemKeys.Enemy_LBossFirst_Summons_0 && BattleEvent_LBFirst.MainP != null)
            {
                if (BattleEvent_LBFirst.StopBattle || battle.EnemyTeam.AliveChars_Vanish.Count >= 5) return;
                pos = LBossFirst_Sword.SwordPosSet(birth.Key);
            }
            birth.X = pos.x; birth.Y = pos.y; birth.Z = pos.z;
            Create(id, birth);
        }

        private static bool Finite(float n) => !float.IsInfinity(n) && !float.IsNaN(n);

        internal void Apply(List<EnemyState> states, int acknowledged, bool cleared)
        {
            if (!openingReady && battle.TurnNum <= 0) return;
            // Azar rejects a third guard in EnemyAwake. A single snapshot may retire an
            // original sword and create its replacement, in either record order.
            foreach (var state in states)
                if (state.Hp == 0 && AzarPhaseSync.IsGuard(state.Birth?.Key) &&
                    roster.Actors.TryGetValue(state.Enemy, out var guard) && guard != null && !guard.IsDead)
                    guard.HP = 0;
            foreach (var state in states)
            {
                var birth = state.Birth;
                if (birth == null || births.ContainsKey(state.Enemy)) continue;
                string id = state.Enemy;
                roster.Actors.TryGetValue(id, out var actor);
                predictions.Remove(id);
                if (actor != null && actor.Info.KeyData != birth.Key)
                {
                    Withdraw(id);
                    actor = null;
                }
                if (actor == null && state.Hp > 0 && !cleared)
                {
                    if (!AzarPhaseSync.CanSpawn(birth.Key, battle)) continue;
                    actor = Create(id, birth);
                }
                else if (actor is BattleEnemy enemy && birth.Custom && !enemy.IsDead)
                {
                    var pos = new Vector3(birth.X, birth.Y, birth.Z);
                    if (battle.BossBattle && !enemy.Boss) pos.z -= 0.3f;
                    enemy.PosObject.transform.localPosition = pos;
                }
                if (actor != null && !actor.IsDead && !string.IsNullOrEmpty(birth.CurseKey) &&
                    !actor.BuffFind(birth.CurseKey, false)) actor.BuffAdd(birth.CurseKey, actor);
                births[id] = birth;
                if (actor == null) roster.Actors[id] = null; // A short-lived summon can die between polls.
                if (callbacks.TryGetValue(id, out var callback))
                {
                    callbacks.Remove(id);
                    if (actor != null && state.Hp > 0 && !actor.IsDead) callback(actor);
                }
            }
            foreach (var pair in predictions.ToArray())
            {
                // Direct synchronous mod calls must immediately receive a real BattleEnemy. Allow
                // their counterpart to arrive. Player requests instead have an exact acknowledgement.
                if (cleared || (pair.Value.Request > 0 ? acknowledged >= pair.Value.Request :
                    Time.unscaledTime - pair.Value.Created >= 3f))
                {
                    predictions.Remove(pair.Key);
                    Withdraw(pair.Key);
                }
            }
        }

        private void Withdraw(string id)
        {
            if (roster.Actors.TryGetValue(id, out var actor) && actor is BattleEnemy enemy && enemy != null && !enemy.IsDead)
            {
                battle.EnemyTeam.Chars.Remove(enemy);
                enemy.IsDead = true;
                battle.EnemyTeam.InitAliveCharFrameCount();
                enemy.DestroyObject(); // No death rewards or death-triggered summons for a rejected prediction.
            }
            roster.Forget(id);
        }
    }
}
