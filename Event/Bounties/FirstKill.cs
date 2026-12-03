namespace MultiplayerDeck
{
    public sealed class FirstKill : KillBounty
    {
        protected override void Killed(Hit hit) => Met |= hit.Turn == 1;
    }
}
