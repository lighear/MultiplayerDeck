using System.Collections.Generic;

namespace MultiplayerDeck
{
    public sealed class LateFinisher : KillBounty, IP_SkillUse_PlayerTeam_BuffOnly
    {
        private readonly HashSet<string> openingAttacks = new HashSet<string>();
        public override void Init() { base.Init(); AllBuff = true; }
        public void SkillUsePlayer_Buff(Skill skill, List<BattleChar> targets)
        {
            if (Turn == 1 && Investigator(skill.Master) && skill.IsDamage) openingAttacks.Add(skill.Master.Info.KeyData);
        }
        protected override void Killed(Hit hit) => Met |= hit.Turn == 2 && hit.Actor != null && !openingAttacks.Contains(hit.Actor);
    }
}
