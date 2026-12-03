using System.Collections.Generic;

namespace MultiplayerDeck
{
    public sealed class TwoDebuffs : DebuffBounty
    {
        private readonly HashSet<string> tags = new HashSet<string>();
        protected override void OnNewTurn() => tags.Clear();
        protected override void Record(BattleChar target, string tag) { tags.Add(tag); Met |= tags.Count >= 2; }
    }
}
