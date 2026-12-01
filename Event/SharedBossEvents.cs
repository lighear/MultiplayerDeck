using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    [Flags]
    public enum BossEventKind { None = 0, Sword = 1, Inquisition = 2, Popcorn = 4 }

    [Serializable]
    public sealed class BossEventProgress : CustomValue
    {
        public int Stage;
        public string Map;
        public BossEventKind Activated, Rewarded;
        public bool BossStarted;
    }

    public sealed class BossEventMessage : NetworkMessage
    {
        public int Stage, Generation;
        public string Map;
        public BossEventKind Activated;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Stage); w.Write(Generation); w.Write(Map); w.Write((byte)Activated);
        }
        public override void Deserialize(BinaryReader r)
        {
            Stage = r.ReadInt32(); Generation = r.ReadInt32(); Map = r.ReadString(); Activated = (BossEventKind)r.ReadByte();
        }
        public override void Handle(RemotePlayer sender) => SharedBossEvents.Receive(sender, this);
    }

    internal static class SharedBossEvents
    {
        private static float nextSync, nextReward;
        internal static bool ChoosingBoss { get; private set; }
        private const BossEventKind EquipmentEvents = BossEventKind.Sword | BossEventKind.Inquisition;
        private static string MapKey => StageSystem.instance?.Map?.StageData?.Key;
        private static BossEventKind Kind(RandomEventBaseScript script) => script is RE_SwordSanctuary ? BossEventKind.Sword :
            script is RE_TheInquisition ? BossEventKind.Inquisition :
            script is RE_PopcornGirl ? BossEventKind.Popcorn : BossEventKind.None;

        private static BossEventProgress Current(bool create = false, string map = null)
        {
            var save = PlayData.TSavedata;
            string key = map ?? MapKey;
            if (!MultiplayerDeck_Plugin.IsMultiplayer || save == null || string.IsNullOrEmpty(key)) return null;
            var entry = save.CustomValues.OfType<BossEventProgress>().FirstOrDefault(p => p.Stage == save.StageNum && p.Map == key);
            if (entry != null) return entry;
            if (!create) return null;
            entry = new BossEventProgress { Stage = save.StageNum, Map = key };
            save.AddCustomValue(entry);
            return entry;
        }

        private static void Activate(BossEventProgress entry, BossEventKind added)
        {
            entry.Activated |= added;
            if ((added & BossEventKind.Popcorn) != 0) SetPopcorn(entry.Map);
            if (!entry.BossStarted && !PlayData.TSavedata.BossClear)
            {
                if ((added & BossEventKind.Sword) != 0) PlayData.TSavedata.SwordSanctuary = true;
                if ((added & BossEventKind.Inquisition) != 0) PlayData.TSavedata.TheInquisition = true;
            }
        }

        internal static bool HasPopcorn => PlayData.TSavedata?.GetCustomValue<PlayDataCV_PopcornGirl>() is PlayDataCV_PopcornGirl marker &&
            marker.MapKey == PlayData.TSavedata.NowStageMapKey;

        internal static void PreparePopcorn()
        {
            string map = PlayData.TSavedata.NowStageMapKey;
            var entry = Current(true, map);
            if (entry == null) return;
            entry.Activated |= BossEventKind.Popcorn;
            SetPopcorn(map);
        }

        private static void SetPopcorn(string map)
        {
            var save = PlayData.TSavedata;
            var marker = save.GetCustomValue<PlayDataCV_PopcornGirl>();
            if (marker == null) save.AddCustomValue(new PlayDataCV_PopcornGirl { MapKey = map });
            else marker.MapKey = map;
        }

        private static void Send(BossEventProgress entry)
        {
            MessageDispatcher.Send(new BossEventMessage { Stage = entry.Stage, Generation = StageMapTransfer.CurrentGeneration,
                Map = entry.Map, Activated = entry.Activated });
            nextSync = Time.unscaledTime + 3f;
        }

        internal static void Receive(RemotePlayer sender, BossEventMessage message)
        {
            if (!MultiplayerDeck_Plugin.IsMultiplayer || sender == null || !TogetherManager.players.Any(p => p.IsUser(sender.steamUser)) ||
                string.IsNullOrEmpty(message.Map) || message.Map != MapKey || PlayData.TSavedata?.StageNum != message.Stage ||
                message.Generation != StageMapTransfer.CurrentGeneration ||
                message.Activated == 0 || (message.Activated & ~(EquipmentEvents | BossEventKind.Popcorn)) != 0) return;
            var entry = Current(true);
            var added = message.Activated & ~entry.Activated;
            if (added == 0) return;
            Activate(entry, added);
            if (MultiplayerDeck_Plugin.IsLobbyOwner) Send(entry);
            var ui = UnityEngine.Object.FindObjectOfType<RandomEventUI>();
            if (ui != null && (Kind(ui.MainScript) & added) != 0) CloseClaimedChoice(ui.MainScript);
        }

        internal static void Tick()
        {
            if (!MultiplayerDeck_Plugin.IsMultiplayer || PlayData.TSavedata == null || MapKey == null) return;
            if (Time.unscaledTime >= nextSync)
            {
                nextSync = Time.unscaledTime + 3f;
                var entry = Current();
                if (entry != null && entry.Activated != 0) Send(entry);
            }
            if (Time.unscaledTime < nextReward) return;
            nextReward = Time.unscaledTime + 0.5f;
            foreach (var entry in PlayData.TSavedata.CustomValues.OfType<BossEventProgress>())
            {
                var pending = entry.Activated & EquipmentEvents & ~entry.Rewarded;
                if (pending == 0) continue;
                // A player can be settling another event when the room activates this one.
                if (BattleSystem.instance != null || FieldSystem.instance == null || FieldBattleLaunch.ChoiceOpen()) return;
                var kind = (pending & BossEventKind.Sword) != 0 ? BossEventKind.Sword : BossEventKind.Inquisition;
                var key = kind == BossEventKind.Sword ? GDEItemKeys.Item_Equip_ForestSword_0 : GDEItemKeys.Item_Equip_Torch_FanaticBoss;
                Give(entry, kind, ItemBase.GetItem(key));
                return;
            }
        }

        private static void Give(BossEventProgress entry, BossEventKind kind, ItemBase item)
        {
            if (entry != null && (entry.Rewarded & kind) != 0) return;
            InventoryManager.Reward(item);
            if (entry != null) entry.Rewarded |= kind;
        }

        private static void NativeReward(ItemBase item)
        {
            var kind = item.itemkey == GDEItemKeys.Item_Equip_ForestSword_0 ? BossEventKind.Sword : BossEventKind.Inquisition;
            Give(Current(), kind, item);
        }

        private static void CloseClaimedChoice(RandomEventBaseScript script, bool bossCleared = false)
        {
            // ChangeDesc can transfer leftover preview items to the player's bag.
            if (script is RE_SwordSanctuary && script.MyInven.InventoryItems.FirstOrDefault()?.itemkey == GDEItemKeys.Item_Equip_ForestSword_0)
                script.MyInven.DelItem(0);
            script.ChangeDesc(script.MainData.OrderStrings[bossCleared ? 1 : 0], true);
            script.MyUI.MainEventObject?.Useless();
        }

        [HarmonyPatch]
        private static class ActivateEvent
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(RE_SwordSanctuary), "UseButton1");
                yield return AccessTools.Method(typeof(RE_TheInquisition), "UseButton1");
                yield return AccessTools.Method(typeof(RE_PopcornGirl), "UseButton1");
            }
            private static bool Prefix(RandomEventBaseScript __instance)
            {
                if (!MultiplayerDeck_Plugin.IsMultiplayer) return true;
                if (PlayData.TSavedata.BossClear && !(__instance is RE_PopcornGirl)) { CloseClaimedChoice(__instance, true); return false; }
                var entry = Current(true);
                if (entry == null) return true;
                var kind = Kind(__instance);
                if ((entry.Activated & kind) != 0) { CloseClaimedChoice(__instance); return false; }
                Activate(entry, kind);
                Send(entry);
                return true;
            }
        }

        [HarmonyPatch]
        private static class AlreadyClaimed
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(RE_SwordSanctuary), nameof(RandomEventBaseScript.EventOpen));
                yield return AccessTools.DeclaredMethod(typeof(RandomEventBaseScript), nameof(RandomEventBaseScript.EventOpen));
            }
            private static void Postfix(RandomEventBaseScript __instance)
            {
                var kind = Kind(__instance);
                if (kind != 0 && ((Current()?.Activated ?? 0) & kind) != 0) CloseClaimedChoice(__instance);
            }
        }

        [HarmonyPatch]
        private static class OriginalReward
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(RE_SwordSanctuary), "UseButton1");
                yield return AccessTools.Method(typeof(RE_TheInquisition), "OnlyEvent");
                // The quest version awards its torch in a dialogue-end callback.
                foreach (var method in AccessTools.GetDeclaredMethods(typeof(RE_TheInquisition)))
                    if (method.Name.StartsWith("<Co_DelayQuest>", StringComparison.Ordinal)) yield return method;
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return instructions.MethodReplacer(AccessTools.Method(typeof(InventoryManager), nameof(InventoryManager.Reward), new[] {typeof(ItemBase)}),
                    AccessTools.Method(typeof(SharedBossEvents), nameof(NativeReward)));
            }
        }

        [HarmonyPatch(typeof(StageSystem), nameof(StageSystem.BossEnter))]
        private static class BossEntrance
        {
            private static void Postfix(ref IEnumerator __result)
            {
                if (MultiplayerDeck_Plugin.IsMultiplayer) __result = Track(__result);
            }
            private static IEnumerator Track(IEnumerator routine)
            {
                while (true)
                {
                    ChoosingBoss = true;
                    try { if (!routine.MoveNext()) yield break; }
                    finally { ChoosingBoss = false; }
                    yield return routine.Current;
                }
            }
        }

        internal static string ResolveBoss(string original)
        {
            var entry = Current();
            if (entry == null || entry.BossStarted || PlayData.TSavedata.BossClear) return original;
            if ((entry.Activated & BossEventKind.Sword) != 0) return GDEItemKeys.EnemyQueue_Queue_DorchiX;
            if ((entry.Activated & BossEventKind.Inquisition) != 0) return GDEItemKeys.EnemyQueue_Queue_FanaticBoss;
            return original;
        }

        internal static void EncounterStarted(string queue)
        {
            if (queue != GDEItemKeys.EnemyQueue_Queue_DorchiX && queue != GDEItemKeys.EnemyQueue_Queue_FanaticBoss) return;
            var entry = Current(true);
            if (entry == null) return;
            entry.BossStarted = true;
            PlayData.TSavedata.SwordSanctuary = false;
            // Vanilla consumes TheInquisition in the victory coroutine.
        }
    }
}
