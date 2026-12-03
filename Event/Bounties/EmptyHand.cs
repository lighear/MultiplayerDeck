namespace MultiplayerDeck
{
    public sealed class EmptyHand : BountyBattle, IP_TurnEnd
    {
        public void TurnEnd() => Met |= Battle.AllyTeam.Skills.Count == 0;
    }
}
