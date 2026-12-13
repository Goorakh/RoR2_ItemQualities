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

        public void FixedUpdate(float delta)
        {
            if (body.HasBuff(RoR2Content.Buffs.Immune))
                return;

            _healTimer -= delta;
            
            if (_healTimer < 2)
            {
                bodyExtraStats.IncreaseHealingPreImmunityIndicator = true;

                if (_healTimer < 0)
                {
                    _healTimer = 10;

                    bodyExtraStats.IncreaseHealingPreImmunityIndicator = false;
                    if (bodyExtraStats.IncreaseHealingStoredEnergy >= 1f / 60f)
                    {
                        body.AddTimedBuff(RoR2Content.Buffs.Immune, bodyExtraStats.IncreaseHealingStoredEnergy);
                        bodyExtraStats.IncreaseHealingStoredEnergy = 0;
                    }
                }
            }
        }
    }
}
