using ItemQualities.Utilities.Extensions;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class TeleportOnLowHealthQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.TeleportOnLowHealth;

        private int _maxCharges;
        private float _chargeInterval;

        private float _barrierTimer;

        protected override void OnEnable()
        {
            _barrierTimer = 0f;
            calculateCharges();
        }

        public void FixedUpdate(float delta)
        {
            if (body.healthComponent.alive && body.healthComponent.barrier > 0f)
            {
                _barrierTimer += delta;
                if (_barrierTimer >= _chargeInterval)
                {
                    _barrierTimer -= _chargeInterval;

                    if (body.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.TeleportOnLowHealthOrbCharge).TotalQualityCount < _maxCharges)
                    {
                        body.AddUnmanagedBuff(ItemQualitiesContent.BuffQualityGroups.TeleportOnLowHealthOrbCharge.GetBuffIndex(stacks.HighestQuality));
                    }
                }
            }
        }

        protected override void OnStacksChanged()
        {
            calculateCharges();

            QualityTier qualityTier = stacks.HighestQuality;

            if (qualityTier != QualityTier.None)
            {
                body.ConvertQualityBuffsToTier(ItemQualitiesContent.BuffQualityGroups.TeleportOnLowHealthOrbCharge, qualityTier);
            }
        }

        private void calculateCharges()
        {
            ref readonly ItemQualityCounts stacks = ref base.stacks;

            QualityTier qualityTier = stacks.HighestQuality;

            int maxCharges;
            switch (qualityTier)
            {
                case QualityTier.None:
                    maxCharges = 0;
                    break;
                case QualityTier.Uncommon:
                    maxCharges = 2;
                    break;
                case QualityTier.Rare:
                    maxCharges = 5;
                    break;
                case QualityTier.Epic:
                    maxCharges = 10;
                    break;
                case QualityTier.Legendary:
                    maxCharges = 20;
                    break;
                default:
                    Log.Warning($"Quality tier {qualityTier} is not implemented");
                    maxCharges = 0;
                    break;
            }

            _maxCharges = maxCharges;

            _chargeInterval = 10f * Mathf.Pow(1f - 0.10f, stacks.UncommonCount) *
                                    Mathf.Pow(1f - 0.30f, stacks.RareCount) *
                                    Mathf.Pow(1f - 0.50f, stacks.EpicCount) *
                                    Mathf.Pow(1f - 0.75f, stacks.LegendaryCount);
        }
    }
}
