using ItemQualities.Utilities.Extensions;
using RoR2;

namespace ItemQualities.Items
{
    public sealed class EnergizedOnEquipmentUseItemBehavior : QualityItemBodyBehavior
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.EnergizedOnEquipmentUse;

        protected override void OnDisable()
        {
            if (body.inventory && body.inventory.GetItemCountEffective(RoR2Content.Items.EnergizedOnEquipmentUse) > 0)
            {
                body.ConvertAllBuffsToQualityTier(ItemQualitiesContent.BuffQualityGroups.Energized, QualityTier.None);
            }
            else
            {
                body.RemoveAllQualityBuffs(ItemQualitiesContent.BuffQualityGroups.Energized);
            }
        }

        protected override void OnStacksChanged()
        {
            body.ConvertAllBuffsToQualityTier(ItemQualitiesContent.BuffQualityGroups.Energized, stacks.HighestQuality);
        }
    }
}
