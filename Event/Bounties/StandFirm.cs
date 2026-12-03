namespace MultiplayerDeck
{
    public sealed class StandFirm : PartyAtFinishBounty
    {
        protected override bool Satisfies(BattleChar ally) => !ally.IsDead && ally.HP > 0;
    }
}
