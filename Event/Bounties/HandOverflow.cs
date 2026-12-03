using System;
using System.Collections;

namespace MultiplayerDeck
{
    public sealed class HandOverflow : BountyBattle, IP_HandFullWaste_Message
    {
        public IEnumerator HandFullWasteAfter(Skill wastedSkill)
        {
            // This notification is specific to CheckFullHand discarding the excess card.
            Met = true;
            return Array.Empty<object>().GetEnumerator();
        }
    }
}
