using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    public class S_Azar_Multi_0 : SkillExtended_Network
    {
        protected override void LocalSkillEffect(List<BattleChar> targets)
        {
            AddCustomNumbers(true, MySkill.AllExtendeds.Any(se => se is Azar_Ex_0) ? 1 : 0);
        }

        protected override void RemoteSkillEffect(List<BattleChar> targets)
        {
            var team = BattleSystem.instance.AllyTeam;
            var owners = team.AliveChars;
            if (owners.Count == 0) return;
            foreach (var card in team.Skills)
            {
                if (card.AllExtendeds.Any(e => e is Azar_Ex_0)) continue;
                Azar_Ex_0.Add(card, owners.Random(card.Master.GetRandomClass().Main));
                if (CustomNumbers[0] == 0) break;
            }
        }
    }
}
