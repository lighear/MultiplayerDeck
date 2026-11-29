using System.Collections.Generic;

namespace MultiplayerDeck
{
    public class S_Priest_Multi_0 : SkillExtended_Network
    {
        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            AddCustomNumbers(true, BChar.Info.LV);
        }

        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            BattleSystem.DelayInput(SharedProphecy.FromTeammate(CustomNumbers[0]));
        }
    }
}
