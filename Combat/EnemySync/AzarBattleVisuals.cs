using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DarkTonic.MasterAudio;
using GameDataEditor;
using HarmonyLib;
using UnityEngine;
using Mode = AddressableLoadManager.ManageType;

namespace MultiplayerDeck
{
    internal static class AzarBattleVisuals
    {
        private static bool Active => MultiplayerDeck_Plugin.IsMultiplayer &&
            BattleSystem.instance?.MainQueueData?.Key == GDEItemKeys.EnemyQueue_LBossFirst_Queue;

        internal static bool Suppress(string key) => Active && key != null &&
            (key.StartsWith("S_LBossFirst_", StringComparison.OrdinalIgnoreCase) ||
             key == GDEItemKeys.Skill_S_ProgramMaster_LucyAttack_2) &&
            key != GDEItemKeys.Skill_S_LBossFirst_CutDown && key != GDEItemKeys.Skill_S_LBossFirst_Cut_Plushit;

        // Let vanilla capture the hand, cut cards in order and stop at Deflect.
        // This flag selects its short prefab and bypasses the first-use eleven-second delay.
        [HarmonyPatch(typeof(S_LBossFirst_Down), nameof(S_LBossFirst_Down.ParticleOut_Before))]
        private static class ShortWave
        {
            private static void Prefix()
            {
                var boss = BattleEvent_LBFirst.MainP;
                if (!Active || boss == null || boss.UsedPhase2Attack) return;
                boss.UsedPhase2Attack = true;
                if (!SaveManager.NowData.GameOptions.ChangeLastBossBGM)
                    MasterAudio.PlaySound("Azar_Boss_Theme_Phase2_(Intro)");
            }
        }

        private static readonly MethodInfo instantiate = AccessTools.Method(typeof(AddressableLoadManager),
            nameof(AddressableLoadManager.Instantiate), new[] { typeof(string), typeof(Mode) });

        [HarmonyPatch(typeof(BattleChar), nameof(BattleChar.ParticleOutEnd))]
        private static class SkillEffect
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                foreach (var op in instructions)
                {
                    if (op.Calls(instantiate))
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_1).MoveLabelsFrom(op);
                        op.operand = AccessTools.Method(typeof(SkillEffect), nameof(Create));
                    }
                    yield return op;
                }
            }

            private static GameObject Create(string path, Mode mode, Skill skill)
            {
                if (!Suppress(skill.MySkill.KeyID)) return AddressableLoadManager.Instantiate(path, mode);
                var template = AddressableLoadManager.LoadManagedAsset<GameObject>(path, mode)
                    .WaitForCompletion()?.GetComponent<SkillParticle>();
                if (template == null) return null; // ParticleOutEnd retries with the native impact prefab.
                var effect = SilentEffect();
                // The original hit schedule determines hit count, last-hit passives and all-target grouping.
                effect.HitTime = new float[template.HitTime?.Length ?? 0];
                for (int i = 0; i < effect.HitTime.Length; i++)
                    effect.HitTime[i] = i * 2 * Time.fixedDeltaTime;
                effect.Deadtime += effect.HitTime.Length * 2 * Time.fixedDeltaTime;
                effect.AllHit = template.AllHit;
                effect.AllHitForce = template.AllHitForce;
                effect.NonEffect = template.NonEffect;
                effect.NoSlowTimeScale = template.NoSlowTimeScale;
                return effect.gameObject;
            }
        }

        private static SkillParticle SilentEffect()
        {
            var go = new GameObject("Azar hit", typeof(ParticleSystem), typeof(SkillParticle));
            go.GetComponent<ParticleSystemRenderer>().enabled = false;
            var effect = go.GetComponent<SkillParticle>();
            effect.Deadtime = 0.03f;
            return effect;
        }

        [HarmonyPatch]
        private static class PhaseEffect
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(B_LBossFirst_P), nameof(B_LBossFirst_P.Phase2Start)));
                yield return AccessTools.Method(typeof(B_LBossFirst_P), nameof(B_LBossFirst_P.Turn));
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                foreach (var op in instructions)
                {
                    if (op.Calls(instantiate)) op.operand = AccessTools.Method(typeof(PhaseEffect), nameof(Create));
                    yield return op;
                }
            }

            private static GameObject Create(string path, Mode mode)
            {
                if (!Active) return AddressableLoadManager.Instantiate(path, mode);
                if (path.EndsWith("/AzarPhase3Swords.prefab", StringComparison.Ordinal))
                {
                    var swords = new GameObject();
                    UnityEngine.Object.Destroy(swords);
                    return swords;
                }
                var effect = SilentEffect();
                effect.NonEffect = true;
                return effect.gameObject;
            }
        }
    }
}
