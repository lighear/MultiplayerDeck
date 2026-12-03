using System.Collections.Generic;
using UnityEngine;

namespace MultiplayerDeck
{
    public class S_Momori_Multi_0 : SkillExtended_Network
    {
        public override string DescExtended(string desc) => desc.Replace("&a", MySkill?.Master?.Info == null
            ? Loc.Text("MD_Momori_MaxHealthFormula") : BChar.GetStat.maxhp.ToString());

        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            BattleSystem.DelayInput(P_Momori.MomoriPAdd(BChar, BChar.GetStat.maxhp));
        }

        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in BattleSystem.instance.AllyTeam.AliveChars)
                ally.BuffAdd(ModItemKeys.Buff_B_Momori_Multi_0, ally);
        }
    }

    public class B_Momori_Multi_0 : Buff, IP_DamageTakeChange
    {
        public override void BuffStat()
        {
            PlusStat.RES_CC = 20;
            PlusStat.RES_DEBUFF = 20;
            PlusStat.RES_DOT = 20;
        }

        public int DamageTakeChange(BattleChar Hit, BattleChar User, int Dmg, bool Cri, bool NODEF = false, bool NOEFFECT = false, bool Preview = false)
        {
            return NODEF ? Dmg : Mathf.RoundToInt(Dmg * 0.75f);
        }
    }
}
