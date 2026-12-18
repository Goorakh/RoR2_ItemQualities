using RoR2;

namespace ItemQualities.Items
{
    public sealed class IncreaseHealingQualityBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.IncreaseHealing;

        private float _healTimer;

        protected override void OnEnable()
        {
            _healTimer = 0f;
        }

        protected override void OnDisable()
        {
            bodyExtraStats.IncreaseHealingPreImmunityIndicator = false;
        }

        public void FixedUpdate(float delta)
        {
            bool isImmunityActive = body.HasBuff(RoR2Content.Buffs.Immune);

            bool hasAnyStoredHealingEnergy = bodyExtraStats.IncreaseHealingStoredEnergy >= 1f / 30f;

            if (!isImmunityActive)
            {
                _healTimer -= delta;

                if (_healTimer < 0)
                {
                    _healTimer = 10;

                    if (hasAnyStoredHealingEnergy)
                    {
                        body.AddTimedBuff(RoR2Content.Buffs.Immune, bodyExtraStats.IncreaseHealingStoredEnergy);
                        bodyExtraStats.IncreaseHealingStoredEnergy = 0;
                        hasAnyStoredHealingEnergy = false;
                        isImmunityActive = true;
                    }
                }
            }

            bodyExtraStats.IncreaseHealingPreImmunityIndicator = _healTimer < 2 && hasAnyStoredHealingEnergy;
        }
    }
}
