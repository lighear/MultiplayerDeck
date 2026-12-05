using MultiplayerDeck.Network.Messages;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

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
            // The native callback is queued. Capture the parent/child relationship
            // now, while the parent-aware ParticleOut overload is still on the stack.
            return Announce(SkillD, Targets, SkillD == ChildParticle.Current);
        }

        [HarmonyPatch]
        private static class ChildParticle
        {
            internal static Skill Current;
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var target in new[] { typeof(BattleChar), typeof(List<BattleChar>) })
                    yield return AccessTools.Method(typeof(BattleChar), "ParticleOut", new[] { typeof(Skill), typeof(Skill), target });
            }
            private static void Prefix(Skill skill, out Skill __state) { __state = Current; Current = skill; }
            private static void Finalizer(Skill __state) => Current = __state;
        }

        private static IEnumerator Announce(Skill SkillD, List<BattleChar> Targets, bool followUp)
        {
            if (SkillD.Master.Info.Ally)
            {
                var message = SkillPlayedMessage.Capture(SkillD, Targets);
                message.FollowUp = followUp;
                MessageDispatcher.Send(message);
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
