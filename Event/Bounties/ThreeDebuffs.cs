using System.Collections.Generic;

namespace MultiplayerDeck
{
    public sealed class ThreeDebuffs : DebuffBounty
    {
        private readonly Dictionary<BattleChar, HashSet<string>> targets = new Dictionary<BattleChar, HashSet<string>>();
        protected override void OnNewTurn() => targets.Clear();
        protected override void Record(BattleChar target, string tag)
        {
            if (tag == null) return;
            if (!targets.TryGetValue(target, out var tags)) targets[target] = tags = new HashSet<string>();
            tags.Add(tag);
            Met |= tags.Count >= 3;
        }
    }
}
