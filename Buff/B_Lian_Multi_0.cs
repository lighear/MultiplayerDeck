using System.Collections.Generic;
using GameDataEditor;

namespace MultiplayerDeck
{
    public class B_Lian_Multi_0 : Buff_Network, IP_BuffAddAfter
    {
        public void BuffaddedAfter(BattleChar user, BattleChar target, Buff added, StackBuff stack)
        {
            if (added.BuffData.Key == GDEItemKeys.Buff_B_Lian_P_2 && target == BChar && user == BChar)
            {
                SendBuffEffect();
            }
        }

        protected override void RemoteBuffEffect(BattleTeam team, IReadOnlyList<BattleChar> targets, IReadOnlyList<int> numbers)
        {
            team.LucyChar.BuffAdd(ModItemKeys.Buff_B_Lian_Multi_0_Mana, team.LucyChar);
        }
    }

    public class B_Lian_Multi_0_Mana : LucyBuff, IP_PlayerTurn
    {
        public void Turn()
        {
            BChar.MyTeam.AP += StackNum;
            SelfDestroy();
        }
    }
}
