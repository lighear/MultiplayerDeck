using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using GameDataEditor;

namespace MultiplayerDeck
{
    internal static class AllyCastExecution
    {
        private static Skill paying, casting;

        internal static bool OwnsCard(BattleSystem battle, Skill skill)
        {
            var hand = skill?.OriginalSelectSkill ?? skill;
            if (!(hand?.Master is BattleAlly actor)) return false;
            return hand.BasicSkill ? actor.MyBasicSkill?.buttonData == hand && !actor.MyBasicSkill.InActive :
                hand.MyButton != null && !hand.MyButton.AlreadyWasted && battle.AllyTeam.Skills.Contains(hand);
        }

        internal static bool Pay(BattleSystem battle, Skill skill, int cost)
        {
            var owner = (BattleAlly)skill.Master;
            int actions = owner.ActionCount;
            paying = skill;
            try
            {
                skill.UsedApNum = cost;
                try
                {
                    var hand = skill.OriginalSelectSkill ?? skill;
                    if (!owner.Dummy && !hand.FreeUse)
                    {
                        if (skill.BasicSkill)
                        {
                            foreach (var passive in battle.IReturn<IP_SkillUseHand_Basic_Team>())
                                passive?.SKillUseHand_Basic_Team(hand);
                        }
                        else
                        {
                            foreach (var passive in battle.IReturn<IP_SkillUseHand_Team>())
                                passive?.SKillUseHand_Team(hand);
                        }
                    }
                    owner.UseSkillAfter(skill);
                }
                finally
                {
                    try { skill.Delete(ClickWaste: true); }
                    finally { battle.SkillTargetAdd(); } // includes basic-skill slot refresh
                }
            }
            finally { paying = null; }
            return actions != owner.ActionCount;
        }

        internal static bool Cast(BattleSystem battle, Skill skill, BattleChar target, int cost)
        {
            var actor = (BattleAlly)skill.Master;
            bool action = false;
            var previousActor = battle.ActionAlly;
            var previousSkill = battle.SelectedSkill;
            battle.ActionAlly = actor;
            battle.SelectedSkill = casting = skill;
            try
            {
                skill.UsedApNum = cost;
                if (!skill.BasicSkill && !skill.FreeUse)
                    foreach (var extension in skill.AllExtendeds)
                    {
                        action |= extension.FakeAct();
                        extension.SkillUseHandBefore();
                    }
                battle.HandUseIPFunc(null, target, ref action);
                if (skill.Counting >= 1) battle.CastEnqueue(target);
                else
                {
                    var targets = battle.SkillTargetReturn(skill, target);
                    if (targets.Count == 0 && target.IsDead && BattleSystem.IsSelect(target, skill)) targets.Add(target);
                    actor.UseSkill(skill, targets);
                }
            }
            finally
            {
                casting = null;
                battle.SelectedSkill = previousSkill;
                battle.ActionAlly = previousActor;
                battle.StartCoroutine(battle.ActAfter());
            }
            return action;
        }

        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.HandUseIPFunc))]
        private static class ProxyHand
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var hand = AccessTools.Method(typeof(IP_SkillUseHand_Team), nameof(IP_SkillUseHand_Team.SKillUseHand_Team));
                var basic = AccessTools.Method(typeof(IP_SkillUseHand_Basic_Team), nameof(IP_SkillUseHand_Basic_Team.SKillUseHand_Basic_Team));
                foreach (var op in instructions)
                {
                    if (op.Calls(hand) || op.Calls(basic))
                    {
                        op.operand = AccessTools.Method(typeof(ProxyHand), op.Calls(hand) ? nameof(Hand) : nameof(Basic));
                        op.opcode = OpCodes.Call;
                    }
                    yield return op;
                }
            }

            private static bool IsProxy(Skill skill) => casting != null && (casting == skill || casting.OriginalSelectSkill == skill);
            private static void Hand(IP_SkillUseHand_Team passive, Skill skill)
            {
                if (!IsProxy(skill)) passive.SKillUseHand_Team(skill);
            }
            private static void Basic(IP_SkillUseHand_Basic_Team passive, Skill skill)
            {
                if (!IsProxy(skill)) passive.SKillUseHand_Basic_Team(skill);
            }
        }

        // The native method bundles AP, overload and basic cooldown with two passive
        // callbacks. Keep its cost rules on the paying team and its callbacks on the caster.
        [HarmonyPatch(typeof(BattleAlly), nameof(BattleAlly.UseSkillAfter))]
        private static class SplitUse
        {
            private static bool Prefix(BattleAlly __instance, Skill skill)
            {
                if (casting == null || casting != skill) return true;
                if (skill.FreeUse) return false;
                if (skill.BasicSkill)
                    foreach (var p in BattleSystem.instance.IReturn<IP_SkillUse_BasicSkill>()) p?.SkillUseBasicSkill(skill);
                foreach (var p in __instance.IReturn<IP_SkillUse_Team>()) p?.SkillUseTeam(skill);
                return false;
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var basic = AccessTools.Method(typeof(IP_SkillUse_BasicSkill), nameof(IP_SkillUse_BasicSkill.SkillUseBasicSkill));
                var team = AccessTools.Method(typeof(IP_SkillUse_Team), nameof(IP_SkillUse_Team.SkillUseTeam));
                foreach (var op in instructions)
                {
                    if (op.Calls(basic) || op.Calls(team))
                    {
                        op.operand = AccessTools.Method(typeof(SplitUse), op.Calls(basic) ? nameof(Basic) : nameof(Team));
                        op.opcode = OpCodes.Call;
                    }
                    yield return op;
                }
            }
            private static void Basic(IP_SkillUse_BasicSkill passive, Skill s)
            {
                if (paying == null || paying != s && paying.OriginalSelectSkill != s) passive.SkillUseBasicSkill(s);
            }
            private static void Team(IP_SkillUse_Team passive, Skill s)
            {
                if (paying == null || paying != s && paying.OriginalSelectSkill != s) passive.SkillUseTeam(s);
            }
        }
    }
}
