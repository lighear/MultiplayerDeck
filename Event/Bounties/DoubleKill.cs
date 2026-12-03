using System;
using System.Collections;
using System.Collections.Generic;

namespace MultiplayerDeck
{
    public sealed class DoubleKill : KillBounty, IP_ParticleOut_After
    {
        private readonly Dictionary<SkillParticle, int> groups = new Dictionary<SkillParticle, int>();
        private readonly Dictionary<int, int> firstVictim = new Dictionary<int, int>();
        private int attackNumber;
        public override void Init() { base.Init(); AllBuff = true; }
        public IEnumerator ParticleOut_After(Skill skill, List<BattleChar> targets)
        {
            // ParticleOutEnd has now initialized every particle of this cast, before their hits.
            // Each carries the original target list, including casts with one particle per enemy.
            if (skill.IsDamage)
            {
                int group = ++attackNumber;
                foreach (var particle in Battle.G_Particle)
                    if (particle != null && particle.SkillData == skill && particle.ALLTARGET == targets && !groups.ContainsKey(particle))
                        groups.Add(particle, group);
            }
            return Array.Empty<object>().GetEnumerator();
        }
        protected override int AttackGroup(SkillParticle particle) => groups.TryGetValue(particle, out int group) ? group : 0;
        protected override void Killed(Hit hit)
        {
            if (hit.Attack == 0) return;
            if (firstVictim.TryGetValue(hit.Attack, out int first)) Met |= first != hit.Target;
            else firstVictim.Add(hit.Attack, hit.Target);
        }
    }
}
