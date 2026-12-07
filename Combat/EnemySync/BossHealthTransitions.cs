using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameDataEditor;
using HarmonyLib;
using I2.Loc;
using Step = MultiplayerDeck.Network.Messages.BossTransitionStep;
using MultiplayerDeck.Network.Messages;

namespace MultiplayerDeck
{
    // A snapshot can contain 1 HP or a full second health bar even though the passive
    // actually saw zero. Journal the native threshold separately from the resulting HP.
    [HarmonyPatch]
    internal static class BossHealthTransitions
    {
        private static Buff replay;

        internal static int Phase(BattleChar enemy)
        {
            if (enemy.Info.KeyData == GDEItemKeys.Enemy_LBossFirst && BattleEvent_LBFirst.MainP?.BChar == enemy)
                return BattleEvent_LBFirst.MainP.Phase;
            if (enemy.Info.KeyData == GDEItemKeys.Enemy_S4_King_0 && enemy is BattleEnemy king && king.Ai is Ai_King ai)
                return ai.Phase;
            return 0;
        }

        internal static string Finisher(BattleChar enemy)
        {
            if (enemy.Info.KeyData == GDEItemKeys.Enemy_S4_King_0 &&
                enemy.BuffReturn(GDEItemKeys.Buff_P_S4_King, false) is P_King king && king.LastAttkacted)
                return GDEItemKeys.Skill_S_S4_King_LastAttack;
            return null;
        }

        internal static void AcceptFinisher(BattleChar enemy, EnemyChange hit)
        {
            if (hit.Amount < 0 && hit.Key == GDEItemKeys.Skill_S_S4_King_LastAttack &&
                enemy.Info.KeyData == GDEItemKeys.Enemy_S4_King_0 && enemy.BuffFind(GDEItemKeys.Buff_B_S4_King_Last, false) &&
                enemy.BuffReturn(GDEItemKeys.Buff_P_S4_King, false) is P_King king)
                king.LastAttkacted = true;
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var type in new[] { typeof(P_DorchiX), typeof(P_King), typeof(P_Gunman),
                typeof(P_Shiranui), typeof(P_ProgramMaster), typeof(P_ProgramMaster_LucyAttack) })
                yield return AccessTools.Method(type, "HPChange");
        }

        private static Step Trigger(Buff buff, int hp)
        {
            switch (buff)
            {
                case P_DorchiX dorchi:
                    return !dorchi.Phase && hp <= 1 ? Step.Threshold : dorchi.Phase && hp <= 0 ? Step.DorchiDeath : Step.None;
                case P_King king:
                    if (king.MainAI?.Phase == 1 && hp <= 450 && !king.BChar.BuffFind(GDEItemKeys.Buff_B_S4_King_P1_Half, false))
                        return Step.Threshold;
                    if (king.MainAI?.Phase == 2 && hp <= 0)
                    {
                        if (!king.LastAttkacted && !king.BChar.BuffFind(GDEItemKeys.Buff_B_S4_King_Last, false)) return Step.KingLast;
                        if (king.LastAttkacted && !king.EndEnable) return Step.KingEnding;
                    }
                    break;
                case P_Gunman gunman when gunman.MainAI?.Phase == 1 && hp <= 225:
                case P_Shiranui shiranui when shiranui.MainAI?.Phase2 == 0 && hp <= 230:
                case P_ProgramMaster master when master.Phase == 1 && Misc.NumToPer(buff.BChar.GetStat.maxhp, hp) <= 50f:
                case P_ProgramMaster_LucyAttack lucy when !lucy.LastAttackOnes && hp <= 0:
                    return Step.Threshold;
            }
            return Step.None;
        }

        private static bool Prefix(Buff __instance)
        {
            if (__instance == replay) return true;
            var session = EnemyCombatSession.Current;
            if (session == null || !(__instance.BChar is BattleEnemy enemy)) return true;
            if (!session.IsHost) return false;
            var step = Trigger(__instance, enemy.HP);
            if (step != Step.None)
                session.Report(enemy, new EnemyChange { Kind = EnemyChangeKind.BossTransition, Key = __instance.BuffData.Key,
                    Amount = enemy.HP, BossStep = step });
            return true;
        }

