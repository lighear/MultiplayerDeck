using MultiplayerDeck.Network.Messages;
using System;
using System.Collections;
using System.Collections.Generic;

namespace MultiplayerDeck
{
    public class BattleSyncPassive : IP_EnemyAwake, IP_PlayerTurn, IP_ParticleOut_After_Global, IP_BattleStart_Ones
    {
        public void EnemyAwake(BattleChar Enemy)
        {
            EnemyRoster.For(BattleSystem.instance).Register(Enemy);
            Enemy.BuffAdd(ModItemKeys.Buff_B_MultiplayerDeck_LifeLink, Enemy, false, 0, false, -1, true);
        }

        public void Turn()
        {
            // The game invokes IP_PlayerTurn after this turn's ordinary draws and their callbacks.
            BattleSyncManager.Instance.FinishTurnDraws();
            VoteManager.Instance.StartVote(VoteManager.VoteTheme.TurnEnd);
        }

        public IEnumerator ParticleOut_After_Global(Skill SkillD, List<BattleChar> Targets)
        {
            if (SkillD.Master.Info.Ally)
            {
                MessageDispatcher.Send(SkillPlayedMessage.Capture(SkillD, Targets));
            }
            yield break;
        }

        public void BattleStart(BattleSystem Ins)
        {
            BountyBattle.Begin(Ins);
            if (Ins != null && FieldSystem.instance != null && Ins.BossBattle)
            {
                FieldSystem.instance.BattleAfterDelegate = (FieldSystem.BattleAfterDel)Delegate.Combine(FieldSystem.instance.BattleAfterDelegate, new FieldSystem.BattleAfterDel(StageSyncManager.Instance.BossClear));
            }
        }
    }
}
