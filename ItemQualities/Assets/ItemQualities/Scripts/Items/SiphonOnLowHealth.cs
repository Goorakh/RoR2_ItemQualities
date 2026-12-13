using R2API;
using RoR2;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class SiphonOnLowHealthQualityItemBehavior : QualityItemBodyBehavior
    {
        private static EffectIndex _explosionEffectIndex = EffectIndex.Invalid;

        [SystemInitializer(typeof(EffectCatalog))]
        private static void Init()
        {
            _explosionEffectIndex = EffectCatalog.FindEffectIndex("ClayGrenadierMortarExplosion");
            if (_explosionEffectIndex == EffectIndex.Invalid)
            {
                Log.Warning("Failed to find ClayGrenadierMortarExplosion effect index");
            }
        }

        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.SiphonOnLowHealth;

        private float _accumulatedDamageCoefficient;

        protected override void OnEnable()
        {
            _accumulatedDamageCoefficient = 0f;

            bodyExtraStats.OnDamageDealtServer += onDamageDealtServer;
        }

        protected override void OnDisable()
        {
            bodyExtraStats.OnDamageDealtServer -= onDamageDealtServer;
        }

        private void onDamageDealtServer(DamageReport damageReport)
        {
            if (damageReport.damageInfo.inflictor &&
                damageReport.damageInfo.inflictor.GetComponent<SiphonNearbyController>())
            {
                _accumulatedDamageCoefficient += damageReport.damageDealt / body.damage;

                ref readonly ItemQualityCounts siphonOnLowHealth = ref stacks;

                float requiredDamageCoefficient;
                float explosionRadius;
                switch (siphonOnLowHealth.HighestQuality)
                {
                    case QualityTier.Uncommon:
                        requiredDamageCoefficient = 8f;
                        explosionRadius = 35f;
                        break;
                    case QualityTier.Rare:
                        requiredDamageCoefficient = 6.5f;
                        explosionRadius = 45f;
                        break;
                    case QualityTier.Epic:
                        requiredDamageCoefficient = 5f;
                        explosionRadius = 60f;
                        break;
                    case QualityTier.Legendary:
                        requiredDamageCoefficient = 3f;
                        explosionRadius = 75f;
                        break;
                    default:
                        requiredDamageCoefficient = 0f;
                        explosionRadius = 0f;
                        Log.Warning($"Quality tier {siphonOnLowHealth.HighestQuality} is not implemented");
                        break;
                }

                explosionRadius = ExplodeOnDeath.GetExplosionRadius(explosionRadius, body);

                if (requiredDamageCoefficient > 0f && _accumulatedDamageCoefficient > requiredDamageCoefficient)
                {
                    int thresholdCount = (int)(_accumulatedDamageCoefficient / requiredDamageCoefficient);
                    _accumulatedDamageCoefficient -= thresholdCount * requiredDamageCoefficient;

                    float explosionDamageCoefficient = (siphonOnLowHealth.UncommonCount * 10f) +
                                                       (siphonOnLowHealth.RareCount * 11f) +
                                                       (siphonOnLowHealth.EpicCount * 13f) +
                                                       (siphonOnLowHealth.LegendaryCount * 15f);

                    if (_explosionEffectIndex != EffectIndex.Invalid)
                    {
                        EffectData effectData = new EffectData
                        {
                            origin = body.corePosition,
                            scale = explosionRadius,
                        };

                        EffectManager.SpawnEffect(_explosionEffectIndex, effectData, true);
                    }

                    DamageTypeCombo damageType = DamageType.ClayGoo;
                    damageType.AddModdedDamageType(DamageTypes.Lifesteal50);

                    new BlastAttack
                    {
                        position = body.corePosition,
                        radius = explosionRadius,
                        attacker = body.gameObject,
                        teamIndex = body.teamComponent.teamIndex,
                        baseDamage = (thresholdCount * explosionDamageCoefficient) * body.damage,
                        crit = body.RollCrit(),
                        damageType = damageType,
                        damageColorIndex = DamageColorIndex.Item,
                        procCoefficient = 1f,
                        baseForce = 50f,
                        bonusForce = Vector3.zero,
                        falloffModel = BlastAttack.FalloffModel.HalfLinear,
                        losType = BlastAttack.LoSType.None,
                        attackerFiltering = AttackerFiltering.Default,
                    }.Fire();
                }
            }
        }
    }
}
