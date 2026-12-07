using GameDataEditor;
using I2.Loc;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using Step = MultiplayerDeck.Network.Messages.BossTransitionStep;

namespace MultiplayerDeck
{
    internal static class JudasSync
    {
        internal static void Receive(P_FanaticBoss fanatic)
        {
            var target = fanatic.BChar;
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
    }
}
