using System.Collections;
using System.Linq;
using GameDataEditor;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private static bool verifySession;
        private static int initialMistSlots;
        private static bool preparedPractice;
        private static readonly System.Collections.Generic.HashSet<Network.Messages.OpeningDeckPhase> dropped =
            new System.Collections.Generic.HashSet<Network.Messages.OpeningDeckPhase>();

        [HarmonyLib.HarmonyPatch(typeof(Network.Messages.BattleStartDeckMessage), "Handle")]
        private static class DropFirstOpeningPacket
        {
            private static bool Prefix(Network.Messages.BattleStartDeckMessage __instance)
            {
                if (!verifySession || MultiplayerDeck_Plugin.IsLobbyOwner ||
                    (__instance.Phase != Network.Messages.OpeningDeckPhase.Prepare && __instance.Phase != Network.Messages.OpeningDeckPhase.Release)) return true;
                if (!dropped.Add(__instance.Phase)) return true;
                Debug.Log("[SessionCheck] Dropping first " + __instance.Phase);
                return false;
            }
        }

        internal static void PreparePracticeMist()
        {
            if (!verifySession || preparedPractice) return;
            preparedPractice = true;
            initialMistSlots = PlayData.TSavedata.ArkPassivePlus;
            var mist = PlayData.TSavedata.bMist = new BloodyMist();
            if (MultiplayerDeck_Plugin.IsLobbyOwner) mist.IncreaseLevel();
        }

        private IEnumerator CheckPracticeSession()
        {
            bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
            var limit = Time.realtimeSinceStartup + 105f;
            while (BattleSystem.instance?.ActWindow?.On != true ||
                !BattleSyncManager.Instance.battleStartDeckManager.deckReceived ||
                BattleSystem.instance.EnemyTeam.AliveChars.Count == 0)
            {
                if (Time.realtimeSinceStartup > limit) { Debug.LogError("[SessionCheck] Opening deck timeout"); yield break; }
                yield return null;
            }
            var mist = PlayData.TSavedata.bMist;
            if (mist?.Level != 1 || mist.RuleChange.EnemyPerStat.MaxHP != 25 ||
                PlayData.TSavedata.ArkPassivePlus != initialMistSlots + 1)
            {
                Debug.LogError("[SessionCheck] Blood mist tier=" + mist?.Level + ", HP bonus=" + mist?.RuleChange.EnemyPerStat.MaxHP +
                    ", passive slots=" + PlayData.TSavedata.ArkPassivePlus + ", initial=" + initialMistSlots);
                yield break;
            }
            Debug.Log("[SessionCheck] PASS blood mist tier, +25% enemy HP and one passive slot");
            var battle = BattleSystem.instance;
            var enemy = battle.EnemyTeam.AliveChars.First();
            Debug.Log("[SessionCheck] Opening deck ready " + BattleSyncManager.Instance.battleStartDeckManager.BattleId);
            if (!host)
            {
                VoteManager.Instance.Vote(VoteManager.VoteTheme.TurnEnd);
                yield return new WaitForSecondsRealtime(9);
                battle.ActWindow.On = true;
                if (battle.ActWindow.On) { Debug.LogError("[SessionCheck] Hand unlocked during vote"); yield break; }
                VoteManager.Instance.Vote(VoteManager.VoteTheme.TurnEnd, true);
                if (!battle.ActWindow.On) { Debug.LogError("[SessionCheck] Failed to unlock after withdrawal"); yield break; }
                Debug.Log("[SessionCheck] PASS voted hand lock and withdrawal");
                enemy.BuffAdd(GDEItemKeys.Buff_B_Joey_T_2, battle.AllyTeam.AliveChars[0], false, 999, false, 5, true);
            }
            Buff poison;
            limit = Time.realtimeSinceStartup + 25;
            while ((poison = enemy.BuffReturn(GDEItemKeys.Buff_B_Joey_T_2, false)) == null)
            {
                if (Time.realtimeSinceStartup > limit) { Debug.LogError("[SessionCheck] Missing poison"); yield break; }
                yield return null;
            }
            int tick = poison.Tick();
            int preview = enemy.TickDamageReturn().TickDamage;
            int automatic = SharedPoisonTiming.PeriodicDamage(enemy).TickDamage;
            if (tick <= 0 || automatic != preview - (host ? 0 : tick))
            {
                Debug.LogError("[SessionCheck] Incorrect poison preview/tick " + preview + "/" + automatic);
                yield break;
            }
            Debug.Log("[SessionCheck] PASS poison preview/tick " + preview + "/" + automatic);
            if (!host)
            {
                int expected = enemy.GetStat.maxhp;
                enemy.Info.OriginStat.maxhp += 17;
                enemy.Info.GetStatUpdate();
                if (enemy.GetStat.maxhp != expected) { Debug.LogError("[SessionCheck] Divergent maximum HP"); yield break; }
                Debug.Log("[SessionCheck] PASS authoritative maximum HP " + expected);
                yield return new WaitForSecondsRealtime(3);
                // Feed the vanilla win check the post-resistance state (Phoenix can survive Dead()).
                foreach (var ally in battle.AllyList) ally.IsDead = true;
                Debug.Log("[SessionCheck] Vanilla party wipe check: " + battle.AllyClear);
                battle.WinCheck();
            }
        }
    }
}
