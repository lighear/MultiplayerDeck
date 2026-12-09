namespace MultiplayerDeck
{
    public sealed class BasicEveryTurn : BountyBattle, IP_SkillUse_BasicSkill, IP_PlayerTurn
    {
        private int lastUsedTurn;
        public void SkillUseBasicSkill(Skill skill)
        {
            RefreshTurn();
            if (skill?.Master?.MyTeam == Battle.AllyTeam) lastUsedTurn = Turn;
        }

        void IP_PlayerTurn.Turn() => RefreshTurn();

        protected override void OnNewTurn()
        {
            // A turn only becomes mandatory once the next turn actually starts.
            Failed |= Turn > lastUsedTurn + 1;
            Met = !Failed;
        }
    }
}
