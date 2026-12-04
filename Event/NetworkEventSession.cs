using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using Newtonsoft.Json;
using UnityEngine;

namespace MultiplayerDeck
{
    public sealed class EventRequest
    {
        public int Number;
        public string Action, Key;
        public EventItem Item;
        public int Slot = -1, Destination = -1;
        public string EquipCharacter;
    }

    public sealed class EventReceipt
    {
        public int Number;
        public bool Accepted, RewardWindow;
        public EventItem Grant;
    }

    public class EventState
    {
        public int Revision;
        public Dictionary<ulong, EventReceipt> Receipts = new Dictionary<ulong, EventReceipt>();
    }

    public sealed class LocalEventState
    {
        public int Number;
        public EventRequest Pending;
        [JsonProperty("Offering")]
        public EventItem ReservedItem;
        public FusionPart FusionOffering;
    }

    internal sealed class EventMessage : NetworkMessage
    {
        public string Instance, Body;
        public bool Snapshot;
        public int Revision;
        public override void Serialize(BinaryWriter w) { w.Write(Instance); w.Write(Snapshot); w.Write(Revision); w.Write(Body); }
        public override void Deserialize(BinaryReader r)
        {
            if (r.BaseStream.Length > 4 * 1024 * 1024) throw new InvalidDataException("Event packet too large");
            Instance = r.ReadString(); Snapshot = r.ReadBoolean(); Revision = r.ReadInt32(); Body = r.ReadString();
        }
        public override void Handle(RemotePlayer sender) => NetworkEventSession.Receive(sender, this);
    }

    internal static class NetworkEventSession
    {
        private static HexMap map;
        private static ILobby room;
        private static MapTile site;
        internal static NetworkEventTile Tile => site?.Info.Type as NetworkEventTile;
        internal static EventState State;
        private static LocalEventState local;
        private static NetworkEventRegistry.Entry entry;
        private static float retry;
        internal static string Notice;
        internal static bool Pending => local?.Pending != null;
        internal static ulong Self => TogetherManager.currentUser.steamUser.m_SteamID;

        internal static void Bind()
        {
            var next = StageSystem.instance?.Map;
            if (map == next && room == TogetherManager.ActiveLobby) return;
            NetworkEventPanel.Close();
            map = next;
            room = TogetherManager.ActiveLobby;
            site = room == null ? null : map?.EventTileList.FirstOrDefault(t => t.Info.Type is NetworkEventTile);
            entry = null;
            if (Tile != null) NetworkEventRegistry.Entries.TryGetValue(Tile.EventId, out entry);
            State = ReadState(Tile?.SharedState);
            local = Read<LocalEventState>(Tile?.LocalState);
            Notice = "";
            retry = 0;
        }

        private static T Read<T>(string json) where T : new() =>
            string.IsNullOrEmpty(json) ? new T() : JsonConvert.DeserializeObject<T>(json);

        private static EventState ReadState(string json)
        {
            var type = entry?.StateType ?? typeof(EventState);
            return (EventState)(string.IsNullOrEmpty(json) ? Activator.CreateInstance(type) : JsonConvert.DeserializeObject(json, type));
        }

        internal static void Tick()
        {
            Bind();
            BountyBoard.SettleTicket();
            SkillFusion.OfferLearning();
            if (Tile == null || TogetherManager.currentUser == null || PartyInventory.InvenM == null) return;
            if (room.IsOwner() && entry?.Rules?.Advance(State) == true)
            {
                RecordState();
                BroadcastState();
            }
            ApplyReceipt();
            if (entry?.Rules?.IsFinished(State) == true) HideFinishedMarker();
            if (Time.unscaledTime < retry || (!Pending && local.ReservedItem == null && local.FusionOffering == null && !NetworkEventPanel.Visible)) return;
            retry = Time.unscaledTime + 1f;
            if (!room.IsOwner() || Pending) SendRequest();
        }

        private static void HideFinishedMarker()
        {
            // MiniHex.SightUpdate consults Eventend when the map is revealed or rebuilt.
            Tile.Eventend = true;
            var miniMap = FieldSystem.instance?.MiniMap;
            if (miniMap == null || miniMap.NowMap != map) return;
            Hide(miniMap.MapImages);
            Hide(miniMap.TeleportMap?.MapImages);

            void Hide(MiniHex[,] cells)
            {
                var cell = cells?[(int)site.Pos.x, (int)site.Pos.y];
                // The map can be closed on this peer while a teammate finishes the event.
                if (cell != null && cell.MyTile == site && cell.gameObject.activeSelf)
                    cell.gameObject.SetActive(false);
            }
        }

        internal static bool Submit(string action, string key = null, ItemBase deposit = null, int slot = -1,
            int destination = -1, InventoryManager inventory = null, bool single = false, DragData cursor = null,
            string equipCharacter = null)
        {
            if (Tile == null || Pending) return false;
            var request = new EventRequest { Number = local.Number + 1, Action = action, Key = key,
                Slot = slot, Destination = destination, EquipCharacter = equipCharacter };
            if (deposit != null)
            {
                if (inventory == null) inventory = PartyInventory.InvenM;
                int index = inventory.InventoryItems.IndexOf(deposit);
                if (cursor == null && index < 0) return false;
                if (cursor != null && (ItemObject.itemBeingDragged != cursor || cursor.DragItemData.Item != deposit)) return false;
                request.Item = EventItem.Pack(deposit);
                if (cursor != null)
                {
                    // Vanilla already detached the item from its source slot in OnBeginDrag.
                    ItemObject.itemBeingDragged = null;
                    UnityEngine.Object.Destroy(cursor.DragObject);
                }
                else if (single)
                {
                    request.Item.Data.Stack = 1;
                    inventory.DelItemStack(index);
                }
                else inventory.DelItem(index);
            }
            local.Pending = request;
            SaveLocal();
            retry = Time.unscaledTime + 1f;
            SendRequest();
            return true;
        }

