using System.Collections.Generic;
using System.Linq;
using GameDataEditor;

namespace MultiplayerDeck
{
    // 两张牌都在施放方的手牌里判断组合，所有玩家使用同一次判断结果。
    public abstract class TwinNetworkSkill : SkillExtended_Network
    {
        protected abstract string PartnerCard { get; }
        protected abstract string NormalBuff { get; }

        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            var partner = BChar.MyTeam.Skills.FirstOrDefault(card => card.MySkill.KeyID == PartnerCard);
            AddCustomNumbers(true, partner == null ? 0 : 1);
            partner?.Except();

            TargetBuff.Clear();
        }

        protected override void SharedSkillEffect(List<BattleChar> targets)
        {
            string buff = CustomNumbers[0] == 1 ? ModItemKeys.Buff_B_Twins_Multi_Supernova : NormalBuff;
            foreach (var ally in BattleSystem.instance.AllyTeam.AliveChars)
                ally.BuffAdd(buff, ally);
        }

        public override void Init()
        {
            base.Init();
            SkillBuffAdd(ModItemKeys.Buff_B_Twins_Multi_Supernova);
        }
    }

    public class B_Twins_Multi_Supernova : Buff, IP_PlayerTurn, IP_DamageTake
    {
        private bool usedProtection;

        public override void BuffStat()
        {
            PlusPerStat.Damage = 5 * StackNum;
            PlusStat.HEALTaken = 5 * StackNum;
        }

        public void Turn()
        {
            if (StackNum < BuffData.MaxStack)
            {
                BChar.BuffAdd(BuffData.Key, BChar);
            }
        }

        public void DamageTake(BattleChar User, int Dmg, bool Cri, ref bool resist, bool NODEF = false, bool NOEFFECT = false, BattleChar Target = null)
        {
            if (usedProtection || resist || Dmg <= 0 || !BChar.BuffFind(GDEItemKeys.Buff_B_Neardeath))
            {
                return;
            }

            usedProtection = true;
            resist = true;
            for (int i = 0; i < 2; i++)
            {
                BChar.BuffAdd(BuffData.Key, BChar);
            }
        }
    }
}
