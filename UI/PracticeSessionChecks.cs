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
            if (verifyCurses) PlayData.BattleCurse = true;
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
            var layer = poison.StackInfo.Single();
            var casterStat = layer.UseState.GetStat;
            float attack = casterStat.atk;
            try
            {
                casterStat.atk += host ? 200 : 400;
                int actual = poison.Tick(), view = poison.DotDMGView();
                string description = Buff.BuffDes(poison);
                string expected = string.Format(I2.Loc.ScriptLocalization.UI_Battle_Buff.TickDamage, tick);
                if (actual != tick || view != tick || !description.Contains(expected))
                {
                    Debug.LogError($"[SessionCheck] Poison expected={tick} actual={actual} view={view} tooltip={description} expected line={expected}");
                    yield break;
                }
            }
            finally { casterStat.atk = attack; }
            int preview = enemy.TickDamageReturn().TickDamage;
            int automatic = SharedPoisonTiming.PeriodicDamage(enemy).TickDamage;
            if (tick <= 0 || automatic != preview - (host ? 0 : tick))
            {
                Debug.LogError("[SessionCheck] Incorrect poison preview/tick " + preview + "/" + automatic);
                yield break;
            }
            Debug.Log("[SessionCheck] PASS poison preview/tick " + preview + "/" + automatic);
            int initialHp = enemy.HP;
            if (host) yield return new WaitForSecondsRealtime(3);
            enemy.TickUpdate(SharedPoisonTiming.PeriodicDamage(enemy));
            if (!host && enemy.HP != initialHp)
            { Debug.LogError("[SessionCheck] Peer applied an extra poison tick"); yield break; }
            limit = Time.realtimeSinceStartup + 10;
            while (enemy.HP != initialHp - preview && Time.realtimeSinceStartup < limit) yield return null;
            if (enemy.HP != initialHp - preview)
            { Debug.LogError("[SessionCheck] Poison HP did not converge"); yield break; }
            Debug.Log($"[SessionCheck] PASS one poison tick HP {initialHp} -> {enemy.HP}");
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
