namespace MultiplayerDeck
{
    public sealed class SpareMana : BountyBattle, IP_TurnEnd
    {
        public void TurnEnd() => Met |= Battle.AllyTeam.AP >= 2;
    }
}
