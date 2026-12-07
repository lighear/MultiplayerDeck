using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace MultiplayerDeck
{
    internal static class EnemySpawnPatches
    {
        internal static bool PlayerAction { get; private set; }
        [HarmonyPatch(typeof(SkillExtended_UnCurse), nameof(SkillExtended_UnCurse.SkillUseSingle))]
        private static class UncurseSkill
        {
            private static bool Prefix() => EnemyCombatSession.Current?.BeginUncurse() ?? true;
        }
        private static readonly ConditionalWeakTable<IEnumerator, OwnedRoutine> owned = new ConditionalWeakTable<IEnumerator, OwnedRoutine>();

        [HarmonyPatch]
        private static class ActionOwner
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleSystem), nameof(BattleSystem.HandUseIPFunc));
                yield return AccessTools.Method(typeof(SkillButton), "_Waste");
                yield return AccessTools.Method(typeof(BattleChar), nameof(BattleChar.SkillUseEffect));
                yield return AccessTools.Method(typeof(BattleEnemy), nameof(BattleEnemy.Dead));
            }
            private static void Prefix(object __instance, out bool __state)
            {
                __state = PlayerAction;
                PlayerAction = MultiplayerDeck_Plugin.IsMultiplayer && (!(__instance is BattleChar actor) || actor.Info?.Ally == true);
            }
            private static void Finalizer(bool __state) => PlayerAction = __state;
        }

        // An extension may schedule its action, yield several frames, then ask the game for a summon.
        // Keep ownership with that coroutine, without marking other scripts on the same frame.
        [HarmonyPatch]
        private static class ScheduledAction
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleSystem), nameof(BattleSystem.DelayInput));
                yield return AccessTools.Method(typeof(BattleSystem), nameof(BattleSystem.DelayInputAfter));
                yield return AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.StartCoroutine), new[] { typeof(IEnumerator) });
            }
            private static void Prefix(ref IEnumerator __0)
            {
                if (PlayerAction && __0 != null && !(__0 is OwnedRoutine))
                    __0 = owned.GetValue(__0, routine => new OwnedRoutine(routine, BattleSystem.instance));
            }
        }

        [HarmonyPatch(typeof(MonoBehaviour), nameof(MonoBehaviour.StopCoroutine), new[] { typeof(IEnumerator) })]
        private static class StopScheduledAction
        {
            private static void Prefix(ref IEnumerator __0)
            {
                if (__0 != null && owned.TryGetValue(__0, out var wrapper)) __0 = wrapper;
            }
        }

        private sealed class OwnedRoutine : IEnumerator, IDisposable
        {
            private readonly IEnumerator inner;
            private readonly BattleSystem battle;
            public object Current { get; private set; }
            internal OwnedRoutine(IEnumerator inner, BattleSystem battle) { this.inner = inner; this.battle = battle; }
            public bool MoveNext()
            {
                var previous = PlayerAction;
                PlayerAction = battle != null && battle == BattleSystem.instance && MultiplayerDeck_Plugin.IsMultiplayer;
                try
                {
                    if (!inner.MoveNext()) return false;
                    Current = inner.Current;
                    if (Current is IEnumerator nested && !(nested is OwnedRoutine) && !(nested is CustomYieldInstruction))
                        Current = new OwnedRoutine(nested, battle);
                    return true;
                }
                finally { PlayerAction = previous; }
            }
            public void Reset() => throw new NotSupportedException();
            public void Dispose() => (inner as IDisposable)?.Dispose();
        }

        [HarmonyPatch]
        private static class OpeningTeam
        {
            private static MethodBase TargetMethod() => AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(BattleSystem), "BattleStart"));
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code) => code.MethodReplacer(
                AccessTools.Method(typeof(BattleSystem), nameof(BattleSystem.NewEnemy), new[] { typeof(string) }),
                AccessTools.Method(typeof(OpeningTeam), nameof(Open)));
            private static IEnumerator Open(BattleSystem battle, string queue)
            {
                EnemySpawnSync.OpeningRequest = true;
                try { return battle.NewEnemy(queue); }
                finally { EnemySpawnSync.OpeningRequest = false; }
            }
        }

        [HarmonyPatch]
        private static class SpawnFactory
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var method in AccessTools.GetDeclaredMethods(typeof(BattleSystem)))
                    if (method.Name == nameof(BattleSystem.NewEnemy) || method.Name == nameof(BattleSystem.NewEnemyAutoPos))
                        yield return method;
            }
            private static void Postfix(object[] __args, ref IEnumerator __result)
            {
                var sync = EnemyCombatSession.Current?.Spawns;
                if (sync == null) return;
                __result = sync.Factory(__result, __args);
            }
        }

        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.CreatEnemy))]
        private static class CreateActor
        {
            private static bool Prefix(string EnemyString, Vector3 Pos, bool CustomPos, ref bool Curse, ref BattleEnemy __result,
                out EnemySpawnSync.Creation __state)
            {
                __state = null;
                var sync = EnemyCombatSession.Current?.Spawns;
                if (sync == null) return true;
                bool create = sync.Begin(EnemyString, Pos, CustomPos, Curse, ref __result, out __state);
                if (!MultiplayerDeck_Plugin.IsLobbyOwner) Curse = false;
                return create;
            }
            private static void Finalizer(EnemySpawnSync.Creation __state, BattleEnemy __result) => EnemySpawnSync.End(__state, __result);
        }

        // Native init installs starting passives before IP_EnemyAwake. Buff commands
        // emitted by these passives must already carry the summon identity.
        [HarmonyPatch(typeof(BattleEnemy), nameof(BattleEnemy.init))]
        private static class ActorIdentity
        {
            private static void Prefix(BattleEnemy __instance) => EnemySpawnSync.BindCreating(__instance);
            private static void Postfix(BattleEnemy __instance) => EnemySpawnSync.AttachCurse(__instance);
        }
    }
}
