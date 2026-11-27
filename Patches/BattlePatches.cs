using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeck_Plugin
    {
        [HarmonyPatch(typeof(BattleSystem), "BattleStart")]
        public static class BattleStartDeckPatch
        {
            [HarmonyPostfix]
            public static void Postfix(ref IEnumerator __result)
            {
                if (!IsMultiplayer)
                {
                    return;
                }

                Debug.Log("[DeckSync] Enter BattleSystem.BattleStart Postfix");

                __result = WaitForCombinedDeckReceived(__result);
                IEnumerator WaitForCombinedDeckReceived(IEnumerator origin)
                {
                    BattleSyncManager.Instance.Initialize();
                    if (IsLobbyOwner)
                    {
                        Debug.Log("[DeckSync] Host Start Waiting For Combined Deck Received.");
                        BattleSyncManager.Instance.SendRequestForBattleStartDeck();
                    }
                    else
                    {
                        Debug.Log("[DeckSync] Client Start Waiting For Combined Deck Received.");
                    }
                    int waitFrame = 0;
                    while (!BattleSyncManager.Instance.battleStartDeckManager.deckReceived)
                    {
                        waitFrame++;
                        if (waitFrame >= timeoutMaxFrame)
                        {
                            Debug.LogError("[DeckSync] Timed out waiting for battle start deck. Continuing with local deck.");
                            BattleSyncManager.Instance.battleStartDeckManager.localDeck = true;
                            BattleSyncManager.Instance.battleStartDeckManager.deckReceived = true;
                            break;
                        }
                        yield return new WaitForFixedUpdate();
                    }
                    yield return origin;
                }
            }
        }

        [HarmonyPatch(typeof(BattleSystem))]
        public static class TurnEndSyncPatch
        {
            [HarmonyPatch("TurnEnd")]
            [HarmonyPrefix]
            public static bool TurnEndPrefix(BattleSystem __instance)
            {
                if (!IsMultiplayer)
                {
                    return true;
                }

                __instance.ActWindow.On = false;
                VoteManager.Instance.Vote(VoteManager.VoteTheme.TurnEnd);
                return false;
            }

            [HarmonyPatch("ForceTurnEnd")]
            [HarmonyPostfix]
            public static void ForceTurnEndPostfix(BattleSystem __instance, ref IEnumerator __result)
            {
                if (!IsMultiplayer)
                {
                    return;
                }

                __result = ForceTurnEndIEnumerator(__result);
                IEnumerator ForceTurnEndIEnumerator(IEnumerator origin)
                {
                    __instance.ActWindow.On = false;
                    VoteManager.Instance.Vote(VoteManager.VoteTheme.TurnEnd);
                    yield break;
                }
            }
        }

        [HarmonyPatch(typeof(SkillButton), "_Waste")]
        public static class ExchangePatch
        {
            [HarmonyPrefix]
            public static void Prefix(SkillButton __instance)
            {
                if (!IsMultiplayer)
                {
                    return;
                }
                if (__instance.BClickWaste)
                {
                    int seed = __instance.Myskill.CharinfoSkilldata.Seed;
                    MessageDispatcher.Send(new ExchangeSkillMessage { TargetAccountId = BattleSyncManager.RandomOtherPlayerId(), Skill = __instance.Myskill.CloneSkill(true) });
                    BattleSystem.instance.StartCoroutine(RemoveWastedSkill());
                    IEnumerator RemoveWastedSkill()
                    {
                        yield return new WaitForFixedUpdate();
                        Skill skill = BattleSystem.instance.AllyTeam.Skills_UsedDeck.FirstOrDefault(s => s.CharinfoSkilldata.Seed == seed);
                        if (skill != null)
                        {
                            BattleSystem.instance.AllyTeam.Skills_UsedDeck.Remove(skill);
                            yield break;
                        }
                        skill = BattleSystem.instance.AllyTeam.Skills_Deck.FirstOrDefault(s => s.CharinfoSkilldata.Seed == seed);
                        if (skill != null)
                        {
                            BattleSystem.instance.AllyTeam.Skills_Deck.Remove(skill);
                            yield break;
                        }
                    }
                }
            }
        }

        [HarmonyPatch(typeof(BattleTeam), "Draw", new Type[] { typeof(int) })]
        public static class DrawRequestPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(BattleTeam __instance, int Num)
            {
                if (!IsMultiplayer || IsLobbyOwner || BattleSyncManager.Instance.drawResultApplying)
                {
                    return true;
                }

                BattleSyncManager.Instance.RequestDraw(Num);
                return false;
            }
        }
    }
}
