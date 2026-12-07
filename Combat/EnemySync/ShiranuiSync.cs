using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using Step = MultiplayerDeck.Network.Messages.BossTransitionStep;

namespace MultiplayerDeck
{
    [HarmonyPatch(typeof(P_Shiranui), "HPChange")]
    internal static class ShiranuiSync
    {
        private static bool Prefix(P_Shiranui __instance) => BossHealthTransitions.OnHealth(__instance,
            __instance.MainAI?.Phase2 == 0 && __instance.BChar.HP <= 230 ? Step.Threshold : Step.None);

        internal static bool Receive(P_Shiranui passive, EnemyChange change)
        {
            passive.MainAI = ((BattleEnemy)passive.BChar).Ai as AI_Shiranui;
            return passive.MainAI != null && BossHealthTransitions.Replay(passive, change.Amount);
        }
    }
}
