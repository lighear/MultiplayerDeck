using System.Collections;
using System.Linq;
using GameDataEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private bool playtest, practiceStarted, verifyBuffs;

        private IEnumerator StartPracticeWhenReady()
        {
            while (TogetherManager.players.Count < 2 || SaveManager.NowData == null) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            BeginPractice();
        }

        private void BeginPractice()
        {
            if (!playtest || practiceStarted || BattleSystem.instance != null) return;
            practiceStarted = true;
            windowShow = false;
            PlayData.init();
            SceneManager.LoadScene("Battle");
            if (verifyBuffs) StartCoroutine(CheckPracticeSync());
        }

        private IEnumerator CheckPracticeSync()
        {
            var limit = Time.realtimeSinceStartup + 90f;
            BattleSystem battle;
            while ((battle = BattleSystem.instance) == null || battle.ActWindow == null || !battle.ActWindow.On ||
                battle.EnemyTeam.AliveChars.Count == 0 || !BattleSyncManager.Instance.battleStartDeckManager.deckReceived)
            {
                if (Time.realtimeSinceStartup > limit) { Debug.LogError("[Practice] Battle setup timed out"); yield break; }
                yield return null;
            }
            var enemy = battle.EnemyTeam.AliveChars[0];
            var source = battle.AllyTeam.AliveChars[0];
            string key = GDEItemKeys.Buff_B_Queen_1_T;
            int before = CountConstrict(battle);
            if (!MultiplayerDeck_Plugin.IsLobbyOwner)
                enemy.BuffAdd(key, source, false, 999, false, 2, true);

            Buff buff;
            while ((buff = enemy.BuffReturn(key, false)) == null)
            {
                if (Time.realtimeSinceStartup > limit) { Debug.LogError("[Practice] Missing shared Disarm"); yield break; }
                yield return null;
            }
            Debug.Log("[Practice] Disarm present, stacks=" + buff.StackNum);
            yield return new WaitForSecondsRealtime(2f);
            if (MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                // Exercise the game's actual expiry callback without advancing either player's timeline.
                Debug.Log("[Practice] Before expiry: remaining=" + buff.StackInfo[0].RemainTime + ", icon=" + (buff.BuffIcon != null && buff.BuffIcon.activeInHierarchy));
                int turns = buff.StackInfo[0].RemainTime;
                for (int turn = 0; turn < turns && turn < 10 && buff.StackNum > 0; turn++) buff.TurnUpdate();
                Debug.Log("[Practice] After expiry: stacks=" + buff.StackNum + ", cards=" + CountConstrict(battle) + ", original=" + before);
            }
            while (enemy.BuffFind(key, false) || CountConstrict(battle) == before)
            {
                if (Time.realtimeSinceStartup > limit) { Debug.LogError("[Practice] Expiry or deck sync timed out"); yield break; }
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1f);
            if (CountConstrict(battle) == before + 1) Debug.Log("[Practice] PASS Disarm expiry added exactly one Constrict");
            else { Debug.LogError("[Practice] Unexpected Constrict count " + CountConstrict(battle)); yield break; }
            yield return VerifyStackAndHealth(enemy, source);
        }

        private IEnumerator VerifyStackAndHealth(BattleChar enemy, BattleChar source)
        {
            string key = GDEItemKeys.Buff_B_Hein_T_2;
            bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
            if (!host)
            {
                enemy.BuffAdd(key, source, false, 999, false, -1, true);
                enemy.BuffAdd(key, source, false, 999, false, -1, true);
            }
            for (int expected = 2; expected >= 0; expected--)
            {
                float deadline = Time.realtimeSinceStartup + 12f;
                while ((enemy.BuffReturn(key, false)?.StackNum ?? 0) != expected)
                {
                    if (Time.realtimeSinceStartup >= deadline) { Debug.LogError("[Practice] Missing stack count " + expected); yield break; }
                    yield return null;
                }
                Debug.Log("[Practice] Confirmed stack count " + expected);
                yield return new WaitForSecondsRealtime(2f);
                if (!host && expected > 0) enemy.BuffReturn(key, false).SelfStackDestroy();
            }
            int initialHp = enemy.HP;
            if (!host)
            {
                var guard = enemy.BuffAdd(GDEItemKeys.Buff_B_Hein_8, source, false, 999, false, 1, true);
                enemy.HP = 0;
                guard.SelfDestroy();
            }
            float limit = Time.realtimeSinceStartup + 12f;
            while (enemy.HP != 1 && Time.realtimeSinceStartup < limit) yield return null;
            if (enemy.HP != 1 || enemy.BuffFind(GDEItemKeys.Buff_B_Hein_8, false))
                Debug.LogError("[Practice] Nonlethal hit did not converge");
            else Debug.Log("[Practice] PASS nonlethal hit left one HP with no shared guard");
            yield return new WaitForSecondsRealtime(2f);
            if (host) enemy.HP = initialHp;
        }

        private static int CountConstrict(BattleSystem battle) =>
            battle.AllyTeam.Skills_Deck.Count(s => BattleSyncManager.GetSkillKey(s) == GDEItemKeys.Skill_S_Queen_1);
    }
}
