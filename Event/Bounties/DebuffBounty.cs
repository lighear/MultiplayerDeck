using GameDataEditor;

namespace MultiplayerDeck
{
    public abstract class DebuffBounty : BountyBattle, IP_BuffAddAfter
    {
        public void BuffaddedAfter(BattleChar user, BattleChar target, Buff buff, StackBuff stack)
        {
            if (!(target is BattleEnemy) || user?.MyTeam != Battle.AllyTeam || !buff.BuffData.Debuff ||
                EnemyCombatSession.Current?.ApplyingBuff == true) return;
            string tag = buff.BuffData.BuffTag?.Key;
            // The vanilla buff UI uses the white border for every other debuff tag.
            if (tag != GDEItemKeys.BuffTag_CrowdControl && tag != GDEItemKeys.BuffTag_Debuff && tag != GDEItemKeys.BuffTag_DOT) tag = null;
            RefreshTurn();
            Record(target, tag);
        }
        protected abstract void Record(BattleChar target, string tag);
    }
}
