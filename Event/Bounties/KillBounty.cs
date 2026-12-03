using System.Collections.Generic;

namespace MultiplayerDeck
{
    public abstract class KillBounty : BountyBattle
    {
        // Keep the turn and attack from the local hit while the host resolves kill credit.
        protected struct Hit
        {
            internal int Turn, Attack, Target;
            internal string Actor;
        }
        private readonly Dictionary<int, Hit> pending = new Dictionary<int, Hit>();
        protected virtual int AttackGroup(SkillParticle particle) => 0;
        protected abstract void Killed(Hit hit);
        internal void RecordHit(BattleChar target, SkillParticle particle, BattleChar source, int sequence = 0)
        {
            var actor = source ?? particle?.UseStatus;
            if (actor?.MyTeam != Battle.AllyTeam) return;
            var hit = new Hit { Turn = Turn, Target = target.GetInstanceID(), Actor = Investigator(actor) ? actor.Info.KeyData : null,
                Attack = actor == particle?.UseStatus && particle != null ? AttackGroup(particle) : 0 };
            if (sequence > 0) pending[sequence] = hit;
            else Killed(hit);
        }
        internal void Acknowledge(int sequence, bool lethal)
        {
            if (!pending.TryGetValue(sequence, out var hit)) return;
            pending.Remove(sequence);
            if (lethal) Killed(hit);
        }
    }
}
