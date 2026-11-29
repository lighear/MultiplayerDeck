using System.Collections.Generic;
using System.Linq;
using GameDataEditor;

namespace MultiplayerDeck
{
    public class S_Control_Multi_0 : SkillExtended_Network
    {
        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            foreach (var ally in BattleSystem.instance.AllyTeam.AliveChars)
                ally.BuffAdd(ModItemKeys.Buff_B_Control_Multi_0, ally);
        }
    }

    public class B_Control_Multi_0 : Buff, IP_SkillUse_PlayerTeam_BuffOnly
    {
        public void SkillUsePlayer_Buff(Skill SkillD, List<BattleChar> Targets)
        {
            if (SkillD.Master != BChar || !SkillD.IsDamage || Targets == null) return;

            foreach (var enemy in Targets.OfType<BattleEnemy>().Distinct())
            {
                int chance = enemy.BuffFind(GDEItemKeys.Buff_B_Control_P) ? 40 : 15;
                enemy.BuffAdd(GDEItemKeys.Buff_B_Common_Rest, BChar, PlusTagPer: chance);
            }
        }
    }
}
