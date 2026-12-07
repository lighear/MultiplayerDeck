using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MultiplayerDeck
{
    internal static class AzarPhaseSync
    {
        private const string Barrier = "B_LBossFirst_Phase1EndBarriar";
        private const string LucyCard = "S_LbossFirst_NextPhase_LucyP2";
        private const string ThirdPhase = "B_LBossFirst_Phase3_Main";
        private static readonly ConditionalWeakTable<EnemyCustom, Sprite> phaseSprites = new ConditionalWeakTable<EnemyCustom, Sprite>();

        private static B_LBossFirst_P Passive(BattleChar enemy) =>
            enemy != null && BattleEvent_LBFirst.MainP?.BChar == enemy && enemy.Info?.KeyData == GDEItemKeys.Enemy_LBossFirst
                ? BattleEvent_LBFirst.MainP : null;

        internal static AzarPhaseState Capture(BattleChar enemy)
        {
            var passive = Passive(enemy);
            if (passive == null) return null;
            bool barrier = enemy.BuffFind(Barrier, false);
            // The native scene changes Phase before it installs the wings and refills HP.
            int phase = passive.Phase;
            if (phase == 2 && passive.Wing == null && !barrier && !passive.PhaseEnd) phase = 1;
            return new AzarPhaseState {
                Phase = phase, UpFirst = passive.Phase2Upfirst, Barrier = barrier,
                Released = passive.PhaseEnd, Finisher = phase == 3 && BattleEvent_LBFirst.StopBattle,
                GuardChoices = phase == 3 ? enemy.Buffs.Where(b => !b.DestroyBuff && IsGuardChoice(b.BuffData.Key))
                    .Select(b => b.BuffData.Key).ToArray() : null
            };
        }

        internal static void Apply(BattleChar enemy, AzarPhaseState state, BattleSystem battle)
        {
            var passive = Passive(enemy);
            if (passive == null || enemy.IsDead || state.Phase < 2) return;
            if (passive.Phase == 1)
            {
                battle.StartCoroutine(passive.Phase2Start());
                passive.Talk = 1;
                if (PlayData.TSavedata.NowPlayMode == EPlayMode.StoryMode)
                    ((C_LastBoss)((BattleEnemy)enemy).MyComponent).Phase1AfterDialogue.Activate();
            }
            if (passive.Phase == 2)
            {
                passive.Phase2Upfirst = state.UpFirst;
                if ((state.Barrier || state.Released || state.Phase == 3) && !passive.PhaseEnd && !enemy.BuffFind(Barrier, false))
                {
                    if (passive.Wing != null) Object.Destroy(passive.Wing);
                    enemy.BuffRemove(GDEItemKeys.Buff_B_LBossFirst_Phase2Change, true);
                    enemy.BuffRemove(GDEItemKeys.Buff_B_LBossFirst_P_Blast, true);
                    enemy.BuffRemove(GDEItemKeys.Buff_B_LBossFirst_P_Blast_buff, true);
                    if (state.Barrier) enemy.BuffAdd(Barrier, enemy);
                }
                if (state.Released || state.Phase == 3)
                {
                    enemy.BuffRemove(Barrier, true);
                    passive.PhaseEnd = true;
                    foreach (var card in battle.AllyTeam.Skills.Where(s => s.MySkill.KeyID == LucyCard).ToArray())
                        card.Except();
                    if (state.Phase == 3) passive.Turn();
                }
            }
            if (passive.Phase == 3 && state.GuardChoices != null)
                foreach (string key in state.GuardChoices)
                    if (IsGuardChoice(key) && !enemy.BuffFind(key, false)) enemy.BuffAdd(key, enemy);
            if (state.Finisher && !BattleEvent_LBFirst.StopBattle && passive.Phase == 3)
            {
                // All guards can die between polls, leaving the client's MainSummon list empty.
                var team = battle.AllyTeam;
                if (!team.Skills.Any(s => s.MySkill.KeyID == GDEItemKeys.Skill_S_LBossFirst_Phase3_LastAttack))
                    team.Add(Skill.TempSkill(GDEItemKeys.Skill_S_LBossFirst_Phase3_LastAttack, team.LucyChar, team), true);
                BattleEvent_LBFirst.StopBattle = true;
                var main = enemy.BuffReturn(ThirdPhase, false);
                if (main != null) main.PlusStat.Vanish = false;
            }
        }

        internal static bool IsGuard(string key) =>
            key == GDEItemKeys.Enemy_LBossFirst_Summons_1 || key == GDEItemKeys.Enemy_LBossFirst_Summons_1_0;

        internal static bool CanSpawn(string key, BattleSystem battle) =>
            !IsGuard(key) || battle.EnemyTeam.AliveChars_Vanish.Any(e => e.BuffFind(ThirdPhase, false));

        internal static void Release(BattleChar boss)
        {
            var passive = Passive(boss);
            if (passive?.Phase != 2 || passive.PhaseEnd || !boss.BuffFind(Barrier, false)) return;
            var battle = BattleSystem.instance;
            var card = Skill.TempSkill(LucyCard, battle.AllyTeam.LucyChar, battle.AllyTeam);
            card.AllExtendeds.OfType<S_LbossFirst_NextPhase_Lucy>().First().SkillUseSingle(card, new List<BattleChar> { boss });
            foreach (var unused in battle.AllyTeam.Skills.Where(s => s.MySkill.KeyID == LucyCard).ToArray())
                unused.Except();
        }

        [HarmonyPatch(typeof(S_LbossFirst_NextPhase_Lucy), "SkillUseSingle")]
        private static class LucyRelease
        {
            private static void Postfix(Skill SkillD, List<BattleChar> Targets)
            {
                var session = EnemyCombatSession.Current;
                if (session?.IsHost == false && SkillD.MySkill.KeyID == LucyCard && Targets.Count > 0 &&
                    Passive(Targets[0])?.PhaseEnd == true)
                    session.Report(Targets[0], new EnemyChange { Kind = EnemyChangeKind.AzarRelease });
            }
        }

        [HarmonyPatch(typeof(B_LBossFirst_P), "HPChange")]
        private static class Health
        {
            private static bool Prefix() => EnemyCombatSession.Current?.IsHost != false;
        }

        [HarmonyPatch(typeof(B_LBossFirst_P), "Turn")]
        private static class ThirdPhaseTurn
        {
            private static bool Prefix() => EnemyCombatSession.Current?.IsHost != false || EnemyCombatSession.Current.Applying;
        }

        [HarmonyPatch(typeof(B_LBossFirst_P), "Turn1")]
        private static class FinisherCard
        {
            private static bool Prefix(B_LBossFirst_P __instance) =>
                __instance.Phase != 3 || EnemyCombatSession.Current?.IsHost != false;
        }

        [HarmonyPatch(typeof(B_LBossFirst_Phase3_Main), "FixedUpdate")]
        private static class LastGuard
        {
            // The host may have spawned another guard this client hasn't received yet.
            private static bool Prefix(B_LBossFirst_Phase3_Main __instance) =>
                EnemyCombatSession.Current?.IsHost != false || BattleEvent_LBFirst.StopBattle ||
                __instance.MainSummon.Count == 0 || __instance.MainSummon.Any(e => !e.IsDead);
        }

        private static bool IsGuardChoice(string key) => key != null && key.EndsWith("_T", StringComparison.Ordinal) &&
            (key.StartsWith("B_LBossFirst_Phase3_Summon_D_", StringComparison.Ordinal) ||
             key.StartsWith("B_LBossFirst_Phase3_Summon_T_", StringComparison.Ordinal));

        [HarmonyPatch(typeof(BattleEnemy), nameof(BattleEnemy.ChangeSprite), typeof(GameObject))]
        private static class PhaseSprite
        {
            private static void Postfix(BattleEnemy __instance, GameObject ob)
            {
                if (MultiplayerDeck_Plugin.IsMultiplayer && __instance.Info.KeyData == GDEItemKeys.Enemy_LBossFirst &&
                    __instance.MyUIObject.custom != null)
                    phaseSprites.Add(__instance.MyUIObject.custom, ob.GetComponent<SpriteRenderer>().sprite);
            }
        }

        [HarmonyPatch(typeof(EnemyCustom), "Start")]
        private static class PhaseSpriteStart
        {
            // ChangeSprite destroys the clone's renderer before Unity runs Start when
            // a phase arrives outside the native coroutine. Keep the rest of Start intact.
            private static Sprite ReadSprite(SpriteRenderer renderer, EnemyCustom model) =>
                renderer == null && phaseSprites.TryGetValue(model, out var sprite) ? sprite : renderer.sprite;

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var getSprite = AccessTools.PropertyGetter(typeof(SpriteRenderer), nameof(SpriteRenderer.sprite));
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(getSprite))
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return CodeInstruction.Call(typeof(PhaseSpriteStart), nameof(ReadSprite));
                    }
                    else yield return instruction;
                }
            }
        }

        [HarmonyPatch]
        private static class GuardChoice
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(B_LBossFirst_Phase3_Main), "DestroySummon1BuffSelect");
                yield return AccessTools.Method(typeof(B_LBossFirst_Phase3_Main), "TurnEndBuffSelect");
            }

            private static bool Prefix(ref IEnumerator __result)
            {
                if (EnemyCombatSession.Current?.IsHost != false) return true;
                __result = Enumerable.Empty<object>().GetEnumerator();
                return false;
            }
        }
    }
}
