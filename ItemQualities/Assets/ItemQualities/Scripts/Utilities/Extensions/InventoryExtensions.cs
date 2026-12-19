using RoR2;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ItemQualities.Utilities.Extensions
{
    public static class InventoryExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [Obsolete("Use GetItemCountsTotal instead")]
        public static ItemQualityCounts CalculateEffectiveItemStacks(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex)
        {
            return inventory.GetItemCountsTotal(itemGroupIndex);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [Obsolete("Use GetItemCountsTotal instead")]
        public static ItemQualityCounts CalculateEffectiveItemStacks(this Inventory inventory, ItemQualityGroup itemGroup)
        {
            return inventory.GetItemCountsTotal(itemGroup);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ItemQualityCounts GetItemCountsTotal(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex)
        {
            return inventory.GetItemCountsTotal(QualityCatalog.GetItemQualityGroup(itemGroupIndex));
        }

        public static ItemQualityCounts GetItemCountsTotal(this Inventory inventory, ItemQualityGroup itemGroup)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return ItemQualityCounts.zero;

            int baseItemCount = inventory.GetItemCountTotal(itemGroup.BaseItemIndex);
            int uncommonItemCount = inventory.GetItemCountTotal(itemGroup.UncommonItemIndex);
            int rareItemCount = inventory.GetItemCountTotal(itemGroup.RareItemIndex);
            int epicItemCount = inventory.GetItemCountTotal(itemGroup.EpicItemIndex);
            int legendaryItemCount = inventory.GetItemCountTotal(itemGroup.LegendaryItemIndex);

            return new ItemQualityCounts(baseItemCount, uncommonItemCount, rareItemCount, epicItemCount, legendaryItemCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ItemQualityCounts GetItemCountsEffective(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex)
        {
            return inventory.GetItemCountsEffective(QualityCatalog.GetItemQualityGroup(itemGroupIndex));
        }

        public static ItemQualityCounts GetItemCountsEffective(this Inventory inventory, ItemQualityGroup itemGroup)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return ItemQualityCounts.zero;

            int uncommonItemCount = inventory.GetItemCountEffective(itemGroup.UncommonItemIndex);
            int rareItemCount = inventory.GetItemCountEffective(itemGroup.RareItemIndex);
            int epicItemCount = inventory.GetItemCountEffective(itemGroup.EpicItemIndex);
            int legendaryItemCount = inventory.GetItemCountEffective(itemGroup.LegendaryItemIndex);

            // We need the actual number of the base item in the inventory here, undo additional effective item counts from higher qualities
            int baseItemCount = inventory.GetItemCountEffective(itemGroup.BaseItemIndex) - uncommonItemCount - rareItemCount - epicItemCount - legendaryItemCount;

            return new ItemQualityCounts(baseItemCount, uncommonItemCount, rareItemCount, epicItemCount, legendaryItemCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ItemQualityCounts GetItemCountsPermanent(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex)
        {
            return inventory.GetItemCountsPermanent(QualityCatalog.GetItemQualityGroup(itemGroupIndex));
        }

        public static ItemQualityCounts GetItemCountsPermanent(this Inventory inventory, ItemQualityGroup itemGroup)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return ItemQualityCounts.zero;

            int baseItemCount = inventory.GetItemCountPermanent(itemGroup.BaseItemIndex);
            int uncommonItemCount = inventory.GetItemCountPermanent(itemGroup.UncommonItemIndex);
            int rareItemCount = inventory.GetItemCountPermanent(itemGroup.RareItemIndex);
            int epicItemCount = inventory.GetItemCountPermanent(itemGroup.EpicItemIndex);
            int legendaryItemCount = inventory.GetItemCountPermanent(itemGroup.LegendaryItemIndex);

            return new ItemQualityCounts(baseItemCount, uncommonItemCount, rareItemCount, epicItemCount, legendaryItemCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void GiveItemsPermanent(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex, in ItemQualityCounts counts)
        {
            inventory.GiveItemsPermanent(QualityCatalog.GetItemQualityGroup(itemGroupIndex), counts);
        }

        public static void GiveItemsPermanent(this Inventory inventory, ItemQualityGroup itemGroup, in ItemQualityCounts counts)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return;

            inventory.GiveItemPermanent(itemGroup.BaseItemIndex, counts.BaseItemCount);
            inventory.GiveItemPermanent(itemGroup.UncommonItemIndex, counts.UncommonCount);
            inventory.GiveItemPermanent(itemGroup.RareItemIndex, counts.RareCount);
            inventory.GiveItemPermanent(itemGroup.EpicItemIndex, counts.EpicCount);
            inventory.GiveItemPermanent(itemGroup.LegendaryItemIndex, counts.LegendaryCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ItemQualityCounts GetItemCountsRented(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex)
        {
            return inventory.GetItemCountsRented(QualityCatalog.GetItemQualityGroup(itemGroupIndex));
        }

        public static ItemQualityCounts GetItemCountsRented(this Inventory inventory, ItemQualityGroup itemGroup)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return ItemQualityCounts.zero;

            int baseItemCount = inventory.GetItemCountRented(itemGroup.BaseItemIndex);
            int uncommonItemCount = inventory.GetItemCountRented(itemGroup.UncommonItemIndex);
            int rareItemCount = inventory.GetItemCountRented(itemGroup.RareItemIndex);
            int epicItemCount = inventory.GetItemCountRented(itemGroup.EpicItemIndex);
            int legendaryItemCount = inventory.GetItemCountRented(itemGroup.LegendaryItemIndex);

            return new ItemQualityCounts(baseItemCount, uncommonItemCount, rareItemCount, epicItemCount, legendaryItemCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void GiveItemsRented(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex, in ItemQualityCounts counts)
        {
            inventory.GiveItemsRented(QualityCatalog.GetItemQualityGroup(itemGroupIndex), counts);
        }

        public static void GiveItemsRented(this Inventory inventory, ItemQualityGroup itemGroup, in ItemQualityCounts counts)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return;

            inventory.GiveItemRented(itemGroup.BaseItemIndex, counts.BaseItemCount);
            inventory.GiveItemRented(itemGroup.UncommonItemIndex, counts.UncommonCount);
            inventory.GiveItemRented(itemGroup.RareItemIndex, counts.RareCount);
            inventory.GiveItemRented(itemGroup.EpicItemIndex, counts.EpicCount);
            inventory.GiveItemRented(itemGroup.LegendaryItemIndex, counts.LegendaryCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ItemQualityCounts GetItemCountsTemp(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex)
        {
            return inventory.GetItemCountsTemp(QualityCatalog.GetItemQualityGroup(itemGroupIndex));
        }

        public static ItemQualityCounts GetItemCountsTemp(this Inventory inventory, ItemQualityGroup itemGroup)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return ItemQualityCounts.zero;

            int baseItemCount = inventory.GetItemCountTemp(itemGroup.BaseItemIndex);
            int uncommonItemCount = inventory.GetItemCountTemp(itemGroup.UncommonItemIndex);
            int rareItemCount = inventory.GetItemCountTemp(itemGroup.RareItemIndex);
            int epicItemCount = inventory.GetItemCountTemp(itemGroup.EpicItemIndex);
            int legendaryItemCount = inventory.GetItemCountTemp(itemGroup.LegendaryItemIndex);

            return new ItemQualityCounts(baseItemCount, uncommonItemCount, rareItemCount, epicItemCount, legendaryItemCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TempItemQualityCounts GetTempItemsDecayValue(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex)
        {
            return inventory.GetTempItemsDecayValue(QualityCatalog.GetItemQualityGroup(itemGroupIndex));
        }

        public static TempItemQualityCounts GetTempItemsDecayValue(this Inventory inventory, ItemQualityGroup itemGroup)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return TempItemQualityCounts.zero;

            float baseDecayValue = inventory.GetTempItemDecayValue(itemGroup.BaseItemIndex);
            float uncommonDecayValue = inventory.GetTempItemDecayValue(itemGroup.UncommonItemIndex);
            float rareDecayValue = inventory.GetTempItemDecayValue(itemGroup.RareItemIndex);
            float epicDecayValue = inventory.GetTempItemDecayValue(itemGroup.EpicItemIndex);
            float legendaryDecayValue = inventory.GetTempItemDecayValue(itemGroup.LegendaryItemIndex);

            return new TempItemQualityCounts(baseDecayValue, uncommonDecayValue, rareDecayValue, epicDecayValue, legendaryDecayValue);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TempItemQualityCounts GetTempItemsRawValue(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex)
        {
            return inventory.GetTempItemsRawValue(QualityCatalog.GetItemQualityGroup(itemGroupIndex));
        }

        public static TempItemQualityCounts GetTempItemsRawValue(this Inventory inventory, ItemQualityGroup itemGroup)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return TempItemQualityCounts.zero;

            float baseRawValue = inventory.GetTempItemRawValue(itemGroup.BaseItemIndex);
            float uncommonRawValue = inventory.GetTempItemRawValue(itemGroup.UncommonItemIndex);
            float rareRawValue = inventory.GetTempItemRawValue(itemGroup.RareItemIndex);
            float epicRawValue = inventory.GetTempItemRawValue(itemGroup.EpicItemIndex);
            float legendaryRawValue = inventory.GetTempItemRawValue(itemGroup.LegendaryItemIndex);

            return new TempItemQualityCounts(baseRawValue, uncommonRawValue, rareRawValue, epicRawValue, legendaryRawValue);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void GiveItemsTemp(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex, in TempItemQualityCounts counts)
        {
            inventory.GiveItemsTemp(QualityCatalog.GetItemQualityGroup(itemGroupIndex), counts);
        }

        public static void GiveItemsTemp(this Inventory inventory, ItemQualityGroup itemGroup, in TempItemQualityCounts counts)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return;

            inventory.GiveItemTemp(itemGroup.BaseItemIndex, counts.BaseItemCount);
            inventory.GiveItemTemp(itemGroup.UncommonItemIndex, counts.UncommonCount);
            inventory.GiveItemTemp(itemGroup.RareItemIndex, counts.RareCount);
            inventory.GiveItemTemp(itemGroup.EpicItemIndex, counts.EpicCount);
            inventory.GiveItemTemp(itemGroup.LegendaryItemIndex, counts.LegendaryCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ItemQualityCounts GetItemCountsChanneled(this Inventory inventory, ItemQualityGroupIndex itemGroupIndex)
        {
            return inventory.GetItemCountsChanneled(QualityCatalog.GetItemQualityGroup(itemGroupIndex));
        }

        public static ItemQualityCounts GetItemCountsChanneled(this Inventory inventory, ItemQualityGroup itemGroup)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (!itemGroup)
                return ItemQualityCounts.zero;

            int baseItemCount = inventory.GetItemCountChanneled(itemGroup.BaseItemIndex);
            int uncommonItemCount = inventory.GetItemCountChanneled(itemGroup.UncommonItemIndex);
            int rareItemCount = inventory.GetItemCountChanneled(itemGroup.RareItemIndex);
            int epicItemCount = inventory.GetItemCountChanneled(itemGroup.EpicItemIndex);
            int legendaryItemCount = inventory.GetItemCountChanneled(itemGroup.LegendaryItemIndex);

            return new ItemQualityCounts(baseItemCount, uncommonItemCount, rareItemCount, epicItemCount, legendaryItemCount);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Inventory.ItemStackValues GetItemStackValues(this Inventory inventory, ItemDef itemDef)
        {
            return inventory.GetItemStackValues(itemDef ? itemDef.itemIndex : ItemIndex.None);
        }

        public static Inventory.ItemStackValues GetItemStackValues(this Inventory inventory, ItemIndex itemIndex)
        {
            int permanentCount = inventory.GetItemCountPermanent(itemIndex);
            float tempValue = inventory.GetTempItemRawValue(itemIndex);
            int rentalCount = inventory.GetItemCountRented(itemIndex);

            return new Inventory.ItemStackValues
            {
                permanentStacks = permanentCount,
                temporaryStacksValue = tempValue,
                rentalStacks = rentalCount,
                totalStacks = permanentCount + Mathf.CeilToInt(tempValue) + rentalCount,
            };
        }

        public static bool HasAtLeastXTotalQualityItemsOfTierForPurchase(this Inventory inventory, ItemTier itemTier, int x)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (inventory.inventoryDisabled)
                return false;

            if (x <= 0)
                return true;

            ItemMask itemBlacklist = ItemMask.Rent();
            try
            {
                foreach (ItemIndex itemIndex in inventory.permanentItemStacks.GetNonZeroIndicesSpan())
                {
                    bool isValidItem =
                        QualityCatalog.GetQualityTier(itemIndex) != QualityTier.None;

                    if (!isValidItem || inventory.IsItemDisabled(itemIndex))
                    {
                        itemBlacklist.Add(itemIndex);
                    }
                }

                return inventory.HasAtLeastXTotalRemovablePermanentItemsOfTier(itemTier, x, itemBlacklist);
            }
            finally
            {
                ItemMask.Return(itemBlacklist);
            }
        }

        public static bool HasAtLeastXTotalNonQualityItemsOfTierForPurchase(this Inventory inventory, ItemTier itemTier, int x)
        {
            if (!inventory)
                throw new ArgumentNullException(nameof(inventory));

            if (inventory.inventoryDisabled)
                return false;

            if (x <= 0)
                return true;

            ItemMask itemBlacklist = ItemMask.Rent();
            try
            {
                foreach (ItemIndex itemIndex in inventory.permanentItemStacks.GetNonZeroIndicesSpan())
                {
                    bool isValidItem =
                        QualityCatalog.GetQualityTier(itemIndex) == QualityTier.None ||
                        QualityCatalog.FindItemQualityGroupIndex(itemIndex) == ItemQualitiesContent.ItemQualityGroups.RegeneratingScrap.GroupIndex;

                    if (!isValidItem || inventory.IsItemDisabled(itemIndex))
                    {
                        itemBlacklist.Add(itemIndex);
                    }
                }

                return inventory.HasAtLeastXTotalRemovablePermanentItemsOfTier(itemTier, x, itemBlacklist);
            }
            finally
            {
                ItemMask.Return(itemBlacklist);
            }
        }

        internal static int AddAsPickupsToListFixed(this in Inventory.ItemAndStackValues itemAndStackValues, List<UniquePickup> dest)
        {
            int prevCount = dest.Count;
            int addedCount = itemAndStackValues.AddAsPickupsToList(dest);

            bool containsRental = false;
            for (int i = 0; i < addedCount; i++)
            {
                if (dest[prevCount + i].isRental)
                {
                    containsRental = true;
                    break;
                }
            }

            int rentalStacks = 0;

            // In case this is fixed, don't double count rental items
            if (!containsRental)
            {
                // AddAsPickupsToList ignores rental items.....

                PickupIndex pickupIndex = PickupCatalog.FindPickupIndex(itemAndStackValues.itemIndex);

                rentalStacks = itemAndStackValues.stackValues.rentalStacks;
                for (int i = 0; i < rentalStacks; i++)
                {
                    dest.Add(new UniquePickup
                    {
                        pickupIndex = pickupIndex,
                        isRental = true,
                    });
                }
            }

            return addedCount + rentalStacks;
        }
    }
}
