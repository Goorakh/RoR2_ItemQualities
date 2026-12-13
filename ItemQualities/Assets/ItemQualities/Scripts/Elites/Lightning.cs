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
                        GameObject warningEffect = EffectScalingFixer.CreateFixedScalingCopy(shockDamageAuraWarningEffect, 0.5f, nameof(ItemQualitiesContent.Prefabs.QualityEliteLightningPulseWarningEffect));
                        EffectComponent effectComponent = warningEffect.EnsureComponent<EffectComponent>();
                        effectComponent.applyScale = true;
                        effectComponent.positionAtReferencedTransform = true;
                        effectComponent.parentToReferencedTransform = true;

                        SimplePlaySoundOnEnable playSound = warningEffect.AddComponent<SimplePlaySoundOnEnable>();
                        playSound.soundEventName = "Play_defectiveUnit_attack_projectile_chargeup";
                        playSound.attackSpeedRTPC = 2f / AffixLightningQualityBehavior.PulseWarnDuration;

                        VFXAttributes vfxAttributes = warningEffect.EnsureComponent<VFXAttributes>();
                        vfxAttributes.vfxIntensity = VFXAttributes.VFXIntensity.Medium;
                        vfxAttributes.vfxPriority = VFXAttributes.VFXPriority.Always;

                        EffectManagerHelper effectManagerHelper = warningEffect.EnsureComponent<EffectManagerHelper>();

                        warningEffect.AddComponent<DestroyOnTimer>().duration = 0.5f;

                        args.ContentPack.effectDefs.Add(new EffectDef(warningEffect));
                        args.ContentPack.prefabs.Add(warningEffect);

                        if (args.ContentPack.networkedObjectPrefabs.ExpectAsset(nameof(ItemQualitiesContent.NetworkedPrefabs.EliteLightningPulse), out GameObject pulsePrefab) &&
                            pulsePrefab.ExpectComponent(out EliteLighthingPulseController pulseController))
                        {
                            pulseController.warnEffectPrefab = warningEffect;
                        }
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
                    QualityTier eliteLightningQualityTier = ownerBody.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.EliteLightning).HighestQuality;
                    if (eliteLightningQualityTier != QualityTier.None)
                    {
                        _armorDisableDuration = GetArmorDisableDuration(eliteLightningQualityTier);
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
        [BuffGroupAssociation(QualityBuffBehaviorUsageFlags.Server | QualityBuffBehaviorUsageFlags.Client)]
        private static BuffQualityGroup GetBuffGroup() => ItemQualitiesContent.BuffQualityGroups.EliteLightning;

        private static AK.Wwise.Bank _invalidatorBank;

        private static int instanceCount;

        [SystemInitializer]
        private static void Init()
        {
            // DLC3_Monster_DefectiveUnit
            AddressableUtil.LoadAssetAsync<WwiseBankReference>(Wwise.BEAA94FA_350B_40C5_85D7_0F65C52B693D_asset).OnSuccess(invalidatorBankReference =>
            {
                if (ItemQualitiesContent.NetworkedPrefabs.EliteLightningWave)
                {
                    ItemQualitiesContent.NetworkedPrefabs.EliteLightningWave.AddComponent<AkBank>().data = new AK.Wwise.Bank
                    {
                        WwiseObjectReference = invalidatorBankReference
                    };
                }

                if (ItemQualitiesContent.Prefabs.QualityEliteLightningPulseWarningEffect)
                {
                    ItemQualitiesContent.Prefabs.QualityEliteLightningPulseWarningEffect.AddComponent<AkBank>().data = new AK.Wwise.Bank
                    {
                        WwiseObjectReference = invalidatorBankReference
                    };
                }

                _invalidatorBank = new AK.Wwise.Bank
                {
                    WwiseObjectReference = invalidatorBankReference
                };
            });
        }

        public const float PulseWarnDuration = 0.75f;

        private float _pulseInterval = 20f;
        private float _pulseTimer;

        protected override void OnEnable()
        {
            body.OnBodyDeath += onBodyDeath;

            _pulseTimer = 0f;
            calculatePulseInterval();

            if (++instanceCount == 1)
            {
                _invalidatorBank?.LoadAsync();
            }
        }

        protected override void OnDisable()
        {
            body.OnBodyDeath -= onBodyDeath;

            if (--instanceCount == 0)
            {
                _invalidatorBank?.Unload();
            }
        }

        private void onBodyDeath(CharacterBody body)
        {
            // If a pulse hasn't been started recently, fire one on death
            if (NetworkServer.active && _pulseTimer > 1f)
            {
                startPulseServer();
            }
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
                    interval = 8f;
                    break;
                case QualityTier.Rare:
                    interval = 6f;
                    break;
                case QualityTier.Epic:
                    interval = 4f;
                    break;
                case QualityTier.Legendary:
                    interval = 2f;
                    break;
            }

            _pulseInterval = interval + PulseWarnDuration;
        }

        public void FixedUpdate(float delta)
        {
            if (!NetworkServer.active)
            {
                return;
            }

            if (body.healthComponent.alive)
            {
                _pulseTimer += delta;
                if (_pulseTimer >= _pulseInterval)
                {
                    _pulseTimer -= _pulseInterval;

                    startPulseServer();
                }
            }
        }

        private void startPulseServer()
        {
            if (!NetworkServer.active)
            {
                Log.Warning("Called on client");
                return;
            }

            QualityTier qualityTier = stacks.HighestQuality;

            GameObject pulseObj = Instantiate(ItemQualitiesContent.NetworkedPrefabs.EliteLightningPulse, body.corePosition, Quaternion.identity);

            pulseObj.GetComponent<GenericOwnership>().ownerObject = body.gameObject;

            EliteLighthingPulseController pulseController = pulseObj.GetComponent<EliteLighthingPulseController>();
            pulseController.warnDuration = PulseWarnDuration;

            pulseController.pulseRange = body.radius + 125f;

            pulseController.pulseSpeed = 65f;
            pulseController.pulseBuffDuration = Lightning.GetArmorDisableDuration(qualityTier);

            NetworkServer.Spawn(pulseObj);
        }
    }
}