        internal static bool Receive(BattleChar target, EnemyChange change)
        {
            var buff = target.BuffReturn(change.Key, false);
            var step = change.BossStep;
            if (buff is P_FanaticBoss fanatic && step == Step.FanaticSecondPhase)
            {
                if (!fanatic.Phase2)
                {
                    var battle = BattleSystem.instance;
                    fanatic.Phase2 = true;
                    fanatic.BombNum = 2;
                    if (battle.FogTurn > battle.TurnNum) battle.FogTurn = battle.TurnNum + 1;
                    battle.AllyTeam.LucyChar.BuffAdd(GDEItemKeys.Buff_B_FanaticBoss_Phase2, target);
                    BattleSystem.DelayInput(BattleText.InstBattleText_Co(((BattleEnemy)target).MyUIObject.custom.Head.transform.position,
                        ScriptLocalization.CharText_Enemy_Fanatic.Phase2));
                }
                return true;
            }
            if (buff is P_ProgramMaster_2nd && (step == Step.ProgramFirstRecovery || step == Step.ProgramRecovery))
            {
                // HP and maximum HP follow the snapshot. Calling Heal again here would
                // send a second, delayed heal back to the host after subsequent damage.
                bool first = step == Step.ProgramFirstRecovery;
                BattleSystem.DelayInputAfter(BattleText.InstBattleText_Co(target, first ?
                    ScriptLocalization.CharText_Enemy_ProgramMaster2nd.Desc_1 : ScriptLocalization.CharText_Enemy_ProgramMaster2nd.Desc_2));
                if (first) BattleSystem.DelayInputAfter(BattleText.InstBattleText_Co(target, ScriptLocalization.CharText_Enemy_ProgramMaster2nd.Desc_3));
                return true;
            }
            if (buff is P_BombClown_0 clown)
            {
                if (step == Step.ClownBomb)
                {
                    clown.Phase = true;
                    BattleSystem.DelayInputAfter(clown.PhaseBombAdd());
                }
                else if (step == Step.ClownSecondBomb)
                {
                    clown.Phase2 = true;
                    BattleSystem.DelayInputAfter(clown.PhaseBombAdd2());
                }
                return true;
            }
            if (!(buff is IP_HPChange callback) || !(target is BattleEnemy enemy)) return false;
            if (buff is P_King king)
            {
                king.MainAI = enemy.Ai as Ai_King;
                if (king.MainAI == null) return false;
                if (step == Step.KingLast || step == Step.KingEnding)
                {
                    king.MainAI.Phase = 2;
                    king.LastAttkacted = step == Step.KingEnding;
                }
            }
            if (buff is P_Gunman gunman && (gunman.MainAI = enemy.Ai as AI_Gunman) == null) return false;
            if (buff is P_Shiranui shiranui && (shiranui.MainAI = enemy.Ai as AI_Shiranui) == null) return false;
            int previousHp = enemy.Info.Hp;
            replay = buff;
            try
            {
                // Only this passive sees the threshold. The HP setter would also replay
                // unrelated damage reactions, last-hit rewards and other HP listeners.
                enemy.Info.Hp = change.Amount;
                callback.HPChange(enemy, false);
            }
            finally
            {
                replay = null;
                if (!enemy.IsDead) enemy.Info.Hp = previousHp;
            }
            return true;
        }

        [HarmonyPatch]
        private static class ClownBombs
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(P_BombClown_0), "PhaseBombAdd");
                yield return AccessTools.Method(typeof(P_BombClown_0), "PhaseBombAdd2");
            }

            private static bool Prefix(P_BombClown_0 __instance, MethodBase __originalMethod, ref IEnumerator __result)
            {
                var session = EnemyCombatSession.Current;
                if (session == null) return true;
                if (session.IsHost)
                {
                    var step = __originalMethod.Name == nameof(P_BombClown_0.PhaseBombAdd) ? Step.ClownBomb : Step.ClownSecondBomb;
                    session.Report(__instance.BChar, new EnemyChange { Kind = EnemyChangeKind.BossTransition,
                        Key = __instance.BuffData.Key, BossStep = step });
                    return true;
                }
                if (session.Applying) return true;
                __result = Enumerable.Empty<object>().GetEnumerator();
                return false;
            }
        }

        [HarmonyPatch(typeof(P_FanaticBoss), "TurnEnd")]
        private static class FanaticTurn
        {
            private static void Prefix(P_FanaticBoss __instance, out bool __state)
            {
                __state = __instance.Phase2;
                // Run the native end-of-turn reset of the local team's draw/mana flags.
                if (EnemyCombatSession.Current?.IsHost == false) __instance.Phase2 = true;
            }

            private static void Finalizer(P_FanaticBoss __instance, bool __state)
            {
                var session = EnemyCombatSession.Current;
                if (session == null) return;
                if (!session.IsHost) __instance.Phase2 = __state;
                else if (!__state && __instance.Phase2)
                    session.Report(__instance.BChar, new EnemyChange { Kind = EnemyChangeKind.BossTransition,
                        Key = __instance.BuffData.Key, BossStep = Step.FanaticSecondPhase });
            }
        }

        [HarmonyPatch(typeof(P_ProgramMaster_2nd), "Heal")]
        private static class ProgramRecovery
        {
            private static readonly AccessTools.FieldRef<P_ProgramMaster_2nd, bool> Recovered =
                AccessTools.FieldRefAccess<P_ProgramMaster_2nd, bool>("flag");
            private static readonly AccessTools.FieldRef<P_ProgramMaster_2nd, bool> Recovering =
                AccessTools.FieldRefAccess<P_ProgramMaster_2nd, bool>("flag3");

            private static void Postfix(P_ProgramMaster_2nd __instance, ref IEnumerator __result)
            {
                var session = EnemyCombatSession.Current;
                if (session != null) __result = session.IsHost ? Run(__result, __instance, session) : Enumerable.Empty<object>().GetEnumerator();
            }

            private static IEnumerator Run(IEnumerator native, P_ProgramMaster_2nd passive, EnemyCombatSession session)
            {
                bool started = Recovering(passive);
                bool first = !Recovered(passive);
                try
                {
                    if (!native.MoveNext()) yield break;
                    if (!started && Recovering(passive))
                        session.Report(passive.BChar, new EnemyChange { Kind = EnemyChangeKind.BossTransition, Key = passive.BuffData.Key,
                            BossStep = first ? Step.ProgramFirstRecovery : Step.ProgramRecovery });
                    do { yield return native.Current; } while (native.MoveNext());
                }
                finally { (native as System.IDisposable)?.Dispose(); }
            }
        }
    }
}
