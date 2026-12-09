using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeck_Plugin
    {
        [HarmonyPatch(typeof(FieldSystem), "BattleStartCo")]
        public static class BattleStartSyncPatch
        {
            [HarmonyPostfix]
            public static void Postfix(GDEEnemyQueueData QueueData, string MapKey, bool curse, string RewardKey, string Preset, bool NomalBattle, bool NoGameOver)
            {
                if(!IsMultiplayer)
                {
                    return;
                }
                FieldBattleLaunch.Announce(new BattleStartMessage { Map = MapKey, Mist = IsLobbyOwner ? BloodMistMessage.Capture() : null, QueueData = QueueData.Key, NormalBattle = NomalBattle, Cursed = curse, RewardKey = RewardKey, Preset = Preset, NoGameover = NoGameOver });
            }
        }

        [HarmonyPatch]
        public static class NextStagePrevention
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(MiniBossObject), "GoCamp");
                yield return AccessTools.Method(typeof(FieldSystem), "ReturnArkButton");
                yield return AccessTools.Method(typeof(Camp), "NextMap");
                yield return AccessTools.Method(typeof(Door), "Trigger");
                yield return AccessTools.Method(typeof(RedWall), "Enter");
                yield return AccessTools.Method(typeof(Camp), "NextMap_Master");
            }

            public static bool Prefix()
            {
                if (!IsMultiplayer)
                {
                    return true;
                }
                if (StageSyncManager.Instance.forceNextStage)
                {
                    StageSyncManager.Instance.forceNextStage = false;
                    return true;
                }
                return false;
            }
        }

        [HarmonyPatch]
        public static class ActivateNextStageVotePatch
        {
            [HarmonyPatch(typeof(ArkCode), "_Goark")]
            [HarmonyPostfix]
            public static void TrackRecruitment(ArkCode __instance, ref IEnumerator __result)
            {
                if (IsMultiplayer) __result = RoomDeparture.OpenRecruitment(__instance, __result);
            }

            [HarmonyPatch(typeof(CharSelectMainUIV2), "Init")]
            [HarmonyPostfix]
            public static void OnPickerOpened(CharSelectMainUIV2 __instance) => RoomDeparture.PickerOpened(__instance);

            [HarmonyPatch(typeof(CharSelectMainUIV2), "ReturnToArk")]
            [HarmonyPostfix]
            public static void OnReturnToArk() => RoomDeparture.ReturnFromPicker();

            [HarmonyPatch(typeof(CharSelectMainUIV2), "Co_Apply")]
            [HarmonyPostfix]
            public static void CharSelectionApply(ref IEnumerator __result)
            {
                if (IsMultiplayer) __result = AfterSelection(__result);
            }

            private static IEnumerator AfterSelection(IEnumerator selection)
            {
                while (selection.MoveNext()) yield return selection.Current;
                if (IsMultiplayer && PlayData.TSavedata?.Party?.Count > 0 &&
                    PlayData.TSavedata.StageNum == 0 && !PlayData.TSavedata.GameStarted)
                    RoomDeparture.SelectionFinished();
            }

            [HarmonyPatch(typeof(FieldSystem), "BattleEnd")]
            [HarmonyPostfix]
            public static void BattleEnd(ref IEnumerator __result)
            {
                if (!IsMultiplayer)
                {
                    return;
                }

                __result = StartNextStageVote(__result);
                IEnumerator StartNextStageVote(IEnumerator origin)
                {
                    FieldBattleLaunch.ForgetGuards();
                    FieldBattleLaunch.ReturningField = FieldSystem.instance;
                    try { yield return origin; }
                    finally { FieldBattleLaunch.ReturningField = null; }
                    VoteManager.Instance.AbortVote(VoteManager.VoteTheme.TurnEnd);
                    Debug.Log("[MultiplayerDeck] CanNextStage: " + StageSyncManager.Instance.bossClear);
                    if (StageSyncManager.Instance.bossClear)
                    {
                        VoteManager.Instance.StartVote(VoteManager.VoteTheme.NextStage);
                    }
                }
            }

            [HarmonyPatch(typeof(FieldSystem), "CampfireMap")]
            [HarmonyPostfix]
            public static void Campfire()
            {
                if (!IsMultiplayer)
                {
                    return;
                }
                VoteManager.Instance.StartVote(VoteManager.VoteTheme.NextStage);
            }

            [HarmonyPatch(typeof(RedWall), "CrimsonWallOff")]
            [HarmonyPostfix]
            public static void CrimsonWilderness()
            {
                if (!IsMultiplayer)
                {
                    return;
                }
                VoteManager.Instance.StartVote(VoteManager.VoteTheme.EnterCrimson);
            }

            [HarmonyPatch(typeof(StageCrimsonChest), "RDMainReward")]
            [HarmonyPostfix]
            public static void LeaveCrimsonWilderness()
            {
                if (!IsMultiplayer)
                {
                    return;
                }
                VoteManager.Instance.StartVote(VoteManager.VoteTheme.NextStage);
            }

            [HarmonyPatch(typeof(UseNecklaceUI), "On")]
            [HarmonyPostfix]
            public static void UltimateAzar()
            {
                if (!IsMultiplayer)
                {
                    return;
                }
                VoteManager.Instance.StartVote(VoteManager.VoteTheme.EnterAzar);
            }

            [HarmonyPatch(typeof(FieldSystem), "LoadOneSaveMap")]
            [HarmonyPostfix]
            public static void AfterLoadSave()
            {
                if (!IsMultiplayer)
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

        [HarmonyPatch]
        public static class StageMapSyncPatch
        {
            [HarmonyPatch(typeof(StageSystem), nameof(StageSystem.IsoSetEventObject))]
            [HarmonyPostfix]
            public static void RestoreGuardedSite(ref GDEFieldObjectData TempObject, HexMap hexmap, int i)
            {
                var key = StageMapTransfer.SiteKey(hexmap, hexmap.EventTileList[i]);
                if (!string.IsNullOrEmpty(key) && TempObject?.Key != key)
                    TempObject = new GDEFieldObjectData(key);
            }

            // At this point the event objects exist. Bypass only vanilla's guard/curse
            // selection block for a map received from the host, before decoration starts.
            [HarmonyPatch(typeof(StageSystem), nameof(StageSystem.InstantiateIsometric))]
            [HarmonyTranspiler]
            public static IEnumerable<CodeInstruction> RestoreRoomEncounters(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
            {
                var code = instructions.ToList();
                int loaded = code.FindIndex(i => i.LoadsField(AccessTools.Field(typeof(TempSaveData), nameof(TempSaveData.IsLoaded))));
                int curse = code.FindLastIndex(i => i.StoresField(AccessTools.Field(typeof(TileInfo), nameof(TileInfo.Cursed))));
                if (loaded < 0 || curse <= loaded || curse + 1 >= code.Count ||
                    (code[curse + 1].opcode != OpCodes.Leave && code[curse + 1].opcode != OpCodes.Leave_S))
                    throw new System.InvalidOperationException("Cannot locate StageSystem guard and curse placement");
                var vanilla = generator.DefineLabel();
                var afterPlacement = code[curse + 1].operand;
                code[loaded + 1].labels.Add(vanilla);
                code.InsertRange(loaded + 1, new[] {
                    new CodeInstruction(OpCodes.Ldarg_2),
                    CodeInstruction.Call(typeof(StageMapTransfer), nameof(StageMapTransfer.RestoreEncounters)),
                    new CodeInstruction(OpCodes.Brfalse, vanilla),
                    new CodeInstruction(OpCodes.Pop), // vanilla IsLoaded
                    new CodeInstruction(OpCodes.Br, afterPlacement)
                });
                return code;
            }

            [HarmonyPatch(typeof(HexGenerator), "GeneratorMap")]
            [HarmonyPrefix]
            public static bool ClientLoadReceivedMap(ref HexMap __result)
            {
                if (!IsMultiplayer || IsLobbyOwner)
                {
                    return true;
                }
                return !StageMapTransfer.TryLoad(ref __result);
            }

            [HarmonyPatch(typeof(FieldSystem), "StageStart")]
            [HarmonyPrefix]
            public static void UseRoomStage(ref string __0)
            {
                if (!IsMultiplayer || IsLobbyOwner) return;
                var incoming = StageMapTransfer.Incoming;
                if (incoming == null) return;
                __0 = incoming.StageKey;
                PlayData.TSavedata.StageNum = incoming.StageNum;
            }

            [HarmonyPatch(typeof(FieldSystem), "StageStart")]
            [HarmonyPostfix]
            public static void ServerSendMapAndClientLoadMapCompletion()
            {
                if (!IsMultiplayer)
                {
                    return;
                }
                if (PlayData.TSavedata?.IsLoaded == true && StageMapTransfer.Incoming == null)
                {
                    return;
                }

                if (IsLobbyOwner)
                {
                    StageMapTransfer.Publish();
                }
                else
                {
                    StageMapTransfer.ClientStageStarted();
                }

                MultiLucySkelController.InitializeRemotePlayers();
                if (StageSystem.instance?.Map?.StageData?.Key == GDEItemKeys.Stage_Stage1_1 && !PlayData.TSavedata.IsLoaded)
                    FieldBattleLaunch.SaveFieldCheckpoint();
            }
        }


        [HarmonyPatch(typeof(StageSystem), "MonsterTileDelete")]
        public static class MonsterClearPatch
        {
            [HarmonyPostfix]
            public static void Postfix(Vector2 Pos)
            {
                if (!IsMultiplayer || PurificationMessage.Clearing)
                {
                    return;
                }
                MessageDispatcher.Send(new MonsterClearMessage { X = Pos.x, Y = Pos.y });
            }
        }

        [HarmonyPatch(typeof(MonsterGuardEvent), nameof(MonsterGuardEvent.AttackMonster))]
        private static class EventGuardEncounter
        {
            private static void Prefix(MonsterGuardEvent __instance)
            {
                if (IsMultiplayer) FieldBattleLaunch.RememberGuard(__instance.MyEventObject);
            }

            private static void Postfix(MonsterGuardEvent __instance)
            {
                if (!IsMultiplayer) return;
                var tile = __instance.MyEventObject.Tile;
                MessageDispatcher.Send(new EventGuardClearMessage { X = (int)tile.Pos.x, Y = (int)tile.Pos.y,
                    Generation = StageMapTransfer.CurrentGeneration, Stage = tile.MyMap.StageData.Key });
            }
        }

        [HarmonyPatch]
        public static class BossClearPatch
        {
            [HarmonyPatch(typeof(MiniBossObject), "BossClear", MethodType.Setter)]
            [HarmonyPostfix]
            public static void MiniBossClear(bool value)
            {
                if (!IsMultiplayer)
                {
                    return;
                }

                if (value && !StageSyncManager.Instance.bossClear)
                {
                    StageSyncManager.Instance.bossClear = true;
                    MessageDispatcher.Send(new BossClearMessage());
                }
            }

            [HarmonyPatch(typeof(Stage1Events), "BossClear", MethodType.Setter)]
            [HarmonyPostfix]
            public static void BossClear(bool value)
            {
                if (!IsMultiplayer)
                {
                    return;
                }

                if (value && !StageSyncManager.Instance.bossClear)
                {
                    StageSyncManager.Instance.bossClear = true;
                    MessageDispatcher.Send(new BossClearMessage());
                }
            }
        }
    }
}
