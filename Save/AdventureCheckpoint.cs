using System.Collections.Generic;
using System.Linq;
using GameDataEditor;
using HarmonyLib;
using UnityEngine;

namespace MultiplayerDeck
{
    [HarmonyPatch]
    internal static class AdventureCheckpoint
    {
        private static readonly List<EventObject> encounterGuards = new List<EventObject>();
        internal static void RememberGuard(EventObject site)
        {
            if (site == null || !site.Monster) return;
            encounterGuards.Add(site);
            if (site.MainChain != null)
                encounterGuards.AddRange(site.MainChain.MainObjectEvent.Where(e => e != null && e.Monster));
        }

        internal static void SaveFieldCheckpoint()
        {
            if (PlayData.TSavedata?.GameStarted != true || PlayData.TSavedata.IsLoaded ||
                FieldSystem.instance == null || StageSystem.instance?.Map?.MapObject == null || BattleSystem.instance != null) return;
            var cleared = encounterGuards.Where(e => e != null && !e.Monster && e.Tile?.MyMap == StageSystem.instance.Map).Distinct().ToList();
            try
            {
                foreach (var site in cleared) site.Monster = true;
                SaveManager.savemanager.ProgressOneSave();
            }
            finally { foreach (var site in cleared) site.Monster = false; }
        }

        internal static void ForgetGuards() => encounterGuards.Clear();

        private static TempSaveData checkedPlaceholder, courtyardSave;
        private static string checkedPath;
        internal static TempSaveData TitleSave()
        {
            var manager = SaveManager.savemanager;
            if (SaveManager.NowData == null || manager == null) return null;
            var save = manager.TempSave;
            if (save == null || save.DeletedFile || save.QuickRestart) return null;
            if (save.Party?.Count > 0) return save;
            if (TogetherManager.ActiveLobby == null) return null;
            // TempSaveLoad replaces stage zero with an empty object on startup.
            if (checkedPlaceholder != save || checkedPath != manager.DataPath2_Steam)
            {
                checkedPlaceholder = save;
                checkedPath = manager.DataPath2_Steam;
                var file = System.IO.File.Exists(checkedPath) ? manager.TempSaveCheck() : null;
                courtyardSave = file?.Party?.Count > 0 && file.GameStarted && !file.DeletedFile && !file.QuickRestart &&
                    file.StageNum == 0 && file.NowStageMapKey == GameDataEditor.GDEItemKeys.Stage_Stage1_1 &&
                    file.Data_StageMapData?.StageDataKey == file.NowStageMapKey ? file : null;
            }
            return courtyardSave;
        }

        [HarmonyPatch(typeof(FieldSystem), "LoadOneSaveMap")]
        [HarmonyPostfix]
        public static void AfterLoadSave()
        {
            if (!MultiplayerDeck_Plugin.IsMultiplayer)
            {
                return;
            }
            if (PlayData.TSavedata.BossClear ||
                (PlayData.TSavedata.NowStageMapKey == GDEItemKeys.Stage_Stage_Crimson_2 &&
                 PlayData.TSavedata.CrimsonChest_0 && StageSystem.instance.CanNextStage))
            {
                VoteManager.Instance.StartVote(VoteManager.VoteTheme.NextStage);
            }
            // The unlocked flag survives entering the wilderness. Restore the
            // entrance vote only on a map where its completion can use the gate.
            if (!VoteManager.WildernessVisited && PlayData.TSavedata.Crimson_Open && Object.FindObjectOfType<RedWall>() != null)
            {
                VoteManager.Instance.StartVote(VoteManager.VoteTheme.EnterCrimson);
            }
            // Camp.Start activates the portal on the following frame after a load.
            if (PlayData.TSavedata.UseNecklaceOn && PlayData.GetIsCampKey(PlayData.TSavedata.NowStageMapKey) &&
                StageSystem.instance?.Map?.MainCamp?.MasterMapPortal != null)
            {
                VoteManager.Instance.StartVote(VoteManager.VoteTheme.EnterAzar);
            }
        }
    }
}
