using System.Collections.Generic;
using System.Reflection;
using GameDataEditor;
using HarmonyLib;
using UnityEngine;
using Theme = MultiplayerDeck.VoteManager.VoteTheme;

namespace MultiplayerDeck
{
    [HarmonyPatch]
    internal static class FinalBossEntrance
    {
        private static MonoBehaviour entering;
        private static bool invoking;
        private static MultiplayerDeck.Network.ILobby votedRoom;
        private static FieldSystem votedField;
        private static string expectedQueue;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(MasterSDMap), nameof(MasterSDMap.GoMasterMap));
            yield return AccessTools.Method(typeof(MasterSDMap2), nameof(MasterSDMap2.CollisionActive));
            yield return AccessTools.Method(typeof(MasterSDMap3), nameof(MasterSDMap3.CollisionActive));
        }

        private static bool Prefix(MonoBehaviour __instance)
        {
            if (!MultiplayerDeck_Plugin.IsMultiplayer || invoking) return true;
            if (__instance != entering || votedRoom != TogetherManager.ActiveLobby)
                VoteManager.Instance.StartVote(__instance is MasterSDMap ? Theme.AzarBattle :
                    __instance is MasterSDMap2 ? Theme.MasterBattle : Theme.MasterFinalBattle);
            return false;
        }

        internal static bool IsEntrance(Theme theme) =>
            theme == Theme.AzarBattle || theme == Theme.MasterBattle || theme == Theme.MasterFinalBattle;

        internal static MonoBehaviour Find(Theme theme)
        {
            var map = FieldSystem.instance?.NowMap;
            if (map == null) return null;
            if (theme == Theme.AzarBattle) return map.GetComponentInChildren<MasterSDMap>();
            if (theme == Theme.MasterBattle) return map.GetComponentInChildren<MasterSDMap2>();
            return map.GetComponentInChildren<MasterSDMap3>();
        }

        internal static void Enter(Theme theme)
        {
            var source = Find(theme);
            if (source == null || (entering == source && votedRoom == TogetherManager.ActiveLobby)) return;
            entering = source;
            votedRoom = TogetherManager.ActiveLobby;
            votedField = FieldSystem.instance;
            expectedQueue = theme == Theme.AzarBattle ? GDEItemKeys.EnemyQueue_LBossFirst_Queue :
                theme == Theme.MasterBattle ? GDEItemKeys.EnemyQueue_LastBoss_MasterBattle_1 :
                GDEItemKeys.EnemyQueue_LastBoss_MasterBattle_2_StoryOnly;
            invoking = true;
            try
            {
                if (source is MasterSDMap azar) azar.GoMasterMap();
                else if (source is MasterSDMap2 master) master.CollisionActive();
                else ((MasterSDMap3)source).CollisionActive();
            }
            finally { invoking = false; }
        }

        // Each participant runs their native story, audio and battle-end callbacks.
        internal static bool StartingLocally(string queue) => expectedQueue != null && queue == expectedQueue &&
            votedField == FieldSystem.instance && votedRoom == TogetherManager.ActiveLobby;

        internal static void Started() => expectedQueue = null;
    }
}
