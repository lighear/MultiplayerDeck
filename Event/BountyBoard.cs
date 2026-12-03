using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MultiplayerDeck
{
    public enum Bounty { FirstKill, ThreeCasters, FocusFire, StandFirm, NoGreenHp, EmptyHand, SpareMana, LateFinisher, TwoDebuffs, ThreeDebuffs, DoubleKill,
        BasicEveryTurn, FullRecovery, HandOverflow, HeavyHit }

    [Serializable]
    public sealed class BountyTicket : CustomValue
    {
        public string Board, Reward;
        public Bounty Job;
        public int Slot;
        public bool Finished, Success;
    }

    public sealed class BountyOffer
    {
        public Bounty Job;
        public string Reward;
        public ulong Owner;
        public bool Complete;
    }

    public sealed class BountyBoardState : EventState
    {
        public BountyOffer[] Offers;
    }

    public sealed class BountyBoard : NetworkEventPanel
    {
        private static readonly Dictionary<Bounty, int> RewardTiers = new Dictionary<Bounty, int>
        {
            { Bounty.FirstKill, 1 }, { Bounty.ThreeCasters, 0 }, { Bounty.FocusFire, 1 },
            { Bounty.StandFirm, 0 }, { Bounty.NoGreenHp, 2 }, { Bounty.EmptyHand, 2 },
            { Bounty.SpareMana, 2 }, { Bounty.LateFinisher, 4 }, { Bounty.TwoDebuffs, 1 },
            { Bounty.ThreeDebuffs, 4 }, { Bounty.DoubleKill, 3 }, { Bounty.BasicEveryTurn, 1 },
            { Bounty.FullRecovery, 2 }, { Bounty.HandOverflow, 3 }, { Bounty.HeavyHit, 2 }
        };
        internal static BountyTicket Ticket => PlayData.TSavedata?.GetCustomValue<BountyTicket>();
        protected override int ItemSlots => 0;
        protected override string Description => Loc.Text("MD_Bounty_Rules");
        public override bool IsFinished(EventState shared) => ((BountyBoardState)shared).Offers?.All(o => o.Complete) == true;

        public override bool Advance(EventState shared)
        {
            var board = (BountyBoardState)shared;
            if (board.Offers != null) return false;
            var pool = RewardTiers.Keys.ToList();
            int count = Mathf.Clamp(TogetherManager.players.Count, 2, 4) + 2;
            board.Offers = new BountyOffer[count];
            for (int i = 0; i < count; i++)
            {
                int pick = UnityEngine.Random.Range(0, pool.Count);
                var job = pool[pick];
                pool.RemoveAt(pick);
                board.Offers[i] = new BountyOffer { Job = job, Reward = PlayData.GetEquipRandom(RewardTiers[job], true, null) };
            }
            return true;
        }

        public override void EventOpen() => Refresh();
        private bool rewardsShown;
        private int revision = -1;
        private bool lastPending;
        private BountyTicket lastTicket;
        protected override void Refresh()
        {
            var board = (BountyBoardState)State;
            var ticket = Ticket;
            var offers = board.Offers;
            if (revision == board.Revision && Pending == lastPending && ticket == lastTicket) return;
            revision = board.Revision;
            lastPending = Pending;
            lastTicket = ticket;
            EnsureRows(offers?.Length ?? 0);
            for (int i = 0; i < MyUI.ButtonList.Count; i++)
            {
                var offer = offers != null && i < offers.Length ? offers[i] : null;
                if (offer == null) { Option(i, "", false, false); continue; }
                string condition = Loc.Text("MD_Bounty_Desc_" + offer.Job);
                string label = offer.Complete ? Loc.Format("MD_Bounty_Completed", condition) :
                    offer.Owner != 0 ? Loc.Format("MD_Bounty_Reserved", condition, RelayRoulette.PlayerName(offer.Owner)) :
                    condition;
                Option(i, label, CanChoose(offer, i, ticket));
                if (!rewardsShown) ShowReward(i, offer.Reward);
                var caption = MyUI.ButtonTexts[i];
                caption.ForceMeshUpdate();
                var tooltip = MyUI.ButtonTooltips[i];
                tooltip.TooltipString = label;
                tooltip.enabled = caption.isTextOverflowing || caption.isTextTruncated;
            }
            rewardsShown = offers != null;
            Explain(Description);
        }

        private void EnsureRows(int count)
        {
            while (MyUI.ButtonList.Count < count)
            {
                int slot = MyUI.ButtonList.Count;
                var button = UnityEngine.Object.Instantiate(MyUI.OriginalButton, MyUI.ButtonTrans).GetComponent<UnityEngine.UI.Button>();
                MyUI.ButtonList.Add(button);
                MyUI.ButtonTexts.Add(button.GetComponentInChildren<TMPro.TextMeshProUGUI>(true));
                MyUI.ButtonTooltips.Add(button.GetComponent<SimpleTooltip>());
                button.onClick.AddListener(() => Click(slot));
            }
        }

        private void ShowReward(int row, string key)
        {
            var button = MyUI.ButtonList[row];
            // ClickDelay unconditionally re-enables even locked rows after 0.15 s.
            button.GetComponent<ClickDelay>().enabled = false;
            var preview = new GameObject("Bounty reward", typeof(RectTransform), typeof(InventoryManager));
            var rect = (RectTransform)preview.transform;
            rect.SetParent(button.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(28f, 0f);
            rect.sizeDelta = Vector2.one * 60f;
            rect.localScale = Vector3.one * 0.78f;
            var inventory = preview.GetComponent<InventoryManager>();
            inventory.Align = preview;
            inventory.ItemView = true;
            inventory.CreateInven(new List<ItemBase> { ItemBase.GetItem(key) });
            var slot = rect.GetChild(0).GetComponent<ItemSlot>();
            slot.MyManager = inventory;
            ((RectTransform)slot.transform).sizeDelta = Vector2.one * 60f;
            var label = MyUI.ButtonTexts[row];
            var buttonRect = (RectTransform)button.transform;
            // The vanilla label sizes itself to its text. Bound it to the clickable
            // area so a reservation suffix wraps before reaching the reward slot.
            label.autoSizeTextContainer = false;
            var fitter = label.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            if (fitter != null) fitter.enabled = false;
            var layout = label.GetComponent<UnityEngine.UI.LayoutElement>() ?? label.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            layout.ignoreLayout = true;
            var captionRect = label.rectTransform;
            captionRect.SetParent(buttonRect, false);
            captionRect.anchorMin = Vector2.zero;
            captionRect.anchorMax = Vector2.one;
            captionRect.localScale = Vector3.one;
            captionRect.offsetMin = new Vector2(16f, 4f);
            captionRect.offsetMax = new Vector2(-16f, -4f);
            label.enableWordWrapping = true;
            label.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = 13;
            label.enableAutoSizing = true;
        }

        private bool CanChoose(BountyOffer offer, int slot, BountyTicket ticket)
        {
            if (offer.Complete) return false;
            if (ticket == null) return offer.Owner == 0;
            return !ticket.Finished && ticket.Board == NetworkEventSession.Tile.InstanceId &&
                ticket.Slot == slot && offer.Owner == Self;
        }

        protected override void Choose(int slot)
        {
            var offers = ((BountyBoardState)State).Offers;
            var ticket = Ticket;
            if (Pending || offers == null || slot < 0 || slot >= offers.Length || !CanChoose(offers[slot], slot, ticket)) return;
            Submit(ticket == null ? "take" : "cancel", slot: slot);
        }

        internal override string RejectionMessage => Loc.Text("MD_Bounty_ChoiceChanged");

        public override bool Transact(EventState shared, ulong player, EventRequest request, EventReceipt receipt)
        {
            var offers = ((BountyBoardState)shared).Offers;
            if (offers == null || request.Slot < 0 || request.Slot >= offers.Length) return false;
            var offer = offers[request.Slot];
            if (offer.Complete) return false;
            if (request.Action == "take")
            {
                if (offer.Owner != 0 || offers.Any(o => o.Owner == player)) return false;
                offer.Owner = player;
                return true;
            }
            if (offer.Owner != player || (request.Action != "cancel" && request.Action != "success" && request.Action != "failed")) return false;
            if (request.Action == "success")
            {
                receipt.Grant = EventItem.Pack(ItemBase.GetItem(offer.Reward));
                receipt.RewardWindow = true;
                offer.Complete = true;
            }
            offer.Owner = 0;
            return true;
        }

        public override void Accepted(LocalEventState local, EventRequest request)
        {
            if (request.Action == "take")
            {
                var offer = ((BountyBoardState)NetworkEventSession.State).Offers[request.Slot];
                PlayData.TSavedata.AddCustomValue(new BountyTicket { Board = NetworkEventSession.Tile.InstanceId,
                    Slot = request.Slot, Job = offer.Job, Reward = offer.Reward });
            }
            else if (Ticket is BountyTicket ticket && ticket.Board == NetworkEventSession.Tile.InstanceId && ticket.Slot == request.Slot)
                PlayData.TSavedata.CustomValues.Remove(ticket);
        }

        internal static void SettleTicket()
        {
            if (!MultiplayerDeck_Plugin.IsMultiplayer || FieldSystem.instance == null || StageSystem.instance?.Map == null ||
                BattleSystem.instance != null || PartyInventory.InvenM == null || TogetherManager.currentUser == null) return;
            var ticket = Ticket;
            if (ticket == null || !ticket.Finished || NetworkEventSession.Pending) return;
            if (ticket.Board == NetworkEventSession.Tile?.InstanceId)
                NetworkEventSession.Submit(ticket.Success ? "success" : "failed", slot: ticket.Slot);
            else
            {
                // A player can leave the floor with an accepted contract. Its reward travels in their run save.
                if (ticket.Success) NetworkEventSession.Deliver(ItemBase.GetItem(ticket.Reward), true);
                PlayData.TSavedata.CustomValues.Remove(ticket);
            }
        }
    }
}
