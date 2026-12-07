using ItemQualities.Utilities.Extensions;
using RoR2;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class ShieldBoosterQualityItemBehavior : QualityItemBodyBehavior
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.ShieldBooster;

        private float _boosterFraction;

        protected override void OnEnable()
        {
            bodyExtraStats.OnTakeDamageServer += onTakeDamageServer;
            ShieldBooster.OnShieldBoosterBreakServerGlobal += onShieldBoosterBreakServerGlobal;

            _boosterFraction = 0f;
            updateBuffCount();
        }

        protected override void OnDisable()
        {
            bodyExtraStats.OnTakeDamageServer -= onTakeDamageServer;
            ShieldBooster.OnShieldBoosterBreakServerGlobal -= onShieldBoosterBreakServerGlobal;

            body.RemoveAllQualityBuffs(ItemQualitiesContent.BuffQualityGroups.ShieldBoosterBuff);
        }

        protected override void OnStacksChanged()
        {
            updateBuffCount();
        }

        private void onTakeDamageServer(DamageReport damageReport)
        {
            if (damageReport.damageDealt > 0f && body.healthComponent.shield > 0f)
            {
                float damageFractionMultiplier;
                switch (stacks.HighestQuality)
                {
                    default:
                    case QualityTier.Uncommon:
                        damageFractionMultiplier = 0.75f;
                        break;
                    case QualityTier.Rare:
                        damageFractionMultiplier = 1f;
                        break;
                    case QualityTier.Epic:
                        damageFractionMultiplier = 1.5f;
                        break;
                    case QualityTier.Legendary:
                        damageFractionMultiplier = 2f;
                        break;
                }

                float boosterFractionIncrease = Mathf.Min(1f - _boosterFraction, damageFractionMultiplier * (damageReport.damageDealt / body.healthComponent.fullCombinedHealth));
                if (boosterFractionIncrease > 0f)
                {
                    _boosterFraction += boosterFractionIncrease;
                    updateBuffCount();
                }
            }
        }

        private void onShieldBoosterBreakServerGlobal(CharacterBody body)
        {
            if (ReferenceEquals(body, base.body))
            {
                _boosterFraction = 0f;
                updateBuffCount();
            }
        }

        private void updateBuffCount()
        {
            ref readonly ItemQualityCounts shieldBooster = ref stacks;

            int currentBuffCount = body.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.ShieldBoosterBuff).TotalQualityCount;
            int targetBuffCount = Mathf.CeilToInt(_boosterFraction * 100f);

            if (targetBuffCount != currentBuffCount)
            {
                BuffIndex shieldBoosterBuffIndex = ItemQualitiesContent.BuffQualityGroups.ShieldBoosterBuff.GetBuffIndex(shieldBooster.HighestQuality);
                if (targetBuffCount < currentBuffCount)
                {
                    for (int i = currentBuffCount; i > targetBuffCount; i--)
                    {
                        body.RemoveBuff(shieldBoosterBuffIndex);
                    }
                }
                else
                {
                    for (int i = currentBuffCount; i < targetBuffCount; i++)
                    {
                        body.AddBuff(shieldBoosterBuffIndex);
                    }
                }
            }

            body.ConvertQualityBuffsToTier(ItemQualitiesContent.BuffQualityGroups.ShieldBoosterBuff, shieldBooster.HighestQuality);
        }
    }
}
