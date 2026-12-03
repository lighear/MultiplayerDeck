namespace MultiplayerDeck
{
    public sealed class HeavyHit : BountyBattle
    {
        internal override void DamageResolved(int damage) => Met |= damage >= 50;
    }
}
