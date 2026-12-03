using System.Collections.Generic;

namespace MultiplayerDeck
{
    public sealed class ThreeCasters : BountyBattle, IP_SkillUse_PlayerTeam_BuffOnly
    {
        private readonly HashSet<string> casters = new HashSet<string>();
        public override void Init() { base.Init(); AllBuff = true; }
        protected override void OnNewTurn() => casters.Clear();
        public void SkillUsePlayer_Buff(Skill skill, List<BattleChar> targets)
        {
            if (!Investigator(skill.Master)) return;
            RefreshTurn();
            casters.Add(skill.Master.Info.KeyData);
            Met |= casters.Count >= 3;
        }
    }
}
