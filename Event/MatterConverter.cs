using System;
using System.Collections.Generic;
using System.Linq;
using GameDataEditor;
using DarkTonic.MasterAudio;

namespace MultiplayerDeck
{
    public sealed class ConverterState : EventState
    {
        public long Gold;
    }

    public sealed class MatterConverter : NetworkEventPanel
    {
        private static readonly string[] Categories = { "MD_MatterConverter_Potion", "MD_MatterConverter_Key", "MD_MatterConverter_Relic", "MD_MatterConverter_Equipment" };
        private static readonly string[] Tiers = { "MD_MatterConverter_Common", "MD_MatterConverter_Uncommon", "MD_MatterConverter_Rare", "MD_MatterConverter_Heroic", "MD_MatterConverter_Legendary" };
        private int category, tier;
        private ItemBase[] choices;
        protected override string Description => Loc.Text("MD_MatterConverter_Description");

        public override void EventOpen() => Refresh();

        private static IEnumerable<ItemBase> Pool(int category, int tier)
        {
            if (category == 1)
            {
                yield return ItemBase.GetItem(GDEItemKeys.Item_Misc_Item_Key);
                yield break;
            }
            foreach (var item in PlayData.ALLITEMLIST)
            {
                if (item == null || item.GetOff || item.GetLock || item.GetNoDrop) continue;
                if (category == 0 && item is Item_Potions || category == 2 && item is Item_Passive ||
                    category == 3 && item is Item_Equip && item.ItemClassNum == tier)
                    if (item.Price() > 0) yield return item;
            }
        }

        private static int? MistRate
        {
            get
            {
                var mist = PlayData.TSavedata.bMist;
                if (mist == null || mist.Level <= 0) return null;
                return mist.RuleChange.StorePricePer;
            }
        }

        private static long RedemptionPrice(int value, int? mistRate)
        {
            decimal surcharge = mistRate.HasValue ? (decimal)value * mistRate.Value / 100m : 100m;
            return (long)Math.Ceiling((value + surcharge) / 100m) * 100;
        }

        private long minPrice, maxPrice;
        private int? lastMistRate;
        protected override void Refresh()
        {
            int? rate = MistRate;
            if (choices == null || rate != lastMistRate)
            {
                lastMistRate = rate;
                choices = Pool(category, tier).ToArray();
                minPrice = choices.Length == 0 ? 0 : choices.Min(i => RedemptionPrice(i.Price(), rate));
                maxPrice = choices.Length == 0 ? 0 : choices.Max(i => RedemptionPrice(i.Price(), rate));
            }
            var input = MyInven.InventoryItems.FirstOrDefault();
            long gold = ((ConverterState)State).Gold;
            string cost = minPrice == maxPrice ? minPrice.ToString() : minPrice + "–" + maxPrice;
            Option(0, input == null ? Loc.Text("MD_MatterConverter_Convert") : Loc.Format("MD_MatterConverter_ConvertGain", input.Price()), input != null && input.Price() >= 0);
            Option(1, Loc.Format("MD_MatterConverter_Category", Loc.Text(Categories[category])), true);
            Option(2, Loc.Format("MD_MatterConverter_Quality", Loc.Text(Tiers[tier])), true, category == 3);
            Option(3, choices.Length == 0 ? Loc.Text("MD_MatterConverter_Empty") : Loc.Format("MD_MatterConverter_Redeem", Loc.Text(Categories[category]), cost),
                choices.Length > 0 && gold >= minPrice);
            Explain(Description + "\n" + Loc.Format("MD_MatterConverter_Balance", gold));
        }

        protected override void Choose(int button)
        {
            switch (button)
            {
                case 0:
                    var item = MyInven.InventoryItems.FirstOrDefault();
                    if (item != null) SubmitItem("sell", item, MyInven, single: true);
                    break;
                case 1: category = (category + 1) % Categories.Length; choices = null; break;
                case 2: tier = (tier + 1) % Tiers.Length; choices = null; break;
                case 3: Submit("buy", key: category.ToString(), slot: tier); break;
            }
            Refresh();
        }

        public override void Accepted(LocalEventState local, EventRequest request)
        {
            if (request.Action == "sell") MasterAudio.PlaySound("Midas");
            if (request.Action == "buy") MasterAudio.PlaySound("VendingMachineHandle");
        }

        public override bool Transact(EventState shared, ulong player, EventRequest request, EventReceipt receipt)
        {
            var state = (ConverterState)shared;
            if (request.Action == "sell" && request.Item?.Data.Stack == 1)
            {
                int value = request.Item.Restore().Price();
                if (value < 0) return false;
                state.Gold = checked(state.Gold + value);
                return true;
            }
            if (request.Action != "buy" || !int.TryParse(request.Key, out int group) ||
                group < 0 || group >= Categories.Length || request.Slot < 0 || request.Slot >= Tiers.Length) return false;
            int? rate = MistRate;
            var available = Pool(group, request.Slot)
                .Select(item => new { Item = item, Cost = RedemptionPrice(item.Price(), rate) })
                .Where(option => option.Cost <= state.Gold).ToArray();
            if (available.Length == 0) return false;
            var result = available[UnityEngine.Random.Range(0, available.Length)];
            receipt.Grant = EventItem.Pack(ItemBase.GetItem(result.Item.itemkey));
            receipt.RewardWindow = true;
            state.Gold -= result.Cost;
            return true;
        }
    }
}
