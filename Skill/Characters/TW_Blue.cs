namespace MultiplayerDeck
{
    public class S_TW_Blue_Multi_0 : TwinNetworkSkill
    {
        protected override string PartnerCard => ModItemKeys.Skill_S_TW_Red_Multi_0;
        protected override string NormalBuff => ModItemKeys.Buff_B_TW_Blue_Multi_0;
    }

    public class B_TW_Blue_Multi_0 : Buff
    {
        public override void BuffStat() => PlusStat.HEALTaken = 10;
    }
}
