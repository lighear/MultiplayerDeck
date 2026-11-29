using System.Collections.Generic;
using System.Linq;
using GameDataEditor;
using HarmonyLib;

namespace MultiplayerDeck
{
    internal static class MultiplayerTrialPool
    {
        private static bool IsTrial(string key) => key == GDEItemKeys.RandomEvent_RE_TrialofStrength ||
            key == GDEItemKeys.RandomEvent_RE_TrialofBrave;

        [HarmonyPatch(typeof(FieldEventSelect), nameof(FieldEventSelect.GetEventList))]
        private static class Candidates
        {
            private static void Postfix(bool IsReroll, List<string> HasEventKey, ref List<string> __result)
            {
                if (!MultiplayerDeck_Plugin.IsMultiplayer || __result.RemoveAll(IsTrial) == 0 || __result.Count >= 2) return;
                // Vanilla refreshes the common history when fewer than two choices remain.
                var history = PlayData.TSavedata.RandomEvent_ChooseEvents;
                if (history.Count > 0)
                {
                    history.Clear();
                    __result = FieldEventSelect.GetEventList(IsReroll, HasEventKey);
                }
                // Also allow custom stages whose entire pool consists of the two trials.
                if (__result.Count == 0) __result.Add(GDEItemKeys.RandomEvent_RE_BigJar);
            }
        }

        [HarmonyPatch(typeof(RandomEvent_Changed), nameof(RandomEvent_Changed.Active))]
        private static class PreviouslySelectedTrial
        {
            private static bool Prefix(RandomEvent_Changed __instance)
            {
                if (!MultiplayerDeck_Plugin.IsMultiplayer || !IsTrial(__instance.Save?.EventString)) return true;
                var site = __instance.MyEventObj;
                var count = PlayData.TSavedata.Passive_Itembase.Any(p => p?.itemkey == GDEItemKeys.Item_Passive_Sign) ? 3 : 2;
                var pool = FieldEventSelect.GetEventList();
                FieldEventSelect.FieldEventSelectOpen(pool.Random(RandomClassKey.Event, System.Math.Min(pool.Count, count)), site, __instance.gameObject);
                return false;
            }
        }

        [HarmonyPatch(typeof(FieldEventSelectButton), nameof(FieldEventSelectButton.RDEventChange))]
        private static class ReplaceOldSite
        {
            private static void Prefix(UnityEngine.GameObject MainObject, bool Trigger, out UnityEngine.GameObject __state)
            {
                // Vanilla removes an unchosen site via TurnToSmoke, but an already selected trial has no such component.
                __state = Trigger && MultiplayerDeck_Plugin.IsMultiplayer && MainObject != null &&
                    IsTrial(MainObject.GetComponent<RandomEvent_Changed>()?.Save?.EventString) ? MainObject : null;
            }
            private static void Postfix(UnityEngine.GameObject __state, UnityEngine.GameObject __result)
            {
                if (__state != null && __result != null) UnityEngine.Object.Destroy(__state);
            }
        }

        [HarmonyPatch(typeof(FieldEventSelect), nameof(FieldEventSelect.FieldEventSelectOpen))]
        private static class ExplicitChoices
        {
            private static void Prefix(ref List<string> EventList)
            {
                if (MultiplayerDeck_Plugin.IsMultiplayer && EventList.Any(IsTrial))
                {
                    EventList = EventList.Where(key => !IsTrial(key)).ToList();
                    if (EventList.Count == 0) EventList = FieldEventSelect.GetEventList();
                }
            }
        }
    }
}
