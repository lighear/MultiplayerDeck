using System.Collections.Generic;

namespace MultiplayerDeck
{
    // Keep the spawn history for the whole battle, including time spent outside a lobby.
    internal sealed class EnemyRoster
    {
        private static BattleSystem owner;
        private static EnemyRoster current;
        private readonly Dictionary<BattleChar,string> identities = new Dictionary<BattleChar,string>();
        private readonly Dictionary<string,int> births = new Dictionary<string,int>();
        private readonly HashSet<BattleChar> defeated = new HashSet<BattleChar>();
        internal readonly Dictionary<string,BattleChar> Actors = new Dictionary<string,BattleChar>();

        internal static EnemyRoster For(BattleSystem battle)
        {
            if (owner != battle || current == null)
            {
                owner = battle;
                current = new EnemyRoster();
            }
            return current;
        }

        internal void Register(BattleChar enemy)
        {
            if (identities.TryGetValue(enemy, out var old))
            {
                if (!defeated.Remove(enemy)) return;
                Actors[old] = null;
            }
            string key = enemy.Info.KeyData;
            births.TryGetValue(key, out int index);
            births[key] = index + 1;
            var id = key + "/" + index;
            identities[enemy] = id;
            Actors.Add(id, enemy);
        }

        internal void Observe(BattleSystem battle)
        {
            if (battle.EnemyTeam?.Chars == null) return;
            foreach (var actor in battle.EnemyTeam.Chars)
                if (actor is BattleEnemy && actor.Info != null && actor.HP > 0 && !actor.IsDead) Register(actor);
        }

        internal void MarkDead(BattleChar actor) => defeated.Add(actor);
        internal void Bind(string id, BattleChar actor)
        {
            if (identities.TryGetValue(actor, out var previous) && previous != id) Actors.Remove(previous);
            identities[actor] = id;
            Actors[id] = actor;
        }

        internal void Forget(string id)
        {
            if (Actors.TryGetValue(id, out var actor) && !ReferenceEquals(actor, null))
            {
                identities.Remove(actor);
                defeated.Remove(actor);
            }
            Actors.Remove(id);
        }
        internal bool TryIdentify(BattleChar actor, out string id) => identities.TryGetValue(actor, out id);
    }
}
