using HG;
using ItemQualities.Items;
using ItemQualities.Serialization;
using ItemQualities.Utilities.Extensions;
using RoR2;
using System;
using System.Collections.Generic;

namespace ItemQualities.SaveData
{
    internal struct DuplicatorInventoryInfo : IBinarySerializable
    {
        public static readonly DuplicatorInventoryInfo Empty = new DuplicatorInventoryInfo() { itemStacks = Array.Empty<Inventory.ItemAndStackValues>() };

        public Inventory.ItemAndStackValues[] itemStacks;

        public DuplicatorInventoryInfo(QualityDuplicatorMinionInventoryController duplicatorInventoryController)
        {
            using var _0 = ListPool<Inventory.ItemAndStackValues>.RentCollection(out List<Inventory.ItemAndStackValues> itemStacksList);

            Inventory duplicatorInventory = duplicatorInventoryController.MinionMirrorInventory;
            if (duplicatorInventory)
            {
                foreach (ItemIndex itemIndex in duplicatorInventory.itemAcquisitionOrder)
                {
                    Inventory.ItemStackValues itemStackValues = duplicatorInventory.GetItemStackValues(itemIndex);

                    if (itemStackValues.totalStacks > 0)
                    {
                        itemStacksList.Add(new Inventory.ItemAndStackValues
                        {
                            itemIndex = itemIndex,
                            stackValues = itemStackValues
                        });
                    }
                }
            }

            itemStacks = itemStacksList.Count > 0 ? itemStacksList.ToArray() : Array.Empty<Inventory.ItemAndStackValues>();
        }

        public readonly void GrantItemsTo(QualityDuplicatorMinionInventoryController duplicatorInventoryController)
        {
            Inventory.ItemAndStackValues[] itemStacks = this.itemStacks;

            duplicatorInventoryController.MinionMirrorInventory.InventoryChangedHandler(inventory =>
            {
                inventory.CleanInventory(new Inventory.CleanInventoryArgs
                {
                    cleanPermanentItemStacks = true,
                    cleanTemporaryItemStacks = true,
                    cleanRentalItemStacks = true,
                });

                foreach (Inventory.ItemAndStackValues itemStack in itemStacks)
                {
                    inventory.GiveItemPermanent(itemStack.itemIndex, itemStack.stackValues.permanentStacks);
                    inventory.GiveItemTemp(itemStack.itemIndex, itemStack.stackValues.temporaryStacksValue);
                    inventory.GiveItemRented(itemStack.itemIndex, itemStack.stackValues.rentalStacks);
                }
            });
        }

        public readonly void Serialize(SerializerContext context)
        {
            context.WritePackedUInt32((uint)itemStacks.Length);
            for (int i = 0; i < itemStacks.Length; i++)
            {
                context.Write(itemStacks[i]);
            }
        }

        public void Deserialize(DeserializerContext context)
        {
            uint itemStackCount = context.ReadPackedUInt32();
            itemStacks = itemStackCount > 0 ? new Inventory.ItemAndStackValues[itemStackCount] : Array.Empty<Inventory.ItemAndStackValues>();
            for (int i = 0; i < itemStackCount; i++)
            {
                itemStacks[i] = context.ReadItemAndStackValues();
            }
        }
    }
}
