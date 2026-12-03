using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    // The board picks the concrete Lucy buff. Each bounty subscribes only to the
    // native interfaces it needs, so ordinary combat has no bounty listeners.
    public abstract class BountyBattle : LucyBuff
    {
        private static BountyBattle active;
        private BountyTicket ticket;
        private int observedTurn = -1;
        protected bool Met, Failed;
        protected BattleSystem Battle { get; private set; }
        protected int Turn => Battle.TurnNum;
        internal static BountyBattle Current => active?.Battle != null && active.Battle == BattleSystem.instance ? active : null;

        public override void Init()
        {
            Battle = BChar?.BattleInfo;
            base.Init();
        }

        internal static void Begin(BattleSystem battle)
        {
            active = null;
            var ticket = BountyBoard.Ticket;
            if (battle == null || ticket == null || ticket.Finished) return;
            var lucy = battle.AllyTeam.LucyChar;
            var buff = lucy.BuffAdd("B_MultiplayerDeck_Bounty_" + ticket.Job, lucy, StringHide: true) as BountyBattle;
            if (buff == null) return;
            active = buff;
            buff.ticket = ticket;
            buff.RefreshTurn();
            buff.OnBegin();
        }

        internal static void Finish(BattleSystem battle)
        {
            var buff = Current;
            if (buff == null || buff.Battle != battle) return;
            buff.RefreshTurn();
            buff.OnFinish();
            buff.ticket.Success = buff.Met && !buff.Failed;
            buff.ticket.Finished = true;
            active = null;
        }

        protected void RefreshTurn()
        {
            if (observedTurn == Turn) return;
            observedTurn = Turn;
            OnNewTurn();
        }

        protected virtual void OnBegin() { }
        protected virtual void OnNewTurn() { }
        protected virtual void OnFinish() { }
        // The base game's damage listeners run before resistance has been resolved.
        internal virtual void DamageResolved(int damage) { }
        protected static bool Investigator(BattleChar actor) =>
            actor is BattleAlly && !actor.Dummy && !actor.IsLucyNoC && actor.Info != null;
        protected IEnumerable<BattleChar> Investigators => Battle.AllyTeam.Chars.Where(Investigator);
        public override string NameExtended(string name) => Loc.Text("MD_Bounty_BuffName");
        public override string DescExtended()
        {
            if (ticket == null) return "";
            bool complete = ticket.Finished ? ticket.Success : Met && !Failed;
            string status = Loc.Text(complete ? "MD_Bounty_Met" : "MD_Bounty_Pending");
            return Loc.Format("MD_Bounty_Tooltip", Loc.Text("MD_Bounty_Desc_" + ticket.Job), status);
        }
    }
}
