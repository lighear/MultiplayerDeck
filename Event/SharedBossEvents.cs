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
    public enum BossEventKind { None = 0, Sword = 1, Inquisition = 2 }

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
        private const BossEventKind Both = BossEventKind.Sword | BossEventKind.Inquisition;
        private static string MapKey => StageSystem.instance?.Map?.StageData?.Key;
        private static BossEventKind Kind(RandomEventBaseScript script) => script is RE_SwordSanctuary ? BossEventKind.Sword :
            script is RE_TheInquisition ? BossEventKind.Inquisition : BossEventKind.None;

        private static BossEventProgress Current(bool create = false)
        {
            var save = PlayData.TSavedata;
            string key = MapKey;
            if (!MultiplayerDeck_Plugin.IsMultiplayer || save == null || string.IsNullOrEmpty(key)) return null;
            var entry = save.CustomValues.OfType<BossEventProgress>().FirstOrDefault(p => p.Stage == save.StageNum && p.Map == key);
            if (entry != null) return entry;
            // An older save can already contain an activated vanilla event and its local reward.
            var legacy = (save.SwordSanctuary ? BossEventKind.Sword : 0) | (save.TheInquisition ? BossEventKind.Inquisition : 0);
            if (!create && legacy == 0) return null;
            entry = new BossEventProgress { Stage = save.StageNum, Map = key, Activated = legacy, Rewarded = legacy };
            save.AddCustomValue(entry);
            return entry;
        }

        private static void Activate(BossEventProgress entry, BossEventKind added)
        {
            entry.Activated |= added;
            if (!entry.BossStarted && !PlayData.TSavedata.BossClear)
            {
                if ((added & BossEventKind.Sword) != 0) PlayData.TSavedata.SwordSanctuary = true;
                if ((added & BossEventKind.Inquisition) != 0) PlayData.TSavedata.TheInquisition = true;
            }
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
                message.Activated == 0 || (message.Activated & ~Both) != 0) return;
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
                var pending = entry.Activated & ~entry.Rewarded;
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
            }
            private static bool Prefix(RandomEventBaseScript __instance)
            {
                if (!MultiplayerDeck_Plugin.IsMultiplayer) return true;
                if (PlayData.TSavedata.BossClear) { CloseClaimedChoice(__instance, true); return false; }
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
