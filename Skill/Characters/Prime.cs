using System.Collections.Generic;

namespace MultiplayerDeck
{
    public class B_Prime_Multi_0 : Buff_Network, IP_Healed
    {
        public void Healed(BattleChar healer, BattleChar healedChar, int healNum, bool cri, int overHeal)
        {
            if (healedChar == BChar && healNum >= 2)
            {
                SendBuffEffect(healNum / 2);
            }
        }

        protected override void RemoteBuffEffect(BattleTeam team, IReadOnlyList<BattleChar> targets, IReadOnlyList<int> numbers)
        {
            team.partybarrier.BarrierHP += numbers[0];
        }
    }
}
