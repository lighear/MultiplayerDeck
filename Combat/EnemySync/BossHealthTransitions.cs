using MultiplayerDeck.Network.Messages;
using Step = MultiplayerDeck.Network.Messages.BossTransitionStep;

namespace MultiplayerDeck
{
    internal static class BossHealthTransitions
    {
        private static Buff replay;

        internal static int Phase(BattleChar enemy)
        {
            int phase = AzarPhaseSync.Phase(enemy);
            return phase != 0 ? phase : ForgottenKingSync.Phase(enemy);
        }

        internal static bool OnHealth(Buff passive, Step step)
        {
            if (passive == replay) return true;
            var session = EnemyCombatSession.Current;
            if (session == null || !(passive.BChar is BattleEnemy enemy)) return true;
            if (!session.IsHost) return false;
            if (step != Step.None)
                session.Report(enemy, new EnemyChange { Kind = EnemyChangeKind.BossTransition, Key = passive.BuffData.Key,
                    Amount = enemy.HP, BossStep = step });
            return true;
        }

        internal static bool Receive(BattleChar target, EnemyChange change)
        {
            var buff = target.BuffReturn(change.Key, false);
            switch (buff)
            {
                case P_King king: return ForgottenKingSync.Receive(king, change);
                case P_Gunman godo: return GodoSync.Receive(godo, change);
                case P_Shiranui shiranui: return ShiranuiSync.Receive(shiranui, change);
                case P_BombClown_0 clown: BomberClownSync.Receive(clown, change.BossStep); return true;
                case P_FanaticBoss judas when change.BossStep == Step.FanaticSecondPhase: JudasSync.Receive(judas); return true;
                case P_ProgramMaster_2nd _ when change.BossStep == Step.ProgramFirstRecovery || change.BossStep == Step.ProgramRecovery:
                    ProgramMasterSync.ReceiveRecovery(target, change.BossStep);
                    return true;
                default: return Replay(buff, change.Amount);
            }
        }

        internal static bool Replay(Buff buff, int hp)
        {
            if (!(buff is IP_HPChange callback) || !(buff.BChar is BattleEnemy enemy)) return false;
            int previousHp = enemy.Info.Hp;
            replay = buff;
            try
            {
                // Only this passive sees the threshold. The HP setter would also replay
                // unrelated damage reactions, last-hit rewards and other HP listeners.
                enemy.Info.Hp = hp;
                callback.HPChange(enemy, false);
            }
            finally
            {
                replay = null;
                if (!enemy.IsDead) enemy.Info.Hp = previousHp;
            }
            return true;
        }
    }
}
