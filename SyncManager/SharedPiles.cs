using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MultiplayerDeck
{
    // The draw and discard piles change together when a card moves or the game shuffles.
    internal sealed class SharedPiles
    {
        internal List<SkillNetworkDTO> Draw, Discard;
        internal static SharedPiles Capture(BattleTeam team) => new SharedPiles
        {
            Draw = team.Skills_Deck.Select(SkillSerializer.SkillToDTO).ToList(),
            Discard = team.Skills_UsedDeck.Select(SkillSerializer.SkillToDTO).ToList()
        };
        internal bool Matches(BattleTeam team) => Matches(Draw, team.Skills_Deck) && Matches(Discard, team.Skills_UsedDeck);
        private static bool Matches(List<SkillNetworkDTO> known, List<Skill> live)
        {
            if (known.Count != live.Count) return false;
            for (int i = 0; i < live.Count; i++)
                if (!SkillSerializer.Matches(live[i], known[i])) return false;
            return true;
        }
        internal bool Valid => Draw.Concat(Discard).All(c => !string.IsNullOrEmpty(c?.SkillKey));
        internal bool Same(SharedPiles other) => other != null &&
            Draw.SequenceEqual(other.Draw) && Discard.SequenceEqual(other.Discard);
        internal void Write(BinaryWriter w)
        {
            SkillSerializer.SkillDTOListSerialize(w, Draw);
            SkillSerializer.SkillDTOListSerialize(w, Discard);
        }
        internal static SharedPiles Read(BinaryReader r) => new SharedPiles
        {
            Draw = SkillSerializer.SkillDTOListDeserialize(r), Discard = SkillSerializer.SkillDTOListDeserialize(r)
        };

        // A stale edit is a multiset delta. A move is conditional on the source
        // still containing the card: replaying two shuffles cannot create two copies.
        internal SharedPiles Merge(SharedPiles before, SharedPiles after)
        {
            if (Same(before)) return after;
            var result = new SharedPiles { Draw = Draw.ToList(), Discard = Discard.ToList() };
            var drawAdds = Unmatched(after.Draw, before.Draw);
            var discardAdds = Unmatched(after.Discard, before.Discard);
            RemoveDepartures(result.Draw, Unmatched(before.Draw, after.Draw), discardAdds);
            RemoveDepartures(result.Discard, Unmatched(before.Discard, after.Discard), drawAdds);
            InsertAdditions(result.Draw, after.Draw, drawAdds);
            InsertAdditions(result.Discard, after.Discard, discardAdds);
            return result;
        }

        private static List<SkillNetworkDTO> Unmatched(List<SkillNetworkDTO> from, List<SkillNetworkDTO> matching)
        {
            var remaining = matching.ToList();
            return from.Where(card => !remaining.Remove(card)).ToList();
        }
        private static void RemoveDepartures(List<SkillNetworkDTO> pile, List<SkillNetworkDTO> removals, List<SkillNetworkDTO> otherAdds)
        {
            foreach (var card in removals)
                if (!pile.Remove(card)) otherAdds.Remove(card);
        }
        private static void InsertAdditions(List<SkillNetworkDTO> pile, List<SkillNetworkDTO> desired, List<SkillNetworkDTO> adds)
        {
            for (int i = 0; i < desired.Count && adds.Count > 0; i++)
                if (adds.Remove(desired[i])) pile.Insert(Math.Min(i, pile.Count), desired[i]);
        }

        internal bool Apply(BattleTeam team)
        {
            if (!Valid) return false;
            var available = team.Skills_Deck.Concat(team.Skills_UsedDeck)
                .Where(c => c != null).ToLookup(SkillSerializer.SkillToDTO)
                .Where(g => g.Key != null).ToDictionary(g => g.Key, g => new Queue<Skill>(g));
            Skill Resolve(SkillNetworkDTO dto) =>
                available.TryGetValue(dto, out var copies) && copies.Count > 0 ? copies.Dequeue() : SkillSerializer.CreateSkillFromDTO(dto);
            var draw = Draw.Select(Resolve).ToList();
            var discard = Discard.Select(Resolve).ToList();
            if (draw.Any(s => s == null) || discard.Any(s => s == null)) return false;
            team.Skills_Deck.Clear();
            team.Skills_Deck.AddRange(draw);
            team.Skills_UsedDeck.Clear();
            team.Skills_UsedDeck.AddRange(discard);
            return true;
        }
    }
}