        private static void SendRequest()
        {
            if (room.IsOwner()) Handle(Self, local.Pending);
            else MessageDispatcher.Send(new EventMessage { Instance = Tile.InstanceId, Revision = State.Revision,
                Body = local.Pending == null ? "" : JsonConvert.SerializeObject(local.Pending) });
        }

        internal static void Receive(RemotePlayer sender, EventMessage message)
        {
            Bind();
            if (Tile == null || Tile.InstanceId != message.Instance || sender == null ||
                !TogetherManager.players.Any(p => p.steamUser == sender.steamUser)) return;
            if (room.IsOwner() && !message.Snapshot)
            {
                if (message.Body == "" && message.Revision == State.Revision) return;
                Handle(sender.steamUser.m_SteamID, message.Body == "" ? null : Read<EventRequest>(message.Body));
            }
            else if (!room.IsOwner() && message.Snapshot && sender.IsUser(room.ownerID))
            {
                if (message.Revision <= State.Revision) return;
                var incoming = ReadState(message.Body);
                if (incoming.Revision < State.Revision) return;
                State = incoming;
                Tile.SharedState = message.Body;
                ApplyReceipt();
            }
        }

        private static void Handle(ulong player, EventRequest request)
        {
            State.Receipts.TryGetValue(player, out var previous);
            if (request != null && request.Number == (previous?.Number ?? 0) + 1)
            {
                var receipt = new EventReceipt { Number = request.Number };
                try
                {
                    bool validItem = request.Item == null || (request.Item.Data.Stack > 0 && !string.IsNullOrEmpty(request.Item.Data.Key));
                    receipt.Accepted = validItem && entry?.Rules != null && entry.Rules.Transact(State, player, request, receipt);
                }
                catch (Exception e) { Debug.LogException(e); }
                State.Receipts[player] = receipt;
                RecordState();
            }
            BroadcastState();
            ApplyReceipt();
        }

        private static void RecordState()
        {
            State.Revision++;
            Tile.SharedState = JsonConvert.SerializeObject(State);
        }

        private static void BroadcastState()
        {
            MessageDispatcher.Send(new EventMessage { Instance = Tile.InstanceId, Snapshot = true, Revision = State.Revision,
                Body = Tile.SharedState ?? "{}" });
        }

        private static void ApplyReceipt()
        {
            if (TogetherManager.currentUser == null || PartyInventory.InvenM == null) return;
            var request = local.Pending;
            if (request != null && State.Receipts.TryGetValue(Self, out var receipt) && receipt.Number == request.Number)
            {
                EventItem delivery = receipt.Accepted ? receipt.Grant : request.Item;
                if (receipt.Accepted) entry?.Rules?.Accepted(local, request);
                if (delivery != null) Deliver(delivery.Restore(), receipt.Accepted && receipt.RewardWindow, request.Destination,
                    receipt.Accepted ? request.EquipCharacter : null);
                local.Number = request.Number;
                local.Pending = null;
                Notice = receipt.Accepted ? "" : entry?.Rules?.RejectionMessage ?? Loc.Text("MD_NetworkEventSession_TransactionFailed");
                SaveLocal();
            }
            if (entry?.Rules != null && entry.Rules.SettleLocal(State, local)) SaveLocal();
        }

        internal static bool CanEquip(CharEquipInven gear, int slot, ItemBase item)
        {
            return gear != null && !gear.ItemView && item is Item_Equip && gear.Info != null &&
                PlayData.TSavedata.Party.Contains(gear.Info) && gear.InventoryItems == gear.Info.Equip &&
                slot >= 0 && slot < gear.InventoryItems.Count && gear.InventoryItems[slot] == null && !gear.OnDropSlot(item);
        }

        internal static void Deliver(ItemBase item, bool rewardWindow, int destination = -1, string equipCharacter = null)
        {
            var bag = PartyInventory.InvenM;
            if (!rewardWindow)
            {
                if (equipCharacter != null)
                {
                    var gear = FieldSystem.instance?.PartyWindow?.FirstOrDefault(w => w != null && w.Info?.KeyData == equipCharacter)?.MyInven;
                    if (CanEquip(gear, destination, item) && gear.AddNewItem(destination, item))
                    {
                        if (UIManager.inst.CharstatUI.activeInHierarchy) UIManager.inst.CharstatUI.GetComponent<CharStatV4>().UpdateCharEquip();
                        return;
                    }
                    // The slot may have changed while the host processed the withdrawal.
                    destination = -1;
                }
                if (destination >= 0 && destination < bag.InventoryItems.Count && bag.InventoryItems[destination] == null &&
                    !item.OutInventory && bag.AddNewItem(destination, item)) return;
                if (bag.AddNewItem(item)) return;
            }
            InventoryManager.Reward(item);
        }

        [HarmonyLib.HarmonyPatch(typeof(FieldSystem), nameof(FieldSystem.StageStart))]
        private static class Depart
        {
            private static void Prefix()
            {
                if (Tile == null || PlayData.TSavedata?.IsLoaded == true || local?.ReservedItem == null || map != StageSystem.instance?.Map ||
                    room != TogetherManager.ActiveLobby || PartyInventory.InvenM == null) return;
                ApplyReceipt();
                if (local.ReservedItem == null) return;
                Deliver(local.ReservedItem.Restore(), false);
                local.ReservedItem = null;
                SaveLocal();
            }
        }

        private static void SaveLocal() => Tile.LocalState = JsonConvert.SerializeObject(local);
    }
}
