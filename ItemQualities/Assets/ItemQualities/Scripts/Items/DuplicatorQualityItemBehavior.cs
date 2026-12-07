using ItemQualities.Utilities;
using RoR2;

namespace ItemQualities.Items
{
    public sealed class DuplicatorQualityItemBehavior : QualityItemBodyBehavior
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.Duplicator;

        private QualityDuplicatorMinionInventoryController _minionInventoryController;

        protected override void OnEnable()
        {
            _minionInventoryController = QualityDuplicatorMinionInventoryController.EnsureMinionInventoryControllerServer(body.master);
            PickupHooks.OnPickupGlobalServer += onPickupGlobalServer;
        }

        protected override void OnDisable()
        {
            PickupHooks.OnPickupGlobalServer -= onPickupGlobalServer;
            _minionInventoryController = null;
        }

        private void onPickupGlobalServer(in PickupDef.GrantContext context)
        {
            if (!ReferenceEquals(context.body, body))
                return;

            // Ignore printed or non-permanent items
            if (context.controller.Duplicated || context.controller.pickup.isTempItem || context.controller.pickup.isRental)
                return;

            PickupDef pickupDef = PickupCatalog.GetPickupDef(context.pickup.pickupIndex);
            if (pickupDef == null)
                return;

            ItemIndex sharedItemIndex = Duplicator.GetItemToShare(pickupDef.itemIndex);
            if (sharedItemIndex == ItemIndex.None)
                return;

            ref readonly ItemQualityCounts duplicatorCounts = ref stacks;

            float itemShareChance = (duplicatorCounts.UncommonCount * 15f) +
                                    (duplicatorCounts.RareCount * 30f) +
                                    (duplicatorCounts.EpicCount * 50f) +
                                    (duplicatorCounts.LegendaryCount * 80f);

            int itemShareStackCount = RollUtil.GetOverflowRoll(itemShareChance, body.master, false);
            if (itemShareStackCount > 0)
            {
                _minionInventoryController.GiveItemToMinionsServer(context.position, sharedItemIndex, itemShareStackCount);
            }
        }
    }
}
