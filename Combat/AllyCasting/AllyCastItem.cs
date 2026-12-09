using System.Linq;
using GameDataEditor;
using MultiplayerDeck.Network.Messages;

namespace MultiplayerDeck
{
    internal static class AllyCastItem
    {
        internal static Item_SkillBase Selected(BattleSystem battle)
        {
            if (!battle.TargetSelecting || !(battle.UseingItem is Item_SkillBase item) ||
                item.SkillData?.Key != BattleSyncManager.GetSkillKey(battle.SelectedSkill) ||
                item.MyManager?.InventoryItems.Contains(item) != true) return null;

            if (item is Item_Potions && item.StackCount > 0 &&
                (SaveManager.Difficalty != 2 || battle.AllyTeam.UsedPotionNum < battle.AllyTeam.MaxPotionNum)) return item;
            return item is Item_Active active && active.itemkey == GDEItemKeys.Item_Active_ShadowPriest_Thurible &&
                active.ChargeNow > 0 ? item : null;
        }

        internal static Skill Rebuild(AllyCastMessage inquiry, BattleTeam team)
        {
            bool thurible = inquiry.ItemKey == GDEItemKeys.Item_Active_ShadowPriest_Thurible;
            var data = thurible ? new GDEItem_ActiveData(inquiry.ItemKey).BattleUse :
                new GDEItem_PotionsData(inquiry.ItemKey).BattleUse;
            if (data == null || string.IsNullOrEmpty(data.Key) || data.Key == "null") return null;
            var original = new Skill();
            original.Init(data, team.DummyChar, team);
            var skill = original.CloneSkill();
            skill.FreeUse = true;
            if (thurible)
            {
                var effect = skill.AllExtendeds.OfType<SkillExtended_ShadowPriest_Thurible>().Single();
                effect.SkillBasePlus.Target_BaseHeal = effect.HealNum = inquiry.ThuribleHeal;
            }
            return skill;
        }
    }
}
