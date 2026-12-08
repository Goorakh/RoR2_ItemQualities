using HG;
using ItemQualities.Buffs;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using R2API;
using RoR2;
using RoR2.Projectile;
using RoR2BepInExPack.GameAssetPathsBetter;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ItemQualities.Elites
{
    internal static class Lightning
    {
        public static GameObject PulseWarningEffectPrefab { get; private set; }

        [SystemInitializer]
        private static void Init()
        {
            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_EliteLightning.LightningStake_prefab).OnSuccess(lightningStakePrefab =>
            {
                lightningStakePrefab.AddComponent<LightningStakeQualityController>();
            });
        }

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            AsyncOperationHandle<GameObject> shockDamageAuraLoad = AddressableUtil.LoadAssetAsync<GameObject>(RoR2_DLC3_Items_ShockDamageAura.ShockDamageAuraPrefab_prefab);
            shockDamageAuraLoad.OnSuccess(shockDamageAuraPrefab =>
            {
                if (shockDamageAuraPrefab.ExpectComponent(out ChildLocator childLocator))
                {
                    GameObject shockDamageAuraWarningEffect = childLocator.FindChildGameObject("Warning");
                    if (shockDamageAuraWarningEffect)
                    {
                        GameObject warningEffect = EffectScalingFixer.CreateFixedScalingCopy(shockDamageAuraWarningEffect, 0.5f,"QualityEliteLightningPulseWarningEffect");
                        EffectComponent effectComponent = warningEffect.EnsureComponent<EffectComponent>();
                        effectComponent.applyScale = true;
                        effectComponent.positionAtReferencedTransform = true;
                        effectComponent.parentToReferencedTransform = true;

                        VFXAttributes vfxAttributes = warningEffect.EnsureComponent<VFXAttributes>();
                        vfxAttributes.vfxIntensity = VFXAttributes.VFXIntensity.Medium;
                        vfxAttributes.vfxPriority = VFXAttributes.VFXPriority.Always;

                        EffectManagerHelper effectManagerHelper = warningEffect.EnsureComponent<EffectManagerHelper>();

                        warningEffect.AddComponent<DestroyOnTimer>().duration = 0.5f;

                        args.ContentPack.effectDefs.Add(new EffectDef(warningEffect));
                        PulseWarningEffectPrefab = warningEffect;
                    }
                    else
                    {
                        Log.Error($"Failed to find child 'Warning' on {shockDamageAuraPrefab}");
                    }
                }
            });

            return shockDamageAuraLoad.AsProgressCoroutine(args.ProgressReceiver);
        }
        public static float GetArmorDisableDuration(QualityTier qualityTier)
        {
            switch (qualityTier)
            {
                case QualityTier.Uncommon:
                    return 5f;
                case QualityTier.Rare:
                    return 10f;
                case QualityTier.Epic:
                    return 20f;
                case QualityTier.Legendary:
                    return 30f;
                default:
                    return 0f;
            }
        }

        private sealed class LightningStakeQualityController : MonoBehaviour
        {
            private ProjectileController _projectileController;
            private ProjectileExplosion _projectileExplosion;

            private float _armorDisableDuration;

            private void Awake()
            {
                _projectileController = GetComponent<ProjectileController>();
                _projectileExplosion = GetComponent<ProjectileExplosion>();
            }

            private void Start()
            {
                if (_projectileExplosion &&
                    _projectileController &&
                    _projectileController.owner &&
                    _projectileController.owner.TryGetComponent(out CharacterBody ownerBody))
                {
                    EquipmentState currentEquipment = ownerBody.inventory.GetEquipment(ownerBody.inventory.activeEquipmentLocation);
                    EquipmentIndex currentEquipmentIndex = currentEquipment.equipmentIndex;
                    EquipmentQualityGroupIndex currentEquipmentGroupIndex = QualityCatalog.FindEquipmentQualityGroupIndex(currentEquipmentIndex);
                    QualityTier currentEquipmentQualityTier = QualityCatalog.GetQualityTier(currentEquipmentIndex);
                    if (currentEquipmentGroupIndex == ItemQualitiesContent.EquipmentQualityGroups.EliteLightningEquipment.GroupIndex && currentEquipmentQualityTier != QualityTier.None)
                    {
                        _armorDisableDuration = GetArmorDisableDuration(currentEquipmentQualityTier);
                        _projectileExplosion.OnModifyBlastAttack += preBlastAttackFire;
                    }
                }
            }

            private void preBlastAttackFire(BlastAttack blastAttack)
            {
                BlastAttack.Result blastAttackResult = blastAttack.FireNoDamage();

                using var _ = ListPool<HealthComponent>.RentCollection(out List<HealthComponent> processedHealthComponents);

                for (int i = 0; i < blastAttackResult.hitCount; i++)
                {
                    ref readonly BlastAttack.HitPoint hitPoint = ref blastAttackResult.hitPoints[i];
                    HurtBox hurtBox = hitPoint.hurtBox;

                    if (hurtBox &&
                        hurtBox.healthComponent &&
                        hurtBox.healthComponent.body &&
                        hurtBox.healthComponent.alive &&
                        !processedHealthComponents.Contains(hurtBox.healthComponent))
                    {
                        hurtBox.healthComponent.body.AddTimedBuff(ItemQualitiesContent.Buffs.EliteLightningArmorDisabled, _armorDisableDuration);
                        processedHealthComponents.Add(hurtBox.healthComponent);
                    }
                }
            }
        }
    }

    public sealed class AffixLightningQualityBehavior : QualityBuffBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [BuffGroupAssociation(QualityBuffBehaviorUsageFlags.Server)]
        private static BuffQualityGroup GetBuffGroup() => ItemQualitiesContent.BuffQualityGroups.EliteLightning;

        private float _pulseInterval = 20f;
        private float _pulseChargeTimer;
        private float _pulseWarnTimer;

        protected override void OnEnable()
        {
            _pulseChargeTimer = 0f;
            calculatePulseInterval();
        }

        protected override void OnStacksChanged()
        {
            calculatePulseInterval();
        }

        private void calculatePulseInterval()
        {
            float interval = 30f;
            switch (stacks.HighestQuality)
            {
                case QualityTier.Uncommon:
                    interval = 12f;
                    break;
                case QualityTier.Rare:
                    interval = 8f;
                    break;
                case QualityTier.Epic:
                    interval = 6f;
                    break;
                case QualityTier.Legendary:
                    interval = 3f;
                    break;
            }

            _pulseInterval = interval;
        }

        public void FixedUpdate(float delta)
        {
            if (_pulseWarnTimer > 0f)
            {
                _pulseWarnTimer -= delta;
                if (_pulseWarnTimer <= 0f)
                {
                    createPulse();
                }
            }
            else if (!body.outOfCombat || !body.outOfDanger) // Only spawn pulses when in combat or in danger to avoid unnecessarily spamming it
            {
                _pulseChargeTimer += delta;
                if (_pulseChargeTimer >= _pulseInterval)
                {
                    _pulseChargeTimer -= _pulseInterval;

                    EffectData pulseWarningEffectData = new EffectData
                    {
                        origin = body.corePosition,
                        scale = body.radius + 3f
                    };

                    pulseWarningEffectData.SetNetworkedObjectReference(body.gameObject);

                    EffectManager.SpawnEffect(Lightning.PulseWarningEffectPrefab, pulseWarningEffectData, true);

                    _pulseWarnTimer = 0.5f;
                }
            }
        }

        private void createPulse()
        {
            EffectManager.SpawnEffect(CharacterBody.CommonAssets.shockDamagePulseEffect, new EffectData
            {
                origin = body.corePosition,
                scale = body.radius
            }, true);

            QualityTier qualityTier = stacks.HighestQuality;

            GameObject pulseObj = Instantiate(ItemQualitiesContent.NetworkedPrefabs.EliteLightningPulse, body.corePosition, Quaternion.identity);

            EliteLightningPulseController pulseController = pulseObj.GetComponent<EliteLightningPulseController>();
            pulseController.maxRadius = body.radius + 125f;

            pulseController.speed = 65f;
            pulseController.pulseBuffDuration = Lightning.GetArmorDisableDuration(qualityTier);

            pulseObj.GetComponent<TeamFilter>().teamIndex = body.teamComponent.teamIndex;

            NetworkServer.Spawn(pulseObj);
        }
    }
}
