using System.Collections.Generic;

namespace MultiplayerDeck
{
    public sealed class FocusFire : BountyBattle, IP_SkillUse_Target
    {
        private readonly Dictionary<BattleChar, HashSet<string>> attackers = new Dictionary<BattleChar, HashSet<string>>();
        public override void Init() { base.Init(); AllBuff = true; }
        protected override void OnNewTurn() => attackers.Clear();
        public void AttackEffect(BattleChar hit, SkillParticle particle, int damage, bool critical)
        {
            if (!(hit is BattleEnemy) || !Investigator(particle.UseStatus) || !particle.SkillData.IsDamage) return;
            RefreshTurn();
            if (!attackers.TryGetValue(hit, out var hitters)) attackers[hit] = hitters = new HashSet<string>();
            hitters.Add(particle.UseStatus.Info.KeyData);
            Met |= hitters.Count >= 3;
        }
    }
}
