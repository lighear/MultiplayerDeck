namespace MultiplayerDeck
{
    public abstract class PartyAtFinishBounty : BountyBattle
    {
        protected abstract bool Satisfies(BattleChar ally);
        private bool Ready()
        {
            bool any = false;
            foreach (var ally in Investigators)
            {
                any = true;
                if (!Satisfies(ally)) return false;
            }
            return any;
        }
        protected override void OnFinish() => Met = Ready();
    }
}
