using System.Linq;

namespace MultiplayerDeck
{
    public sealed class FullRecovery : BountyBattle, IP_HPChange, IP_SomeOneDead
    {
        public override void Init() { base.Init(); AllBuff = true; }

        // Native HPChange fires after recovery has been clamped, including on the
        // second hit that breaks the healing gauge. A later heal cannot erase a loss.
        public void HPChange(BattleChar ally, bool healed) => Check(ally);
        public void SomeOneDead(BattleChar ally) => Check(ally);
        private void Check(BattleChar ally)
        {
            if (Investigator(ally) && ally.MyTeam == Battle.AllyTeam && ally.Recovery != ally.GetStat.maxhp) Failed = true;
        }

        private void CheckParty()
        {
            if (!Failed)
                foreach (var ally in Battle.AllyTeam.Chars) Check(ally);
        }

        protected override void OnBegin() => CheckParty();
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (Current == this) CheckParty();
        }
        protected override void OnFinish() { CheckParty(); Met = !Failed && Investigators.Any(); }
    }
}
