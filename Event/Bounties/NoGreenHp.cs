namespace MultiplayerDeck
{
    public sealed class NoGreenHp : PartyAtFinishBounty
    {
        protected override bool Satisfies(BattleChar ally) => ally.HP == ally.Recovery;
    }
}
