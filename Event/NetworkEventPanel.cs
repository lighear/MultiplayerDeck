using System.Collections.Generic;
using System.Linq;
using GameDataEditor;
using HarmonyLib;
using UnityEngine;

namespace MultiplayerDeck
{
    // Each window gets its own panel. Host transactions use a separate instance without a UI.
    public abstract class NetworkEventPanel : RandomEventBaseScript
    {
        private static NetworkEventPanel current;
        internal static bool Visible => current?.MyUI != null && !current.MyUI.Destoryed;
        protected abstract string Description { get; }
        internal virtual string RejectionMessage => Loc.Text("MD_NetworkEventSession_TransactionFailed");
        protected virtual int ItemSlots => 1;
        protected EventState State => NetworkEventSession.State;
        protected bool Pending => NetworkEventSession.Pending;
        protected ulong Self => NetworkEventSession.Self;
        protected abstract void Refresh();
        protected virtual void Choose(int button) { }
        public abstract bool Transact(EventState state, ulong player, EventRequest request, EventReceipt receipt);
        public virtual bool Advance(EventState state) => false;
        public virtual bool IsFinished(EventState state) => false;
        public virtual void Accepted(LocalEventState local, EventRequest request) { }
        public virtual bool SettleLocal(EventState state, LocalEventState local) => false;

        internal static void Open(EventObject obj, NetworkEventPanel panel)
        {
            NetworkEventSession.Bind();
            if (Visible || NetworkEventSession.Tile != obj.Tile.Info.Type) return;
            var ui = UIManager.InstantiateActiveAddressable(UIManager.inst.AR_RandomEventMainUI,
                AddressableLoadManager.ManageType.None).GetComponent<RandomEventUI>();
            current = panel;
            ui.EventInit(NetworkEventRegistry.Entries[NetworkEventSession.Tile.EventId].Artwork, panel, obj);
        }

        internal static void Close()
        {
            if (Visible) current.MyUI.Delete();
            current = null;
        }

        public override void EventInit()
        {
            // GDE setters persist overrides. Only modify this window's copy.
            AccessTools.Field(typeof(GDERandomEventData), "_UseItemSlot").SetValue(MainData, ItemSlots);
            AccessTools.Field(typeof(GDERandomEventData), "_ItemSlotView").SetValue(MainData, false);
            MainData.UseButton = new List<string>();
            MainData.UseButtonTooltip = new List<string>();
            var title = NetworkEventRegistry.Entries[NetworkEventSession.Tile.EventId].Title;
            MyUI.Name.text = title.StartsWith("MD_NetworkEventMap_", System.StringComparison.Ordinal) ? Loc.Text(title) : title;
            AccessTools.Field(typeof(RandomEventUI), "TooltipText").SetValue(MyUI, Description);
            var images = new[] { MainData.MainImage_Path, MainData.MainImage_2Stage_Path, MainData.MainImage_3Stage_Path };
            int stage = PlayData.TSavedata.StageNum;
            if (string.IsNullOrEmpty(images[stage == 4 ? 2 : stage >= 2 ? 1 : 0]))
            {
                var path = images.FirstOrDefault(s => !string.IsNullOrEmpty(s));
                if (path != null) AddressableLoadManager.LoadAsyncAction(path, AddressableLoadManager.ManageType.Stage, MyUI.ObjectImage);
            }
        }

        internal static void Tick()
        {
            if (!Visible || NetworkEventSession.Tile == null) return;
            current.MyUI.DisableBack = current.Pending;
            current.MyUI.BackButton.SetActive(!current.Pending);
            current.Refresh();
        }

        protected void Explain(string text)
        {
            if (Pending) text += "\n" + Loc.Text("MD_NetworkEventPanel_WaitingForHost");
            else if (!string.IsNullOrEmpty(NetworkEventSession.Notice)) text += "\n" + NetworkEventSession.Notice;
            MyUI.NowMainString = text;
        }

        protected void Option(int index, string text, bool enabled, bool show = true)
        {
            var button = MyUI.ButtonList[index];
            button.gameObject.SetActive(show);
            button.interactable = enabled && !Pending;
            if (MyUI.ButtonTexts[index].text != text) MyUI.ButtonTexts[index].text = text;
            MyUI.ButtonTooltips[index].enabled = false;
        }

        protected bool Submit(string action, string key = null, int slot = -1, int destination = -1) =>
            NetworkEventSession.Submit(action, key, slot: slot, destination: destination);

        protected bool SubmitItem(string action, ItemBase item, InventoryManager inventory, int slot = -1,
            bool single = false, DragData cursor = null) =>
            NetworkEventSession.Submit(action, deposit: item, slot: slot, inventory: inventory, single: single, cursor: cursor);

        internal virtual bool Put(int slot, DragData drag) => false;
        internal virtual string DragKey(int slot) => null;
        internal virtual void Take(int slot, string key, int destination) { }
        internal virtual void DropOnSlot(int slot, string key, ItemSlot target)
        {
            if (target.MyManager == PartyInventory.InvenM) Take(slot, key, target.Number);
        }
        internal virtual void QuickMove(ItemBase item) { }

        [HarmonyPatch(typeof(RandomEventUI), nameof(RandomEventUI.MoveItem))]
        private static class GridNavigation
        {
            private static bool Prefix(RandomEventUI __instance, ItemBase item)
            {
                if (current?.MyUI != __instance || !current.MyInven.ItemView) return true;
                if (!current.Pending) current.QuickMove(item);
                return false;
            }
        }

        public override void UseButton1() => Click(0);
        public override void UseButton2() => Click(1);
        public override void UseButton3() => Click(2);
        public override void UseButton4() => Click(3);

        protected void Click(int index)
        {
            if (Pending || !MyUI.ButtonList[index].isActiveAndEnabled || !MyUI.ButtonList[index].interactable) return;
            Choose(index);
        }
    }
}
