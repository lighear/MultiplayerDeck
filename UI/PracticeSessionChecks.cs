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
        private static BattleChar painTarget;
        private static readonly System.Collections.Generic.List<string> painText = new System.Collections.Generic.List<string>();
        private static bool retriedPain;

        [HarmonyLib.HarmonyPatch(typeof(EffectView), nameof(EffectView.InputDamage))]
        private static class ObservePainNumber
        {
            private static void Postfix(EffectView __instance, bool Pain, bool ally)
            {
                if (painTarget != null && Pain && !ally && __instance.MyText.font == __instance.PainDamageFont &&
                    Vector3.Distance(__instance.transform.position, painTarget.GetTopPos()) < 0.01f)
                    painText.Add(__instance.MyText.text);
            }
        }

        [HarmonyLib.HarmonyPatch(typeof(Network.Messages.EnemyCombatRequest), "Handle")]
        private static class RetryPainNumber
        {
            private static void Prefix(Network.Messages.EnemyCombatRequest __instance)
            {
                if (!verifySession || retriedPain || __instance.PainCursor <= 0) return;
                __instance.PainCursor = 0;
                retriedPain = true;
                Debug.Log("[SessionCheck] Resending acknowledged pain numbers");
            }
        }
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
            painTarget = enemy;
            painText.Clear();
            retriedPain = false;
            if (host) yield return new WaitForSecondsRealtime(3);
            enemy.BattleUpdate();
            if (!host && (enemy.HP != initialHp || painText.Count != 0))
            { Debug.LogError("[SessionCheck] Peer applied an extra poison tick"); yield break; }
            // Two ticks and a separate HP change in a single snapshot distinguish each number from the net delta.
            if (host)
            {
                enemy.HP -= 2;
                enemy.BattleUpdate();
            }
            int expectedHp = initialHp - 2 * preview - 2;
            limit = Time.realtimeSinceStartup + 10;
            while (enemy.HP != expectedHp && Time.realtimeSinceStartup < limit) yield return null;
            yield return new WaitForSecondsRealtime(2);
            painTarget = null;
            string numbers = string.Join(",", painText);
            if (enemy.HP != expectedHp || numbers != preview + "," + preview || (host && !retriedPain))
            { Debug.LogError($"[SessionCheck] Poison HP={enemy.HP}/{expectedHp} purple numbers={numbers}"); yield break; }
            Debug.Log($"[SessionCheck] PASS HP {initialHp} -> {enemy.HP}, purple numbers {numbers} after retry");
            if (!host)
            {
                int expected = enemy.GetStat.maxhp;
                enemy.Info.OriginStat.maxhp += 17;
                enemy.Info.GetStatUpdate();
                if (enemy.GetStat.maxhp != expected) { Debug.LogError("[SessionCheck] Divergent maximum HP"); yield break; }
                Debug.Log("[SessionCheck] PASS authoritative maximum HP " + expected);
                // Advance only this copy past expiry. The host can still kill the original enemy with its next tick.
                for (int i = 0; i < 6 && poison.StackNum > 0; ++i) poison.TurnUpdate();
                if (enemy.TickDamageReturn().TickDamage != 0)
                { Debug.LogError("[SessionCheck] Peer poison did not expire"); yield break; }
            }
            painTarget = enemy;
            painText.Clear();
            if (host)
            {
                battle.CreatEnemy(enemy.Info.KeyData, Vector3.right, true, false);
                enemy.HP = 1;
                yield return new WaitForSecondsRealtime(3);
                enemy.BattleUpdate();
            }
            limit = Time.realtimeSinceStartup + 10;
            while (!enemy.IsDead && Time.realtimeSinceStartup < limit) yield return null;
            painTarget = null;
            if (!enemy.IsDead || !painText.SequenceEqual(new[] { preview.ToString() }) ||
                !battle.EnemyList.Any(e => e != enemy && !e.IsDead && e.Info.KeyData == enemy.Info.KeyData))
            { Debug.LogError("[SessionCheck] Killing poison number or surviving namesake mismatch"); yield break; }
            Debug.Log($"[SessionCheck] PASS killing tick displayed {preview} at 1 HP, namesake alive");
            if (!host)
            {
                yield return new WaitForSecondsRealtime(3);
                // Feed the vanilla win check the post-resistance state (Phoenix can survive Dead()).
                foreach (var ally in battle.AllyList) ally.IsDead = true;
                Debug.Log("[SessionCheck] Vanilla party wipe check: " + battle.AllyClear);
                battle.WinCheck();
            }
        }
    }
}
