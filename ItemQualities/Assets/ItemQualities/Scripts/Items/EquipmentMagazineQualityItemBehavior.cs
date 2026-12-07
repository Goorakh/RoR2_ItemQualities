using ItemQualities.Utilities;
using RoR2;

namespace ItemQualities.Items
{
    public sealed class EquipmentMagazineQualityItemBehavior : QualityItemBodyBehavior
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.EquipmentMagazine;

        protected override void OnEnable()
        {
            EquipmentSlot.onServerEquipmentActivatedDetailed += onEquipmentActivated;
        }

        protected override void OnDisable()
        {
            EquipmentSlot.onServerEquipmentActivatedDetailed -= onEquipmentActivated;
        }

        private void onEquipmentActivated(EquipmentSlot equipmentSlot, EquipmentIndex equipmentIndex, in EquipmentLocation location)
        {
            if (body.equipmentSlot != equipmentSlot || equipmentIndex == EquipmentIndex.None)
                return;

            ref readonly ItemQualityCounts equipmentMagazine = ref stacks;

            float freeRestockChance = (10f * equipmentMagazine.UncommonCount) +
                                      (20f * equipmentMagazine.RareCount) +
                                      (35f * equipmentMagazine.EpicCount) +
                                      (60f * equipmentMagazine.LegendaryCount);

            if (RollUtil.CheckRoll(Util.ConvertAmplificationPercentageIntoReductionPercentage(freeRestockChance), body.master, false))
            {
                body.inventory.RestockEquipmentCharges(location, 1);
            }
        }
    }
}
