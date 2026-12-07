using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;

namespace MultiplayerDeck
{
    internal sealed class WildernessTyrantSync
    {
        private readonly Dictionary<(BattleChar, int), int> tyrantDamage = new Dictionary<(BattleChar, int), int>();

        internal static void Record(BattleChar target, int damage)
        {
            if (target.Info.KeyData != GameDataEditor.GDEItemKeys.Enemy_SR_Shotgun || damage <= 0) return;
            var session = EnemyCombatSession.Current;
            if (session == null || session.Applying) return;
            var hit = new EnemyChange { Kind = EnemyChangeKind.TyrantDamage, Turn = BattleSystem.instance.TurnNum, Amount = damage };
            session.Tyrant.Add(target, hit);
            session.Report(target, hit);
        }

        internal void Add(BattleChar target, EnemyChange hit)
        {
            if (target.Info.KeyData != GameDataEditor.GDEItemKeys.Enemy_SR_Shotgun || hit.Amount <= 0) return;
            var key = (target, hit.Turn);
            tyrantDamage.TryGetValue(key, out int prior);
            tyrantDamage[key] = (int)Math.Min(int.MaxValue, (long)prior + hit.Amount);
            if (BattleSystem.instance.TurnNum == hit.Turn)
                foreach (var strike in ((BattleEnemy)target).SkillQueue.SelectMany(c => c.skill.AllExtendeds).OfType<S_Shotgun_1>())
                    UpdateRevengeStrike(strike);
        }

        internal void UpdateRevengeStrike(S_Shotgun_1 strike)
        {
            if (strike.MySkill?.Master == null || strike.BChar.Info.KeyData != GameDataEditor.GDEItemKeys.Enemy_SR_Shotgun) return;
            tyrantDamage.TryGetValue((strike.BChar, BattleSystem.instance.TurnNum), out int total);
            strike.SkillBasePlus.Target_BaseDMG = total;
            strike.PlusDamage = total;
        }

        [HarmonyPatch]
        private static class RevengeStrikeReset
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(S_Shotgun_1), nameof(S_Shotgun_1.SkillCasting));
                yield return AccessTools.Method(typeof(S_Shotgun_1), nameof(S_Shotgun_1.Turn));
            }
            private static void Postfix(S_Shotgun_1 __instance) => EnemyCombatSession.Current?.Tyrant.UpdateRevengeStrike(__instance);
        }
    }
}
