using ItemQualities.Utilities.Extensions;
using RoR2;
using System;

namespace ItemQualities.Items
{
    public sealed class BearQualityItemBehavior : QualityItemBodyBehavior, IOnDamageRejectedServerReceiver
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.Bear;

        protected override void OnEnable()
        {
            if (!ReferenceEquals(body?.healthComponent, null))
            {
                body.healthComponent.AddOnDamageRejectedServerReceiver(this);
            }
        }

        protected override void OnDisable()
        {
            if (!ReferenceEquals(body?.healthComponent, null))
            {
                body.healthComponent.RemoveOnDamageRejectedServerReceiver(this);
            }
        }

        public void OnDamageRejectedServer(DamageInfo damageInfo)
        {
            ref readonly ItemQualityCounts bear = ref stacks;
            if (bear.TotalQualityCount == 0)
            {
                return;
            }

            bool isInvincible = body.HasBuff(RoR2Content.Buffs.Immune) ||
                                body.HasBuff(DLC2Content.Buffs.SojournVehicle) ||
                                body.HasBuff(RoR2Content.Buffs.HiddenInvincibility) ||
                                // No enforcer shield
                                (damageInfo.inflictedHurtbox && damageInfo.inflictedHurtbox.hasAttackHitRejector);

            if (!isInvincible || damageInfo.IsParried())
            {
                Log.Debug($"Damage rejected! inflictedHurtbox={(damageInfo.inflictedHurtbox ? Util.GetGameObjectHierarchyName(damageInfo.inflictedHurtbox.gameObject) : "null")}");

                float damageFraction = damageInfo.damage / body.healthComponent.fullCombinedHealth;

                float invincibilityDurationPerPercentDamage = (0.02f * bear.UncommonCount) +
                                                              (0.05f * bear.RareCount) +
                                                              (0.1f * bear.EpicCount) +
                                                              (0.15f * bear.LegendaryCount);

                int maxDuration = (3 * bear.UncommonCount) +
                                  (6 * bear.RareCount) +
                                  (9 * bear.EpicCount) +
                                  (12 * bear.LegendaryCount);

                float invincibilityDuration = Math.Min(damageFraction * 100f * invincibilityDurationPerPercentDamage, maxDuration);
                if (invincibilityDuration >= 1f / 30f)
                {
                    body.AddTimedBuff(RoR2Content.Buffs.Immune, invincibilityDuration);
                }
            }
        }
    }
}
