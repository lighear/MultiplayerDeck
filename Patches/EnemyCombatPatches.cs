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
        private static bool Shared(Buff buff) => buff?.BChar is BattleEnemy && buff.BuffData != null &&
            EnemyBuffReplica.Supports(buff.BuffData.Key) && EnemyCombatSession.Current != null;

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
                if (__result == null || !(__instance is BattleEnemy) || !EnemyBuffReplica.Supports(key) || UseState == null) return;
                var session = EnemyCombatSession.Current;
                if (session == null || session.ApplyingBuff || __result.StackNum == 0) return;
                string sourceEnemy = null;
                if (UseState is BattleEnemy)
                {
                    if (!MultiplayerDeck_Plugin.IsLobbyOwner || !VanillaEnemyBuffs.EnemyCasts.Contains(key)) return;
                    var roster = EnemyRoster.For(BattleSystem.instance);
                    roster.Observe(BattleSystem.instance);
                    if (!roster.TryIdentify(UseState, out sourceEnemy)) return;
                }
                else if (!UseState.Info.Ally) return;
                var buff = __result;
                session.Buffs.UseLocalStat(buff);
                buff.BuffStat();
                var change = new EnemyChange { Kind = EnemyChangeKind.Apply, Key = key, SourceEnemy = sourceEnemy,
                    AppliedBy = TogetherManager.currentUser.steamUser.m_SteamID,
                    Source = UseState.Info.KeyData, Amount = buff.StackInfo.Last().RemainTime,
                    Attack = UseState.GetStat.atk, Healing = UseState.GetStat.reg, Defense = buff.PlusStat.def };
                var caster = HostCallbacks.TransferredCaster;
                if (caster != null && caster.Key == key)
                {
                    change.Source = caster.Source;
                    change.Attack = caster.Attack;
                    change.Healing = caster.Healing;
                    change.Remote = true;
                }
                if (session.Buffs.TrackLocal(buff, change)) session.Report(__instance, change);
            }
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
            if (Expiry.Current == buff || !Shared(buff) || buff.BChar.IsDead || buff.BChar.HP <= 0) return;
            var session = EnemyCombatSession.Current;
            if (session.ApplyingBuff) return;
            if (buff.StackNum == 0) return;
            string[] ids = kind == EnemyChangeKind.Remove ? session.Buffs.DispelledLayers(buff) : session.Buffs.LayerIds(selected);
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
                if (!Shared(__instance) || (__instance.Usestate_F?.Info.Ally != true && !VanillaEnemyBuffs.EnemyCasts.Contains(__instance.BuffData.Key))) return true;
                if (SharedPoisonTiming.SuppressSharedTicks) { __result = 0; return false; }
                return !EnemyCombatSession.Current.Buffs.TryTick(__instance, out __result);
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

        [HarmonyPatch(typeof(Extended_Witch_0), nameof(Extended_Witch_0.SkillUseSingle))]
        private static class WitchSummoningSkill
        {
            private static bool Prefix()
            {
                var session = EnemyCombatSession.Current;
                return session == null || !session.IsWitch || !session.SyncWitch || MultiplayerDeck_Plugin.IsLobbyOwner;
            }
        }

        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.NewEnemy), new[] { typeof(string) })]
        private static class WitchSummonQueue
        {
            private static void Postfix(string EnemyQueueData)
            {
                if (MultiplayerDeck_Plugin.IsLobbyOwner && EnemyCombatSession.IsWitchSummon(EnemyQueueData))
                    EnemyCombatSession.Current?.RecordWitchSummon(EnemyQueueData);
            }
        }

        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.EnemyClear), MethodType.Getter)]
        private static class WitchVictory
        {
            private static void Postfix(ref bool __result)
            {
                if (__result && EnemyCombatSession.Current?.WaitingForWitchClear == true) __result = false;
            }
        }

        [HarmonyPatch(typeof(BattleEnemy), nameof(BattleEnemy.Dead))]
        private static class EnemyDeath
        {
            private static void Postfix(BattleEnemy __instance)
            {
                if (!MultiplayerDeck_Plugin.IsMultiplayer || !__instance.IsDead) return;
                EnemyRoster.For(BattleSystem.instance).MarkDead(__instance);
                EnemyCombatSession.Current?.PublishDeath(__instance);
            }
        }

        [HarmonyPatch(typeof(BattleChar), "HP", MethodType.Setter)]
        private static class EnemyHealth
        {
            private static void Prefix(BattleChar __instance, ref int __0)
            {
                if (!(__instance is BattleEnemy) || !MultiplayerDeck_Plugin.IsMultiplayer || MultiplayerDeck_Plugin.IsLobbyOwner ||
                    !__instance.BuffFind(ModItemKeys.Buff_B_MultiplayerDeck_LifeLink, false)) return;
                var session = EnemyCombatSession.Current;
                if (session == null || session.Applying || session.InitializingHealth || __instance.IsDead) return;
                int previous = __instance.HP;
                int next = Math.Max(0, Math.Min(__instance.GetStat.maxhp, __0));
                if (previous == next) return;
                bool nonlethal = __instance.BuffFind(GDEItemKeys.Buff_B_Hein_8, false);
                int sequence = session.Report(__instance, new EnemyChange { Kind = EnemyChangeKind.Health,
                    Amount = next - previous, Nonlethal = nonlethal });
                var hit = SkillHit.Current;
                if (sequence > 0 && next < previous && !nonlethal && hit.Target == __instance &&
                    hit.Particle?.UseStatus?.Info?.Passive is P_Hein hein)
                    session.TrackHeinHit(sequence, hein, hit.Particle);
                if (sequence > 0 && next == 0) __0 = 1;
            }
        }
    }
}
