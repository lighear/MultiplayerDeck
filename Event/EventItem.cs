using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
using GameDataEditor;
using HarmonyLib;

namespace MultiplayerDeck
{
    public sealed class EventItem
    {
        public Data_Item Data;
        public int ChargeLeft;
        public string Equipment;

        private static XmlSerializer equipmentSerializer;
        private static XmlSerializer EquipmentSerializer
        {
            get
            {
                if (equipmentSerializer == null)
                {
                    var types = (Type[])AccessTools.Field(typeof(SaveManager), "PassiveCharTypes").GetValue(SaveManager.savemanager);
                    equipmentSerializer = new XmlSerializer(typeof(Item_Equip), types.Where(t =>
                        typeof(EquipBase).IsAssignableFrom(t) && !t.IsAbstract).Distinct().ToArray());
                }
                return equipmentSerializer;
            }
        }

        public static EventItem Pack(ItemBase item)
        {
            var result = new EventItem { Data = TempSaveData.ItemToData(item) };
            if (item is Item_Active active) result.ChargeLeft = active.ChargeLeftBattle;
            if (item is Item_Equip equip)
            {
                using (var writer = new StringWriter())
                {
                    EquipmentSerializer.Serialize(writer, equip);
                    result.Equipment = writer.ToString();
                }
            }
            return result;
        }

        public ItemBase Restore()
        {
            if (Equipment != null)
            {
                using (var reader = XmlReader.Create(new StringReader(Equipment),
                    new XmlReaderSettings { MaxCharactersInDocument = 262144, DtdProcessing = DtdProcessing.Prohibit }))
                {
                    var equip = (Item_Equip)EquipmentSerializer.Deserialize(reader);
                    if (equip.itemkey != Data.Key) throw new InvalidDataException("Equipment key mismatch");
                    return TempSaveData.EquipLoad(equip);
                }
            }
            ItemBase item = Data.Skill ? ItemBase.GetItem(new GDESkillData(Data.IsSkill)) : ItemBase.GetItem(Data.Key);
            item.StackCount = Data.Stack;
            if (item is Item_Active active)
            {
                active._ChargeNow = Data.ChargeNow;
                active.ChargeLeftBattle = ChargeLeft;
            }
            if (item is Item_Passive passive)
            {
                passive.UseStackNum = Data.ChargeNow;
                passive.IsUseStack = Data.UseStack;
            }
            return item;
        }
    }
}
