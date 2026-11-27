using System;
using System.Collections.Generic;
using System.Reflection;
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
            private static void Postfix(BattleChar __instance, string key, BattleChar UseState, Buff __result)
            {
                if (__result == null || !(__instance is BattleEnemy) || UseState?.Info.Ally != true ||
                    !EnemyBuffReplica.Supports(key)) return;
                var session = EnemyCombatSession.Current;
                var buff = __instance.BuffReturn(key, false);
                if (session == null || session.Applying || buff == null || buff.StackNum == 0) return;
                session.Buffs.UseLocalStat(buff);
                buff.BuffStat();
                int sequence = session.Report(__instance, new EnemyChange { Kind = EnemyChangeKind.Apply, Key = key,
                    Source = UseState.Info.KeyData, Amount = buff.StackInfo[buff.StackNum-1].RemainTime,
                    Defense = buff.PlusStat.def });
                session.Buffs.Predict(buff, sequence);
            }
        }

        [HarmonyPatch(typeof(Buff), "StackRemove")]
        private static class StackRemoved
        {
            private static void Prefix(Buff __instance, out int __state) =>
                __state = Shared(__instance) && __instance.Usestate_F?.Info.Ally == true ? __instance.StackNum : 0;
            private static void Postfix(Buff __instance, int __state)
            {
                int removed = __state - __instance.StackNum;
                if (removed > 0 && Shared(__instance))
                    ReportRemoval(__instance, EnemyChangeKind.RemoveStacks, removed);
            }
        }

        [HarmonyPatch(typeof(Buff), "SetDestroyBuffTrue")]
        private static class Removed
        {
            private static void Prefix(Buff __instance)
            {
                if (Shared(__instance) && !__instance.DestroyBuff && __instance.StackNum > 0 && !__instance.BChar.IsDead)
                    ReportRemoval(__instance, EnemyChangeKind.Remove, 0);
            }
        }

        private static void ReportRemoval(Buff buff, EnemyChangeKind kind, int amount)
        {
            var session = EnemyCombatSession.Current;
            session.Report(buff.BChar, new EnemyChange { Kind = kind, Key = buff.BuffData.Key,
                Instance = session.Buffs.KnownId(buff), Amount = amount });
        }

        [HarmonyPatch]
        private static class HostCallbacks
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Buff), "TurnUpdate");
                yield return AccessTools.Method(typeof(B_Queen_1_T), "Dead");
                yield return AccessTools.Method(typeof(B_Queen_1_T), "DestroyByTurn");
            }
            private static bool Prefix(Buff __instance) => !Shared(__instance) ||
                __instance.Usestate_F?.Info.Ally != true || MultiplayerDeck_Plugin.IsLobbyOwner;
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
        [HarmonyPatch(typeof(BattleChar), "HP", MethodType.Setter)]
        private static class EnemyHealth
        {
            private static void Postfix(BattleChar __instance)
            {
                if (__instance is BattleEnemy && MultiplayerDeck_Plugin.IsMultiplayer && __instance.HP <= 0)
                {
                    EnemyRoster.For(BattleSystem.instance).MarkDead(__instance);
                    if (MultiplayerDeck_Plugin.IsLobbyOwner) EnemyCombatSession.Current?.PublishDeath(__instance);
                }
            }

            private static void Prefix(BattleChar __instance, ref int __0)
            {
                if (!(__instance is BattleEnemy) || !MultiplayerDeck_Plugin.IsMultiplayer || MultiplayerDeck_Plugin.IsLobbyOwner ||
                    !__instance.BuffFind(ModItemKeys.Buff_B_MultiplayerDeck_LifeLink, false)) return;
                var session = EnemyCombatSession.Current;
                if (session == null || session.Applying || __instance.IsDead) return;
                int previous = __instance.HP;
                int next = Math.Max(0, Math.Min(__instance.GetStat.maxhp, __0));
                if (previous == next) return;
                bool nonlethal = __instance.BuffFind(GDEItemKeys.Buff_B_Hein_8, false);
                session.Report(__instance, new EnemyChange { Kind = EnemyChangeKind.Health,
                    Amount = next - previous, Nonlethal = nonlethal });
                if (next == 0) __0 = 1;
            }
        }
    }
}
