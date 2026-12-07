using System.Collections.Generic;
using MultiplayerDeck.Network.Messages;

namespace MultiplayerDeck
{
    // Reuse the boss's native target conversion. This cast belongs to another team's
    // control effect, so its lifetime and on-use reward cannot use a local MainBuff.
    internal sealed class RemotePopeAttack : Skill_Extended_B_S3_Boss_Pope_P_0
    {
        internal AllyCastMessage Resolution;

        public override void FixedUpdate() { }

        public override void SkillUseSingleAfter(Skill skill, List<BattleChar> targets)
        {
            var reply = Resolution;
            if (reply == null || reply.Battle != BattlePartyStatusMessage.CurrentBattle) return;
            Resolution = null;
            MessageDispatcher.SendTo(reply, reply.Recipient);
        }
    }
}
