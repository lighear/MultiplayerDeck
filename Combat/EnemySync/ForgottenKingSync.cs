using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using Step = MultiplayerDeck.Network.Messages.BossTransitionStep;

namespace MultiplayerDeck
{
    [HarmonyPatch(typeof(P_King), "HPChange")]
    internal static class ForgottenKingSync
    {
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

        internal static int Phase(BattleChar enemy) =>
            enemy.Info.KeyData == GDEItemKeys.Enemy_S4_King_0 && enemy is BattleEnemy king && king.Ai is Ai_King ai ? ai.Phase : 0;

        private static Step Trigger(P_King king, int hp)
        {
            if (king.MainAI?.Phase == 1 && hp <= 450 && !king.BChar.BuffFind(GDEItemKeys.Buff_B_S4_King_P1_Half, false))
                return Step.Threshold;
            if (king.MainAI?.Phase == 2 && hp <= 0)
            {
                if (!king.LastAttkacted && !king.BChar.BuffFind(GDEItemKeys.Buff_B_S4_King_Last, false)) return Step.KingLast;
                if (king.LastAttkacted && !king.EndEnable) return Step.KingEnding;
            }
            return Step.None;
        }

        private static bool Prefix(P_King __instance) => BossHealthTransitions.OnHealth(__instance,
            Trigger(__instance, __instance.BChar.HP));

        internal static bool Receive(P_King king, EnemyChange change)
        {
            var enemy = (BattleEnemy)king.BChar;
            var step = change.BossStep;
            king.MainAI = enemy.Ai as Ai_King;
            if (king.MainAI == null) return false;
            if (step == Step.KingLast || step == Step.KingEnding)
            {
                king.MainAI.Phase = 2;
                king.LastAttkacted = step == Step.KingEnding;
            }
            return BossHealthTransitions.Replay(king, change.Amount);
        }
    }
}
