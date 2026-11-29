using System;
using System.Collections.Generic;
using System.Linq;
using GameDataEditor;

namespace MultiplayerDeck
{
    public sealed class ConverterState : EventState
    {
        public long Gold;
    }

    public sealed class MatterConverter : NetworkEventPanel
    {
        private static readonly string[] Categories = { "药水", "钥匙", "遗物", "装备" };
        private static readonly string[] Tiers = { "普通", "高级", "稀有", "英雄", "传说" };
        private int category, tier;
        private ItemBase[] choices;
        protected override string Description => "可将道具按照价值转化为转换器点数，转换器点数由所有玩家共享，可使用转换器点数兑换随机道具。";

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

        private static int Price(ItemBase item)
        {
            int value = item.Price();
            return value + (int)Misc.PerToNum(value, PlayData.TSavedata.bMist?.RuleChange.StorePricePer ?? 0);
        }

        private int minPrice, maxPrice, mist = int.MinValue;
        protected override void Refresh()
        {
            int rate = PlayData.TSavedata.bMist?.RuleChange.StorePricePer ?? 0;
            if (choices == null || rate != mist)
            {
                mist = rate;
                choices = Pool(category, tier).ToArray();
                minPrice = choices.Length == 0 ? 0 : choices.Min(Price);
                maxPrice = choices.Length == 0 ? 0 : choices.Max(Price);
            }
            var input = MyInven.InventoryItems.FirstOrDefault();
            long gold = ((ConverterState)State).Gold;
            string cost = minPrice == maxPrice ? minPrice.ToString() : minPrice + "–" + maxPrice;
            Option(0, input == null ? "转换" : "转换　+" + input.Price() + "点数", input != null && input.Price() >= 0);
            Option(1, "兑换类别：" + Categories[category] + "，点击可切换", true);
            Option(2, "装备品质：" + Tiers[tier] + "，点击可切换", true, category == 3);
            Option(3, choices.Length == 0 ? "没有可兑换物品" : "兑换" + Categories[category] + "（消耗" + cost + "点数）",
                choices.Length > 0 && gold >= minPrice);
            Explain(Description + "\n当前点数：" + gold);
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
            var available = Pool(group, request.Slot).Where(i => Price(i) <= state.Gold).ToArray();
            if (available.Length == 0) return false;
            var result = available[UnityEngine.Random.Range(0, available.Length)];
            receipt.Grant = EventItem.Pack(ItemBase.GetItem(result.itemkey));
            receipt.RewardWindow = true;
            state.Gold -= Price(result);
            return true;
        }
    }
}
