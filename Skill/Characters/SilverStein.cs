using System.Collections.Generic;
using System.Collections;
using System.Linq;
using HarmonyLib;
using System.Reflection.Emit;

namespace MultiplayerDeck
{
    public class B_SilverStein_Multi_0 : Buff_Network
    {
        // 只在原版重装弹药真正调用 CharacterDraw 时通知队友。
        [HarmonyPatch(typeof(Extended_SilverStein_P_1), nameof(Extended_SilverStein_P_1.ParticleOut_After), MethodType.Enumerator)]
        private static class Reload
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var original = AccessTools.Method(typeof(BattleTeam), nameof(BattleTeam.CharacterDraw));
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(original))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = AccessTools.Method(typeof(Reload), nameof(Draw));
                    }
                    yield return instruction;
                }
            }

            private static void Draw(BattleTeam team, BattleChar owner, BattleTeam.DrawInput input)
            {
                team.CharacterDraw(owner, input);
                if (owner.BuffReturn("B_SilverStein_Multi_0") is B_SilverStein_Multi_0 buff)
                {
                    buff.SendBuffEffect();
                }
            }
        }

        protected override void RemoteBuffEffect(BattleTeam team, IReadOnlyList<BattleChar> targets, IReadOnlyList<int> numbers)
        {
            BattleSystem.DelayInputAfter(DrawAttack(team));
        }

        private static IEnumerator DrawAttack(BattleTeam team)
        {
            var battle = BattleSystem.instance;
            while (battle == BattleSystem.instance && !battle.BattleEndBool && !team.CantDraw)
            {
                yield return team.DrawCheck();
                var card = team.Skills_Deck.FirstOrDefault(s => s.IsDamage);
                if (card == null) break;
                if (!BattleSyncManager.Instance.SharedPilesActive)
                {
                    team.ForceDraw(card);
                    yield break;
                }
                bool found = false;
                yield return BattleSyncManager.Instance.ClaimProphecy(card, granted => found = granted);
                if (!found) continue;
                team.LastDraw = card;
                yield return team._Add(card, NotDraw: false);
                team.DeckDrawAni();
                yield break;
            }
            if (battle == BattleSystem.instance && !battle.BattleEndBool) team.Draw(1);
        }
    }
}
