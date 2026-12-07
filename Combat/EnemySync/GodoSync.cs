using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using Step = MultiplayerDeck.Network.Messages.BossTransitionStep;

namespace MultiplayerDeck
{
    [HarmonyPatch(typeof(P_Gunman), "HPChange")]
    internal static class GodoSync
    {
        private static bool Prefix(P_Gunman __instance) => BossHealthTransitions.OnHealth(__instance,
            __instance.MainAI?.Phase == 1 && __instance.BChar.HP <= 225 ? Step.Threshold : Step.None);

        internal static bool Receive(P_Gunman passive, EnemyChange change)
        {
            passive.MainAI = ((BattleEnemy)passive.BChar).Ai as AI_Gunman;
            return passive.MainAI != null && BossHealthTransitions.Replay(passive, change.Amount);
        }
    }
}
