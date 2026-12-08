using System.Collections;
using System.Linq;
using GameDataEditor;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private bool playtest, practiceStarted, verifyBuffs;
        private static readonly bool verifyCurses = System.Environment.GetCommandLineArgs().Contains("-deck-verify-curses");

        private IEnumerator StartPracticeWhenReady()
        {
            while (TogetherManager.players.Count < 2 || SaveManager.NowData == null) yield return null;
            yield return new WaitForSecondsRealtime(verifySession && !MultiplayerDeck_Plugin.IsLobbyOwner ? 48f : 3f);
            BeginPractice();
        }

        private void BeginPractice()
        {
            if (!playtest || practiceStarted || BattleSystem.instance != null) return;
            practiceStarted = true;
            windowShow = false;
            PlayData.init();
            if (verifyCurses) ChronoArkMod.ModEditor.ModEditorV2.TestBattleQueue = "EQ_4_1";
            SceneManager.LoadScene("Battle");
            if (verifySession) StartCoroutine(CheckPracticeSession());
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
            if (verifyCurses)
            {
                yield return VerifyCursesAndSacrifice(battle, enemy, source);
                yield break;
            }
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
            bool combined = BattleSyncManager.Instance.battleStartDeckManager.Combined;
            yield return new WaitForSecondsRealtime(2f);
            if (MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                // Exercise the game's actual expiry callback without advancing either player's timeline.
                Debug.Log("[Practice] Before expiry: remaining=" + buff.StackInfo[0].RemainTime + ", icon=" + (buff.BuffIcon != null && buff.BuffIcon.activeInHierarchy));
                int turns = buff.StackInfo[0].RemainTime;
                for (int turn = 0; turn < turns && turn < 10 && buff.StackNum > 0; turn++) buff.TurnUpdate();
                Debug.Log("[Practice] After expiry: stacks=" + buff.StackNum + ", cards=" + CountConstrict(battle) + ", original=" + before);
            }
            while (combined && CountConstrict(battle) == before)
            {
                if (Time.realtimeSinceStartup > limit) { Debug.LogError("[Practice] Expiry or deck sync timed out"); yield break; }
                yield return null;
            }
            if (!MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                yield return new WaitForSecondsRealtime(1f);
                if (!enemy.BuffFind(key, false)) { Debug.LogError("[Practice] Peer lost Disarm on host expiry"); yield break; }
                Debug.Log("[Practice] PASS independent expiry");
                int remaining = buff.StackInfo[0].RemainTime;
                for (int i = 0; i < remaining; i++) buff.TurnUpdate();
            }
            yield return new WaitForSecondsRealtime(1f);
            int expected = combined || !MultiplayerDeck_Plugin.IsLobbyOwner ? 1 : 0;
            if (CountConstrict(battle) == before + expected) Debug.Log($"[Practice] PASS Disarm expiry: added {expected} Constrict, combined={combined}");
            else { Debug.LogError("[Practice] Unexpected Constrict count " + CountConstrict(battle)); yield break; }
            yield return VerifyStackAndHealth(enemy, source);
            yield return VerifyDispel(enemy);
            yield return VerifyContagion(enemy, source);
            if (combined) yield return VerifySharedPiles(battle, source);
        }

        // Choose different candidate enemies and curse types on the two isolated installations.
        [HarmonyLib.HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.CreatEnemy))]
        private static class PracticeCurseRoll
        {
            private static int slot;
            [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.First)]
            private static void Prefix(BattleSystem __instance, ref bool Curse, out string[] __state)
            {
                __state = null;
                if (!verifyCurses || !EnemySpawnSync.InOpening) return;
                bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
                Curse = slot++ == (host ? 1 : 2);
                if (!Curse) return;
                __state = __instance.CursedBuff.ToArray();
                __instance.CursedBuff.Clear();
                __instance.CursedBuff.Add(host ? GDEItemKeys.Buff_B_CursedMob_0 : GDEItemKeys.Buff_B_CursedMob_1);
                Debug.Log("[Practice] Forced local curse slot=" + slot + " key=" + __instance.CursedBuff[0]);
            }
            private static void Finalizer(BattleSystem __instance, string[] __state)
            {
                if (__state == null) return;
                __instance.CursedBuff.Clear();
                __instance.CursedBuff.AddRange(__state);
            }
        }

        private IEnumerator VerifyCursesAndSacrifice(BattleSystem battle, BattleChar enemy, BattleChar source)
        {
            bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
            var roster = EnemyRoster.For(battle);
            var cursed = battle.EnemyList.Where(e => e.Buffs.OfType<B_CursedMob>().Any()).ToList();
            foreach (var actor in battle.EnemyList)
            {
                roster.TryIdentify(actor, out string id);
                Debug.Log($"[Practice] {id} curse={actor.Buffs.OfType<B_CursedMob>().FirstOrDefault()?.BuffData.Key} max={actor.GetStat.maxhp} actions={actor.Info.PlusActCount.Count}");
            }
            if (cursed.Count != 1 || !cursed[0].BuffFind(GDEItemKeys.Buff_B_CursedMob_0) || cursed[0].Info.PlusActCount.Count < 2)
            { Debug.LogError("[Practice] Wrong curse placement or actions"); yield break; }
            int actions = cursed[0].Info.PlusActCount.Count;
            yield return new WaitForSecondsRealtime(2);
            if (!host)
            {
                PartyInventory.InvenM.AddNewItem(ItemBase.GetItem(GDEItemKeys.Item_Scroll_Scroll_Uncurse));
                var skill = Skill.TempSkill(GDEItemKeys.Skill_S_UnCurse, battle.AllyTeam.LucyChar, battle.AllyTeam);
                skill.AllExtendeds.OfType<SkillExtended_UnCurse>().First().SkillUseSingle(skill, new System.Collections.Generic.List<BattleChar>());
            }
            yield return new WaitForSecondsRealtime(3);
            if (cursed[0].BuffFind(GDEItemKeys.Buff_B_CursedMob_0) || cursed[0].Info.PlusActCount.Count != actions - 2)
            { Debug.LogError("[Practice] Uncurse removed incorrect actions"); yield break; }
            Debug.Log("[Practice] PASS client uncurse removed exactly two actions");
            if (host) battle.CreatEnemy(enemy.Info.KeyData, Vector3.right, true, true);
            yield return new WaitForSecondsRealtime(3);
            var summon = battle.EnemyList.Single(e => e.Buffs.OfType<B_CursedMob>().Any(b => !b.DestroyBuff));
            var effect = summon.Buffs.OfType<B_CursedMob>().Single(b => !b.DestroyBuff);
            var rewards = effect.Itemviews.ToArray();
            roster.TryIdentify(summon, out string summonId);
            Debug.Log($"[Practice] cursed summon {summonId} key={effect.BuffData.Key} max={summon.GetStat.maxhp}");
            if (!host) summon.HP = 0;
            yield return new WaitForSecondsRealtime(3);
            if (!summon.IsDead || rewards.Length == 0 || rewards.Any(item => battle.Reward.Count(r => ReferenceEquals(r, item)) != 1))
            { Debug.LogError("[Practice] Cursed summon death reward count mismatch"); yield break; }
            Debug.Log("[Practice] PASS one native reward per cursed death");
            string key = GDEItemKeys.Buff_B_ShadowPriest_4_T;
            if (!host) enemy.BuffAdd(key, source, false, 999, false, 4);
            yield return new WaitForSecondsRealtime(3);
            var mark = enemy.BuffReturn(key, false) as B_ShadowPriest_4_T;
            if (mark == null) { Debug.LogError("[Practice] Missing sacrifice mark"); yield break; }
            mark.Hit(null, 0, false);
            mark.Hit(null, 1, false);
            yield return new WaitForSecondsRealtime(3);
            mark.Hit(null, 1, false);
            yield return new WaitForSecondsRealtime(2);
            int count = enemy.BuffReturn(GDEItemKeys.Buff_B_ShadowPriest_1_T, false)?.StackNum ?? 0;
            int left = (int)HarmonyLib.AccessTools.Field(typeof(B_ShadowPriest_4_T), "Num").GetValue(mark);
            if (left != 0 || count > 2) Debug.LogError("[Practice] Sacrifice consumed incorrect charges");
            else Debug.Log($"[Practice] PASS shared sacrifice remaining={left} erosion={count}");
            yield return new WaitForSecondsRealtime(2);
            if (host)
            {
                mark.SelfDestroy();
                enemy.BuffReturn(GDEItemKeys.Buff_B_ShadowPriest_1_T, false)?.SelfDestroy();
            }
            yield return new WaitForSecondsRealtime(2);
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

        private IEnumerator VerifyDispel(BattleChar enemy)
        {
            bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
            string key = GDEItemKeys.Buff_B_Joey_T_2;
            // Both AI simulations attempt the same cast. Only the host decides the result.
            enemy.BuffAdd(key, enemy, false, 999, false, 1, true);
            if (host) enemy.BuffAdd(key, enemy, false, 999, false, 4, true);
            yield return new WaitForSecondsRealtime(2);
            var poison = enemy.BuffReturn(key, false);
            if (poison?.StackNum != 2) { Debug.LogError("[Practice] Enemy cast duplicated or missing"); yield break; }
            if (host) poison.TurnUpdate();
            yield return new WaitForSecondsRealtime(1);
            if (poison.StackNum != (host ? 1 : 2)) { Debug.LogError("[Practice] Enemy buff timers coupled"); yield break; }
            if (host) enemy.BuffRemove(key, true);
            yield return new WaitForSecondsRealtime(2);
            if (enemy.BuffFind(key, false)) Debug.LogError("[Practice] Dispel missed a divergent layer");
            else Debug.Log("[Practice] PASS enemy cast, divergent timers and full dispel");
        }

        private IEnumerator VerifyContagion(BattleChar enemy, BattleChar source)
        {
            var battle = BattleSystem.instance;
            bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
            string key = GDEItemKeys.Buff_B_ShadowPriest_1_T;
            int missing = 3 - battle.EnemyTeam.AliveChars.Count;
            for (int i = 0; i < missing; i++)
                yield return battle.NewEnemy(enemy.Info.KeyData, enemy.transform.position + Vector3.right * (i + 1));
            // Leave time for both clients' native spawn coroutines to finish.
            yield return new WaitForSecondsRealtime(2);
            string mark = GDEItemKeys.Buff_B_SilverStein_13_T;
            string skillKey = GDEItemKeys.Skill_S_SilverStein_13;
            var team = battle.AllyTeam;
            int handBefore = team.Skills.Count(s => BattleSyncManager.GetSkillKey(s) == skillKey);
            if (host)
            {
                team.Skills_UsedDeck.Add(Skill.TempSkill(skillKey, source, team));
                enemy.BuffAdd(mark, source, false, 999, false, 4, true);
            }
            while (!enemy.BuffFind(mark, false)) yield return null;
            if (!host)
            {
                // Refresh the host's mark before the host strikes the killing blow.
                enemy.BuffAdd(mark, source, false, 999, false, 4, true);
                source.BuffAdd(key, source, false, 999, false, 4, true);
                enemy.BuffAdd(key, source, false, 999, false, 4, true);
                enemy.BuffAdd(key, source, false, 999, false, 4, true);
            }
            float limit = Time.realtimeSinceStartup + 24;
            while ((enemy.BuffReturn(key, false)?.StackNum ?? 0) != 2)
            {
                if (Time.realtimeSinceStartup >= limit) { Debug.LogError("[Practice] Missing two infection stacks"); yield break; }
                yield return null;
            }
            if (host)
            {
                if (source.BuffFind(key, false)) { Debug.LogError("[Practice] Ally buff crossed network"); yield break; }
                yield return new WaitForSecondsRealtime(1);
                enemy.HP = 0;
            }
            yield return new WaitForSecondsRealtime(4);
            var alive = battle.EnemyTeam.AliveChars;
            string targets = string.Join(", ", alive.Select(c =>
            {
                EnemyRoster.For(battle).TryIdentify(c, out string id);
                return id + "=" + (c.BuffReturn(key, false)?.StackNum ?? 0);
            }));
            if (!enemy.IsDead || alive.Sum(c => c.BuffReturn(key, false)?.StackNum ?? 0) != 2)
                Debug.LogError("[Practice] Incorrect infection transfer " + targets);
            else Debug.Log("[Practice] PASS infection transfer " + targets);
            float drawDeadline = Time.realtimeSinceStartup + 12;
            while (!host && team.Skills.Count(s => BattleSyncManager.GetSkillKey(s) == skillKey) == handBefore &&
                Time.realtimeSinceStartup < drawDeadline) yield return null;
            int gained = team.Skills.Count(s => BattleSyncManager.GetSkillKey(s) == skillKey) - handBefore;
            if (gained != (host ? 0 : 1) || team.Skills_UsedDeck.Any(s => BattleSyncManager.GetSkillKey(s) == skillKey))
                Debug.LogError("[Practice] Incorrect target mark draw: gained=" + gained);
            else Debug.Log("[Practice] PASS target mark draw: gained=" + gained);
        }

        private static int CountConstrict(BattleSystem battle) =>
            battle.AllyTeam.Skills_Deck.Count(s => BattleSyncManager.GetSkillKey(s) == GDEItemKeys.Skill_S_Queen_1);

        private static bool dropDraw, repeatDraw;
        private static bool? readyToDiscard;

        public sealed class PracticeDiscardReady : NetworkMessage
        {
            public override void Serialize(System.IO.BinaryWriter w) { }
            public override void Deserialize(System.IO.BinaryReader r) { }
            public override void Handle(RemotePlayer sender)
            {
                if (readyToDiscard.HasValue) readyToDiscard = true;
            }
        }
        [HarmonyLib.HarmonyPatch(typeof(Network.Messages.SharedDrawResultMessage), "Handle")]
        private static class MissDrawResult
        {
            private static bool Prefix(SharedDrawResultMessage __instance, RemotePlayer sender)
            {
                if (repeatDraw && !dropDraw)
                {
                    repeatDraw = false;
                    BattleSyncManager.Instance.ReceiveDrawResult(sender, __instance);
                    Debug.Log("[Practice] Replayed draw result");
                }
                if (!dropDraw) return true;
                dropDraw = false;
                Debug.Log("[Practice] Dropped one draw result");
                return false;
            }
        }

        private IEnumerator VerifySharedPiles(BattleSystem battle, BattleChar source)
        {
            var team = battle.AllyTeam;
            bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
            readyToDiscard = false;
            string key = "S_Hein_1";
            if (host)
            {
                team.Skills_Deck.Clear();
                team.Skills_UsedDeck.Clear();
                team.Skills_Deck.Add(Skill.TempSkill(key, source, team));
                for (int i = 0; i < 2; i++) team.Skills_UsedDeck.Add(Skill.TempSkill(key, source, team));
            }
            float limit = Time.realtimeSinceStartup + 24;
            while (team.Skills_Deck.Count != 1 || team.Skills_UsedDeck.Count != 2)
            {
                if (Time.realtimeSinceStartup > limit) { Debug.LogError("[Practice] Fixture piles missing"); yield break; }
                yield return null;
            }
            int hand = team.Skills.Count;
            if (!host) { dropDraw = repeatDraw = true; team.Draw(1); }
            while (Time.realtimeSinceStartup < limit &&
                (team.Skills_Deck.Count + team.Skills_UsedDeck.Count != 2 || (!host && team.Skills.Count == hand))) yield return null;
            if (team.Skills_Deck.Count + team.Skills_UsedDeck.Count != 2 || team.Skills.Count != hand + (host ? 0 : 1))
            { Debug.LogError($"[Practice] Unexpected piles after draw: draw={team.Skills_Deck.Count}, discard={team.Skills_UsedDeck.Count}, hand={team.Skills.Count}, initial hand={hand}"); yield break; }
            if (!host) MessageDispatcher.Send(new PracticeDiscardReady());
            while (readyToDiscard != true && Time.realtimeSinceStartup < limit) yield return null;
            if (readyToDiscard != true) { Debug.LogError("[Practice] Discard barrier timed out"); yield break; }
            readyToDiscard = null;
            if (host) MessageDispatcher.Send(new PracticeDiscardReady());
            team.Skills_UsedDeck.Add(Skill.TempSkill(host ? "S_Hein_1" : "S_Joey_1", source, team));
            while (team.Skills_Deck.Count + team.Skills_UsedDeck.Count != 4 && Time.realtimeSinceStartup < limit) yield return null;
            if (team.Skills_Deck.Count + team.Skills_UsedDeck.Count != 4) { Debug.LogError($"[Practice] Concurrent discards lost: draw={team.Skills_Deck.Count}, discard={team.Skills_UsedDeck.Count}"); yield break; }
            int callbacks = 0;
            if (!host)
            {
                yield return new WaitForSecondsRealtime(1);
                team.Draw(3, card => { if (card != null && team.LastDraw == card) callbacks++; });
            }
            limit = Time.realtimeSinceStartup + 20;
            while ((team.Skills_Deck.Count + team.Skills_UsedDeck.Count != 1 || (!host && callbacks < 3)) &&
                Time.realtimeSinceStartup < limit) yield return null;
            if (team.Skills_Deck.Count + team.Skills_UsedDeck.Count != 1 || team.Skills.Count != hand + (host ? 0 : 4) || (!host && callbacks != 3))
                Debug.LogError("[Practice] Shared reshuffle lost cards");
            else Debug.Log("[Practice] PASS repeated draw result, concurrent discards and shared reshuffle");
        }
    }
}
