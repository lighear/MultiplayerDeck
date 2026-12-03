namespace MultiplayerDeck
{
    public sealed class BasicEveryTurn : BountyBattle, IP_SkillUse_BasicSkill, IP_TurnEnd
    {
        private int lastUsedTurn;
        public void SkillUseBasicSkill(Skill skill)
        {
            RefreshTurn();
            if (skill?.Master?.MyTeam == Battle.AllyTeam) lastUsedTurn = Turn;
        }

        protected override void OnNewTurn() => Failed |= Turn > lastUsedTurn + 1;
        public void TurnEnd() => Failed |= Turn > 0 && lastUsedTurn != Turn;
        protected override void OnFinish() => Met = Turn > 0 && lastUsedTurn == Turn && !Failed;
    }
}
