using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;

namespace MultiplayerDeck
{
    internal static class EnemyCombatPatches
    {
        [HarmonyPatch(typeof(P_DorchiX), nameof(P_DorchiX.DorchiX3After))]
        private static class ForestSwordSummon
        {
            internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BattleChar, P_DorchiX> Waiting =
                new System.Runtime.CompilerServices.ConditionalWeakTable<BattleChar, P_DorchiX>();

            private static void Postfix(P_DorchiX __instance, ref System.Collections.IEnumerator __result)
            {
                if (EnemyCombatSession.Current == null) return;
                Waiting.Remove(__instance.BChar);
                Waiting.Add(__instance.BChar, __instance);
                __result = Complete(__instance.BChar, __result);
            }

            private static System.Collections.IEnumerator Complete(BattleChar boss, System.Collections.IEnumerator native)
            {
                try { while (native.MoveNext()) yield return native.Current; }
                finally { Waiting.Remove(boss); (native as IDisposable)?.Dispose(); }
            }
        }

        [HarmonyPatch]
        private static class ForestSwordBarrier
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(B_DorchiX_Barrier), nameof(B_DorchiX_Barrier.TurnEnd));
                yield return typeof(B_DorchiX_Barrier).GetInterfaceMap(typeof(IP_PlayerTurn)).TargetMethods.Single();
            }
            // The boss is temporarily alone between scheduling and creating its swords.
            private static bool Prefix(B_DorchiX_Barrier __instance) =>
                !ForestSwordSummon.Waiting.TryGetValue(__instance.BChar, out _);
        }

        [HarmonyPatch(typeof(EItem.MirrorShield), nameof(EItem.MirrorShield.EnemyAwake))]
        private static class PeerMirrorShield
        {
            private static bool Prefix(BattleChar Enemy)
            {
                var session = EnemyCombatSession.Current;
                if (session == null || session.IsHost) return true;
                BattleSystem.DelayInputAfter(RequestFlip(session, Enemy));
                return false;
            }

            private static System.Collections.IEnumerator RequestFlip(EnemyCombatSession session, BattleChar enemy)
            {
                yield return new UnityEngine.WaitForFixedUpdate();
                if (session == EnemyCombatSession.Current && enemy != null && !enemy.IsDead)
                    session.Report(enemy, new EnemyChange { Kind = EnemyChangeKind.MirrorShield });
            }
        }

        private static bool Shared(Buff buff) => buff?.BChar is BattleEnemy && buff.BuffData != null &&
            EnemyBuffReplica.Supports(buff.BuffData.Key) && EnemyCombatSession.Current != null;

        internal static bool SharesTick(Buff buff) => Shared(buff) &&
            (buff.Usestate_F?.Info.Ally == true || VanillaEnemyBuffs.EnemyCasts.Contains(buff.BuffData.Key));

        [HarmonyPatch(typeof(BattleChar), "BuffAdd", new Type[] { typeof(string), typeof(BattleChar), typeof(bool), typeof(int), typeof(bool), typeof(int), typeof(bool) })]
        private static class Added
        {
            // For routine enemy casts the host rolls once. Boss scripts that own their
            // phase or depend on a local return value are outside this list.
            private static bool Prefix(BattleChar __instance, BattleChar UseState, string key, ref Buff __result)
            {
                if (!(__instance is BattleEnemy) || !(UseState is BattleEnemy) || !VanillaEnemyBuffs.EnemyCasts.Contains(key) ||
                    EnemyCombatSession.Current == null || MultiplayerDeck_Plugin.IsLobbyOwner) return true;
                __result = __instance.BuffReturn(key, false);
                return false;
            }

            private static void Postfix(BattleChar __instance, string key, BattleChar UseState, Buff __result)
            {
                // The game's initial enemy dummy can be a managed BattleEnemy without a Unity object.
                bool dummyEnemy = UseState is BattleEnemy && UseState.Dummy;
                if (__result == null || !(__instance is BattleEnemy) || !EnemyBuffReplica.Supports(key) || (!dummyEnemy && UseState == null)) return;
                var session = EnemyCombatSession.Current;
                if (session == null || session.ApplyingBuff || __result.StackNum == 0) return;
                string sourceEnemy = null;
                if (UseState is BattleEnemy)
                {
                    if (!MultiplayerDeck_Plugin.IsLobbyOwner || !VanillaEnemyBuffs.EnemyCasts.Contains(key)) return;
                    var roster = EnemyRoster.For(BattleSystem.instance);
                    roster.Observe(BattleSystem.instance);
                    if (dummyEnemy)
                        sourceEnemy = EnemyBuffReplica.DummyEnemySource;
                    else if (!roster.TryIdentify(UseState, out sourceEnemy)) return;
                }
                else if (!UseState.Info.Ally) return;
                var buff = __result;
                session.Buffs.UseLocalStat(buff);
                buff.BuffStat();
                var change = new EnemyChange { Kind = EnemyChangeKind.Apply, Key = key, SourceEnemy = sourceEnemy,
                    AppliedBy = TogetherManager.currentUser.steamUser.m_SteamID,
                    Source = UseState.Info.KeyData, Amount = buff.StackInfo.Last().RemainTime,
                    Attack = UseState.GetStat.atk, Healing = UseState.GetStat.reg, Defense = buff.PlusStat.def,
                    DotHit = UseState.GetStat.HIT_DOT };
                var caster = HostCallbacks.TransferredCaster;
                if (caster != null && (caster.Key == key || (caster.Key == GDEItemKeys.Buff_B_ShadowPriest_4_T && key == GDEItemKeys.Buff_B_ShadowPriest_1_T)))
                {
                    change.Source = caster.Source;
                    change.Attack = caster.Attack;
                    change.Healing = caster.Healing;
                    change.DotHit = caster.DotHit;
                    change.Remote = true;
                }
                if (session.Buffs.TrackLocal(buff, change)) session.Report(__instance, change);
            }
        }

        [HarmonyPatch(typeof(B_ShadowPriest_4_T), nameof(B_ShadowPriest_4_T.Hit))]
        private static class SacrificeHit
        {
            private static bool Prefix(B_ShadowPriest_4_T __instance, int Dmg)
            {
                if (!Shared(__instance) || __instance.StackNum == 0) return true;
                var session = EnemyCombatSession.Current;
                var layer = session.Buffs.Layer(__instance.StackInfo.Last());
                if (layer == null) return true;
                if (Dmg != 0)
                {
                    var hit = new EnemyChange { Kind = EnemyChangeKind.SacrificeHit, Key = __instance.BuffData.Key, Layer = layer.Layer };
                    if (session.IsHost) ResolveSacrifice(__instance.BChar, hit);
                    else session.Report(__instance.BChar, hit);
                }
                return false;
            }
        }

        private static readonly AccessTools.FieldRef<B_ShadowPriest_4_T, int> charges =
            AccessTools.FieldRefAccess<B_ShadowPriest_4_T, int>("Num");

        internal static void ResolveSacrifice(BattleChar enemy, EnemyChange hit)
        {
            var session = EnemyCombatSession.Current;
            // Natural expiry on the host may precede a qualifying hit on another timeline.
            var stack = session.Buffs.Sacrifice(enemy);
            if (stack == null) return;
            var layer = session.Buffs.Layer(stack);
            if (layer.Layer != hit.Layer || layer.RemainingHits <= 0) return;
            var mark = enemy.BuffReturn(GDEItemKeys.Buff_B_ShadowPriest_4_T, false) as B_ShadowPriest_4_T;
            if (session.IsHost) hit.Amount = layer.RemainingHits - 1;
            layer.RemainingHits = hit.Amount;
            if (mark != null && mark.StackInfo.Contains(stack)) charges(mark) = hit.Amount;
            if (!session.IsHost) return;
            session.Report(enemy, hit);
            var previous = HostCallbacks.TransferredCaster;
            try
            {
                HostCallbacks.TransferredCaster = layer.Remote ? layer : null;
                var caster = stack.UseState;
                int bonus = layer.Remote ? (int)layer.DotHit - (int)caster.GetStat.HIT_DOT : 0;
                enemy.BuffAdd(GDEItemKeys.Buff_B_ShadowPriest_1_T, caster, false, bonus);
            }
            finally { HostCallbacks.TransferredCaster = previous; }
        }

        // Natural expiry belongs to the local timeline. A callback can still dispel a
        // different buff. Keep the actual object here, and restore it on exceptions.
        [HarmonyPatch]
        private static class Expiry
        {
            internal static Buff Current;
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Buff), "TurnUpdate");
                yield return AccessTools.Method(typeof(Common_Buff_Rest), "TurnUpdate");
                yield return AccessTools.Method(typeof(B_BlackJack_BlockDamage), "TurnEnd");
            }
            private static void Prefix(Buff __instance, out Buff __state) { __state = Current; Current = __instance; }
            private static void Finalizer(Buff __state) { Current = __state; }
        }

        [HarmonyPatch(typeof(Buff), "StackRemove")]
        private static class StackRemoved
        {
            private static void Prefix(Buff __instance, int __0)
            {
                if (__0 > 0) ReportRemoval(__instance, __instance.StackInfo.Take(__0), EnemyChangeKind.RemoveStacks);
            }
        }

        [HarmonyPatch(typeof(Buff), "SetDestroyBuffTrue")]
        private static class Removed
        {
            private static void Prefix(Buff __instance)
            {
                if (!__instance.DestroyBuff) ReportRemoval(__instance, __instance.StackInfo, EnemyChangeKind.Remove);
            }
        }

        private static void ReportRemoval(Buff buff, IEnumerable<StackBuff> selected, EnemyChangeKind kind)
        {
            if ((Expiry.Current == buff && !(buff is B_DuelistWill_0)) || !Shared(buff) || buff.BChar.IsDead || buff.BChar.HP <= 0) return;
            var session = EnemyCombatSession.Current;
            if (session.ApplyingBuff) return;
            // TurnUpdate removes the last timed layer before calling SelfDestroy.
            if (buff.StackNum == 0 && !(buff is B_DuelistWill_0)) return;
            string[] ids = kind == EnemyChangeKind.Remove ? session.Buffs.DispelledLayers(buff) : session.Buffs.LayerIds(selected);
            if (buff is B_ShadowPriest_4_T) session.Buffs.ForgetSacrifice(buff.BChar, ids);
            if (buff is B_ShadowPriest_7_T) session.Buffs.ForgetSoulMark(buff.BChar, ids);
            if (ids.Length > 0) session.Report(buff.BChar, new EnemyChange { Kind = kind, Key = buff.BuffData.Key, Removed = ids });
        }

        [HarmonyPatch]
        private static class HostCallbacks
        {
            internal static EnemyChange TransferredCaster;
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(B_Queen_1_T), "Dead");
                yield return AccessTools.Method(typeof(B_Queen_1_T), "DestroyByTurn");
                yield return AccessTools.Method(typeof(B_ShadowPriest_1_T), "Dead");
                yield return AccessTools.Method(typeof(B_ShadowPriest_11_T), "Dead");
            }
            private static bool Prefix(Buff __instance, out EnemyChange __state)
            {
                __state = TransferredCaster;
                if (!Shared(__instance) || __instance.Usestate_F?.Info.Ally != true) return true;
                if (__instance is B_Queen_1_T && !BattleSyncManager.Instance.battleStartDeckManager.Combined) return true;
                if (!MultiplayerDeck_Plugin.IsLobbyOwner) return false;
                if ((__instance is B_ShadowPriest_1_T || __instance is B_ShadowPriest_11_T) && __instance.StackNum > 0)
                    TransferredCaster = EnemyCombatSession.Current.Buffs.RemoteLayer(__instance.StackInfo.Last());
                return true;
            }
            private static void Finalizer(EnemyChange __state) { TransferredCaster = __state; }
        }

        [HarmonyPatch(typeof(B_SilverStein_13_T), "DeadAfter")]
        private static class TargetMarkDeath
        {
            private static bool Prefix(Buff __instance)
            {
                var session = EnemyCombatSession.Current;
                if (session == null || !(__instance.BChar is BattleEnemy)) return true;
                return MultiplayerDeck_Plugin.IsLobbyOwner && session.OnTargetMarkDeath(__instance);
            }
        }

        [HarmonyPatch(typeof(Buff), "Tick")]
        private static class DamageOverTime
        {
            private static bool Prefix(Buff __instance, ref int __result)
            {
                if (SharedPoisonTiming.SuppressSharedTicks && SharesTick(__instance)) { __result = 0; return false; }
                return true;
            }
        }

        [HarmonyPatch(typeof(B_Queen_1_T), "BuffStat")]
        private static class DisarmStat
        {
            private static void Postfix(Buff __instance) => EnemyCombatSession.Current?.Buffs.RefreshStat(__instance);
        }

        [HarmonyPatch(typeof(B_Hein_8), "HPChange")]
        private static class TemporaryProtection
        {
            private static bool Prefix(B_Hein_8 __instance) => !(__instance.BChar is BattleEnemy) || EnemyCombatSession.Current?.Applying != true;
        }

        // The host decides whether a lethal hit consumed a guard. A death snapshot
        // can arrive before the corresponding removal event on a busy connection.
        [HarmonyPatch]
        private static class EnemyEndurance
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(B_LastResistance), nameof(B_LastResistance.HPChange));
                yield return AccessTools.Method(typeof(B_DuelistWill), nameof(B_DuelistWill.HPChange));
                yield return AccessTools.Method(typeof(B_DuelistWill_0), nameof(B_DuelistWill_0.HPChange));
            }
            private static bool Prefix(Buff __instance) =>
                !(__instance.BChar is BattleEnemy) || EnemyCombatSession.Current?.IsHost != false;
        }

        [HarmonyPatch(typeof(Buff), nameof(Buff.TurnUpdate))]
        private static class EnduranceDuration
        {
            private static bool Prefix(Buff __instance) =>
                !(__instance is B_DuelistWill_0) || !(__instance.BChar is BattleEnemy) || EnemyCombatSession.Current?.IsHost != false;
        }

        // Prediction stops at one HP until the host has ordered this hit against other clients' hits.
        [HarmonyPatch(typeof(BattleChar), nameof(BattleChar.Effect))]
        private static class SkillHit
        {
            internal static (BattleChar Target, SkillParticle Particle) Current;
            private static void Prefix(BattleChar __instance, SkillParticle SP, out (BattleChar, SkillParticle) __state)
            {
                __state = Current;
                Current = (__instance, SP);
            }
            private static void Finalizer((BattleChar, SkillParticle) __state) => Current = __state;
        }

        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.EnemyClear), MethodType.Getter)]
        private static class ConfirmedVictory
        {
            private static void Postfix(BattleSystem __instance, bool ___isStarting, ref bool __result)
            {
                var session = EnemyCombatSession.Current;
                var confirmed = session?.HostVictory;
                if (!confirmed.HasValue) return;
                // The owner has already run its native victory check. A stale local wave preview
                // or a survivor rejected by the final roster must not prevent our victory report.
                __result = confirmed.Value && (__result || (___isStarting && !__instance.ClearEnabled &&
                    (session.HostRosterDefeated || __instance.EnemyTeam.AliveChars_Vanish.Count == 0) &&
                    !__instance.Particles.Any(p => p != null && p.NonEffect)));
            }
        }

        [HarmonyPatch(typeof(BattleEnemy), nameof(BattleEnemy.Dead))]
        private static class EnemyDeath
        {
            private static void Postfix(BattleEnemy __instance)
            {
                if (!MultiplayerDeck_Plugin.IsMultiplayer || !__instance.IsDead) return;
                if (EnemyCombatSession.Current?.Applying == false && MultiplayerDeck_Plugin.IsLobbyOwner && HostCallbacks.TransferredCaster == null)
                    (BountyBattle.Current as KillBounty)?.RecordHit(__instance,
                        SkillHit.Current.Target == __instance ? SkillHit.Current.Particle : null, DamageSource.Actor);
                EnemyRoster.For(BattleSystem.instance).MarkDead(__instance);
                EnemyCombatSession.Current?.PublishDeath(__instance);
            }
        }

        [HarmonyPatch]
        private static class RevengeStrikeReset
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(S_Shotgun_1), nameof(S_Shotgun_1.SkillCasting));
                yield return AccessTools.Method(typeof(S_Shotgun_1), nameof(S_Shotgun_1.Turn));
            }
            private static void Postfix(S_Shotgun_1 __instance) => EnemyCombatSession.Current?.UpdateRevengeStrike(__instance);
        }

        // Native IP_DealDamage runs before resistance. Capture the final damage result and
        // retain the source during nested HP/death callbacks for host-confirmed kill credit.
        [HarmonyPatch(typeof(BattleEnemy), nameof(BattleEnemy.Damage))]
        private static class DamageSource
        {
            internal static BattleChar Actor;
            private static void Prefix(BattleChar User, out BattleChar __state) { __state = Actor; Actor = User; }
            private static void Postfix(BattleChar User, int __result)
            {
                var bounty = BountyBattle.Current;
                if (bounty != null && User?.MyTeam == bounty.BChar.MyTeam &&
                    EnemyCombatSession.Current?.Applying != true && HostCallbacks.TransferredCaster == null)
                    bounty.DamageResolved(__result);
            }
            private static void Finalizer(BattleChar __state) => Actor = __state;
        }

        [HarmonyPatch(typeof(BattleChar), "HP", MethodType.Setter)]
        private static class EnemyHealth
        {
            private static void Prefix(BattleChar __instance, ref int __0)
            {
                // A late peer hit writes HP directly, bypassing invincibility. The
                // phase passive can enqueue Dead() before the barrier's HP callback.
                if (__0 <= 0 && __instance is BattleEnemy && __instance.Info?.KeyData == GDEItemKeys.Enemy_S1_BossDorchiX &&
                    MultiplayerDeck_Plugin.IsMultiplayer && __instance.BuffFind(GDEItemKeys.Buff_B_DorchiX_Barrier, false))
                {
                    var combat = EnemyCombatSession.Current;
                    if (combat != null && (combat.IsHost || !combat.Applying)) __0 = 1;
                }
                if (!(__instance is BattleEnemy) || !MultiplayerDeck_Plugin.IsMultiplayer || MultiplayerDeck_Plugin.IsLobbyOwner ||
                    !__instance.BuffFind(ModItemKeys.Buff_B_MultiplayerDeck_LifeLink, false)) return;
                var session = EnemyCombatSession.Current;
                if (session == null || session.Applying || __instance.IsDead) return;
                int previous = __instance.HP;
                int next = Math.Max(0, Math.Min(__instance.GetStat.maxhp, __0));
                if (previous == next) return;
                bool nonlethal = __instance.BuffFind(GDEItemKeys.Buff_B_Hein_8, false);
                int sequence = session.Report(__instance, new EnemyChange { Kind = EnemyChangeKind.Health,
                    Amount = next - previous, Nonlethal = nonlethal, BossPhase = BossHealthTransitions.Phase(__instance),
                    Key = next < previous ? BossHealthTransitions.Finisher(__instance) : null });
                var hit = SkillHit.Current;
                if (sequence > 0 && next < previous && !nonlethal)
                    (BountyBattle.Current as KillBounty)?.RecordHit(__instance, hit.Target == __instance ? hit.Particle : null, DamageSource.Actor, sequence);
                if (sequence > 0 && next < previous && !nonlethal && hit.Target == __instance &&
                    hit.Particle?.UseStatus?.Info?.Passive is P_Hein hein)
                    session.TrackHeinHit(sequence, hein, hit.Particle);
                if (sequence > 0 && next == 0) __0 = 1;
            }
        }
    }
}
