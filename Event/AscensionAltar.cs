using System;
using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    public sealed class AltarState : EventState
    {
        public Dictionary<ulong, EventItem> Equipment = new Dictionary<ulong, EventItem>();
        // Offers contains confirmed tiers, including contributions from older saves.
        public Dictionary<ulong, int> Offers = new Dictionary<ulong, int>();
        public Dictionary<ulong, string> Rewards = new Dictionary<ulong, string>();
    }

    public sealed class AscensionAltar : NetworkEventPanel
    {
        private SharedEventGrid grid;
        private ulong[] seats = new ulong[0];
        private int revision = -1;
        protected override string Description => "所有玩家各放入一件装备，全员确认后重铸。若所有装备品质相同，则重铸为更高一阶品质的装备。";

        public override void EventOpen()
        {
            grid = new SharedEventGrid(this);
            Refresh();
        }

        protected override void Refresh()
        {
            var state = (AltarState)State;
            var members = TogetherManager.players.OrderBy(p => p.steamUser.m_SteamID).ToArray();
            if (!grid.Dragging && (revision != state.Revision || !seats.SequenceEqual(members.Select(p => p.steamUser.m_SteamID))))
            {
                seats = members.Select(p => p.steamUser.m_SteamID).ToArray();
                var items = seats.Select(id => state.Rewards.Count == 0 && state.Equipment.TryGetValue(id, out var gear)
                    ? gear.Restore() : null).ToList();
                var labels = members.Select(p => p.userName + (state.Offers.ContainsKey(p.steamUser.m_SteamID) ? " ✓" : "")).ToArray();
                grid.Show(items, Math.Max(1, Math.Min(6, seats.Length)), labels);
                revision = state.Revision;
            }
            bool confirmed = state.Offers.ContainsKey(Self);
            Option(0, confirmed ? "撤回确认" : "确认装备", confirmed || state.Equipment.ContainsKey(Self), state.Rewards.Count == 0);
            Explain(state.Rewards.Count > 0 ? "重铸完成。" : Description + "\n已确认 " + seats.Count(state.Offers.ContainsKey) + " / " + seats.Length);
        }

        protected override void Choose(int button) => Submit(((AltarState)State).Offers.ContainsKey(Self) ? "withdraw" : "confirm");
        internal override bool Put(int slot, DragData drag) => seats[slot] == Self && drag.DragItemData.Item is Item_Equip &&
            !((AltarState)State).Equipment.ContainsKey(Self) && ((AltarState)State).Rewards.Count == 0 &&
            SubmitItem("place", drag.DragItemData.Item, null, cursor: drag);

        internal override string DragKey(int slot)
        {
            var state = (AltarState)State;
            return seats[slot] == Self && state.Rewards.Count == 0 && !state.Offers.ContainsKey(Self) &&
                state.Equipment.ContainsKey(Self) ? "own" : null;
        }

        internal override void Take(int slot, string key, int destination)
        {
            if (key == "own" && DragKey(slot) != null) Submit("remove", destination: destination);
        }

        internal override void QuickMove(ItemBase item)
        {
            int slot = MyInven.InventoryItems.IndexOf(item);
            if (slot >= 0) { Take(slot, DragKey(slot), -1); return; }
            if (item is Item_Equip && !((AltarState)State).Equipment.ContainsKey(Self))
                SubmitItem("place", item, item.MyManager);
        }

        public override bool Transact(EventState shared, ulong player, EventRequest request, EventReceipt receipt)
        {
            var state = (AltarState)shared;
            if (state.Rewards.Count != 0) return false;
            switch (request.Action)
            {
                case "place":
                    if (state.Equipment.ContainsKey(player) || state.Offers.ContainsKey(player) ||
                        !(request.Item?.Restore() is Item_Equip)) return false;
                    state.Equipment.Add(player, request.Item);
                    return true;
                case "withdraw":
                    return state.Offers.Remove(player);
                case "remove":
                    if (state.Offers.ContainsKey(player) || !state.Equipment.TryGetValue(player, out receipt.Grant)) return false;
                    return state.Equipment.Remove(player);
                case "restore":
                    // Older versions kept the equipped item on its owner's side until settlement.
                    if (state.Equipment.ContainsKey(player) || !state.Offers.ContainsKey(player) ||
                        !(request.ReferenceItem?.Restore() is Item_Equip)) return false;
                    state.Equipment[player] = request.ReferenceItem;
                    return true;
                case "confirm":
                    if (state.Offers.ContainsKey(player) || !state.Equipment.TryGetValue(player, out var item)) return false;
                    int tier = item.Restore().ItemClassNum;
                    var confirmed = new Dictionary<ulong, int>(state.Offers) { [player] = tier };
                    var members = TogetherManager.players.Select(p => p.steamUser.m_SteamID).Distinct().ToArray();
                    if (members.All(confirmed.ContainsKey))
                    {
                        bool promote = members.All(id => confirmed[id] == tier);
                        state.Rewards = members.ToDictionary(id => id,
                            id => PlayData.GetEquipRandom(Math.Min(4, confirmed[id] + (promote ? 1 : 0))));
                    }
                    state.Offers = confirmed;
                    return true;
                default:
                    return false;
            }
        }

        public override void Accepted(LocalEventState local, EventRequest request)
        {
            if (request.Action == "place" || request.Action == "offer") local.ReservedItem = request.Item;
            if (request.Action == "remove") local.ReservedItem = null;
        }

        public override bool SettleLocal(EventState shared, LocalEventState local)
        {
            var state = (AltarState)shared;
            if (local.ReservedItem == null) return false;
            if (state.Rewards.Count != 0)
            {
                bool rewarded = state.Rewards.TryGetValue(Self, out string reward);
                NetworkEventSession.Deliver(rewarded ? ItemBase.GetItem(reward) : local.ReservedItem.Restore(), rewarded);
                local.ReservedItem = null;
                return true;
            }
            if (!state.Equipment.ContainsKey(Self) && local.Pending == null)
            {
                if (state.Offers.ContainsKey(Self))
                    NetworkEventSession.Submit("restore", reference: local.ReservedItem);
                else
                {
                    // A withdrawal already acknowledged by an older host returned the item locally.
                    NetworkEventSession.Deliver(local.ReservedItem.Restore(), false);
                    local.ReservedItem = null;
                    return true;
                }
            }
            return false;
        }
    }
}
