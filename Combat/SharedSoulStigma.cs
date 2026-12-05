using System.Collections;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    // Keep the accepted layer after local expiry so another team's still-live mark
    // can finish. A refresh replaces the layer; a dispel invalidates it everywhere.
    internal sealed class SharedSoulStigma
    {
        private const string Key = "B_ShadowPriest_7_T";
        private readonly B_ShadowPriest_7_T buff;
        private readonly BattleChar caster;
        internal readonly EnemyChange Layer;
        private int total;
        private bool finished;

        internal SharedSoulStigma(B_ShadowPriest_7_T buff, BattleChar caster, EnemyChange layer)
        {
            this.buff = buff;
            this.caster = caster;
            Layer = layer;
        }

        private static SharedSoulStigma Find(EnemyCombatSession session, BattleChar enemy, string layer)
        {
            return session.Buffs.SoulMarks.TryGetValue(enemy, out var mark) && mark.Layer.Layer == layer ? mark : null;
        }

        private static readonly AccessTools.FieldRef<B_ShadowPriest_7_T, bool> cooldown =
            AccessTools.FieldRefAccess<B_ShadowPriest_7_T, bool>("flag");
        private static readonly System.Reflection.MethodInfo release = AccessTools.Method(typeof(B_ShadowPriest_7_T), "Del");
        private static readonly AccessTools.FieldRef<B_ShadowPriest_7_T, string> particle =
            AccessTools.FieldRefAccess<B_ShadowPriest_7_T, string>("_Path");

        [HarmonyPatch(typeof(B_ShadowPriest_7_T), nameof(B_ShadowPriest_7_T.Damage))]
        private static class LocalTrigger
        {
            private static bool Prefix(B_ShadowPriest_7_T __instance, bool NoEffect)
            {
                var session = EnemyCombatSession.Current;
                if (session == null || !session.Buffs.SoulMarks.TryGetValue(__instance.BChar, out var mark)) return true;
                if (mark.buff != __instance || __instance.DestroyBuff || __instance.end || cooldown(__instance)) return false;
                cooldown(__instance) = true;
                BattleSystem.DelayInput((IEnumerator)release.Invoke(__instance, null));
                var hit = new EnemyChange { Kind = EnemyChangeKind.SoulPulse, Key = Key, Layer = mark.Layer.Layer, Amount = NoEffect ? 0 : 1 };
                if (session.IsHost) Pulse(session, __instance.BChar, hit);
                else session.Report(__instance.BChar, hit);
                return false;
            }
        }

        internal static void Pulse(EnemyCombatSession session, BattleChar enemy, EnemyChange hit)
        {
            var mark = Find(session, enemy, hit.Layer);
            if (mark == null || mark.finished || enemy.IsDead) return;
            float attack = mark.Layer.Attack;
            bool friendlyHit = hit.Amount == 1;
            int dealt = enemy.Damage(mark.caster, (int)(attack * (friendlyHit ? .85f : .33f)), false, true, !friendlyHit);
            mark.total += dealt;
            mark.buff.total_dmg = mark.total;
            mark.finished = !enemy.IsDead && mark.total >= (int)(attack * 3.5f);
            session.Report(enemy, new EnemyChange { Kind = mark.finished ? EnemyChangeKind.SoulBurst : EnemyChangeKind.SoulProgress,
                Key = Key, Layer = hit.Layer, Amount = mark.total });
            if (!mark.finished) return;
            mark.buff.end = true;
            mark.ShowBurst(enemy);
            enemy.Damage(mark.caster, (int)(attack * 1.5f), false, true);
            if (!mark.buff.DestroyBuff) mark.buff.SelfDestroy();
            else
            {
                var removed = new[] { hit.Layer };
                session.Buffs.ForgetSoulMark(enemy, removed);
                session.Report(enemy, new EnemyChange { Kind = EnemyChangeKind.Remove, Key = Key, Removed = removed });
            }
        }

        internal static void Receive(EnemyCombatSession session, BattleChar enemy, EnemyChange progress)
        {
            var mark = Find(session, enemy, progress.Layer);
            if (mark == null) return;
            mark.buff.total_dmg = progress.Amount;
            if (progress.Kind == EnemyChangeKind.SoulBurst && !mark.finished)
            {
                mark.finished = true;
                mark.buff.end = true;
                mark.ShowBurst(enemy);
            }
        }

        private void ShowBurst(BattleChar enemy)
        {
            var path = particle(buff);
            if (!string.IsNullOrEmpty(path))
                AddressableLoadManager.Instantiate(path, AddressableLoadManager.ManageType.Character).transform.position = enemy.GetTopPos();
        }

        private static bool Shared(B_ShadowPriest_7_T buff) =>
            EnemyCombatSession.Current?.Buffs.SoulMarks.TryGetValue(buff.BChar, out var mark) == true && mark.buff == buff;

        // The host checks the threshold as it accepts each pulse. Keep vanilla Buff.FixedUpdate.
        [HarmonyPatch(typeof(B_ShadowPriest_7_T), nameof(B_ShadowPriest_7_T.FixedUpdate))]
        private static class NativeBurst
        {
            private static bool AlreadyResolved(bool end, B_ShadowPriest_7_T buff) => end || Shared(buff);
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                foreach (var op in instructions)
                {
                    yield return op;
                    if (op.LoadsField(AccessTools.Field(typeof(B_ShadowPriest_7_T), "end")))
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(NativeBurst), nameof(AlreadyResolved)));
                    }
                }
            }
        }

        [HarmonyPatch(typeof(B_ShadowPriest_7_T), nameof(B_ShadowPriest_7_T.DescExtended))]
        private static class Description
        {
            private static float Attack(float current, B_ShadowPriest_7_T buff) =>
                Shared(buff) ? EnemyCombatSession.Current.Buffs.SoulMarks[buff.BChar].Layer.Attack : current;
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                foreach (var op in instructions)
                {
                    yield return op;
                    if (op.LoadsField(AccessTools.Field(typeof(Stat), "atk")))
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Description), nameof(Attack)));
                    }
                }
            }
        }
    }
}
