using System;
using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    public sealed class VaultState : EventState
    {
        // A delayed withdrawal cannot claim a replacement stack in the same cell.
        public Dictionary<string, EventItem> Slots = new Dictionary<string, EventItem>();
        public Dictionary<string, int> Positions = new Dictionary<string, int>();

        internal string[] Layout()
        {
            var cells = new string[SharedVault.Capacity];
            foreach (var pair in Positions)
                if (Slots.ContainsKey(pair.Key) && pair.Value >= 0 && pair.Value < cells.Length)
                    cells[pair.Value] = pair.Key;
            return cells;
        }
    }

    public sealed class SharedVault : NetworkEventPanel
    {
        internal const int Capacity = 18;
        private SharedEventGrid grid;
        private int revision = -1;
        private string[] cells;
        protected override string Description => Loc.Text("MD_SharedVault_Description");

        public override void EventOpen()
        {
            grid = new SharedEventGrid(this);
            Refresh();
        }

        protected override void Refresh()
        {
            var state = (VaultState)State;
            if (revision != state.Revision && !grid.Dragging)
            {
                cells = state.Layout();
                grid.Show(cells.Select(k => k == null ? null : state.Slots[k].Restore()).ToList(), 9);
                revision = state.Revision;
            }
            Explain(Description);
        }

        internal override bool Put(int slot, DragData drag) => cells[slot] == null &&
            SubmitItem("deposit", drag.DragItemData.Item, null, slot, cursor: drag);
        internal override string DragKey(int slot) => cells[slot];
        internal override void Take(int slot, string key, int destination) =>
            Submit("take", key, slot, destination);

        internal override void QuickMove(ItemBase item)
        {
            int source = MyInven.InventoryItems.IndexOf(item);
            if (source >= 0) { Take(source, cells[source], -1); return; }
            int free = Array.IndexOf(cells, null);
            if (free >= 0) SubmitItem("deposit", item, item.MyManager, free);
        }

        public override bool Transact(EventState shared, ulong player, EventRequest request, EventReceipt receipt)
        {
            var state = (VaultState)shared;
            var layout = state.Layout();
            int slot = request.Slot;
            if (slot < 0 || slot >= Capacity) return false;
            if (request.Action == "deposit" && request.Item != null && layout[slot] == null && state.Slots.Count < Capacity)
            {
                request.Item.Restore();
                string key = Guid.NewGuid().ToString("N");
                state.Slots.Add(key, request.Item);
                state.Positions[key] = slot;
                return true;
            }
            if (request.Action != "take" || request.Key == null || layout[slot] != request.Key) return false;
            receipt.Grant = state.Slots[request.Key];
            state.Slots.Remove(request.Key);
            state.Positions.Remove(request.Key);
            return true;
        }
    }
}
