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
