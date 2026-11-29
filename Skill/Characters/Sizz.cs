using GameDataEditor;
using System.Collections.Generic;

namespace MultiplayerDeck
{
    public class B_Sizz_Multi_0 : Buff_Network, IP_BuffAddAfter
    {
        public void BuffaddedAfter(BattleChar user, BattleChar target, Buff added, StackBuff stack)
        {
            // 原版移动伊芙时会先移除再添加，移回原位也会走到这里。
            if (added.BuffData.Key == GDEItemKeys.Buff_P_Sizz_0 && user == BChar)
            {
                SendBuffEffect(new[] { target });
            }
        }

        protected override void RemoteBuffEffect(BattleTeam team, IReadOnlyList<BattleChar> targets, IReadOnlyList<int> numbers)
        {
            foreach (var ally in targets)
            {
                ally.BuffAdd("B_Sizz_Multi_0_Attack", ally);
            }
        }
    }

    public class B_Sizz_Multi_0_Attack : Buff
    {
        public override void BuffStat() => PlusPerStat.Damage = 10 * StackNum;
    }
}
