using HG;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using R2API;
using RoR2;
using RoR2BepInExPack.GameAssetPathsBetter;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ItemQualities.Items
{
    public sealed class ArmorReductionOnHitQualityItemBehavior : QualityItemBodyBehavior
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Authority | QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.ArmorReductionOnHit;

        private static GameObject tracerEffectPrefab;

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            AsyncOperationHandle<GameObject> laserTurbineTracerEffectLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_Base_LaserTurbine.TracerLaserTurbine_prefab);
            laserTurbineTracerEffectLoad.OnSuccess(laserTurbineTracerEffectPrefab =>
            {
                tracerEffectPrefab = laserTurbineTracerEffectPrefab.InstantiateClone("ArmorReductionOnHitQualityTracer", false);

                VFXAttributes vfxAttributes = tracerEffectPrefab.EnsureComponent<VFXAttributes>();
                vfxAttributes.vfxIntensity = VFXAttributes.VFXIntensity.Medium;
                vfxAttributes.vfxPriority = VFXAttributes.VFXPriority.Medium;

                if (tracerEffectPrefab.ExpectComponent(out Tracer tracer))
                {
                    tracer.speed = 100f;
                }

                if (tracerEffectPrefab.ExpectComponent(out DestroyOnTimer destroyOnTimer))
                {
                    destroyOnTimer.duration = 0.6f;
                }

                LineRenderer lineRenderer = tracerEffectPrefab.GetComponentInChildren<LineRenderer>();
                if (lineRenderer)
                {
                    lineRenderer.widthMultiplier = 4f;

                    if (lineRenderer.ExpectComponent(out AnimateShaderAlpha animateShaderAlpha))
                    {
                        animateShaderAlpha.timeMax = 0.6f;
                    }
                }
                else
                {
                    Log.Error($"Failed to find line renderer for tracer {Util.GetGameObjectHierarchyName(tracerEffectPrefab)}");
                }

                ShakeEmitter shakeEmitter = tracerEffectPrefab.GetComponentInChildren<ShakeEmitter>();
                if (shakeEmitter)
                {
                    shakeEmitter.enabled = false;
                }

                args.ContentPack.effectDefs.Add(new EffectDef(tracerEffectPrefab));
            });

            return laserTurbineTracerEffectLoad.AsProgressCoroutine(args.ProgressReceiver);
        }

        private static readonly int primaryAttacksPerLaser = 5;

        private int attackCounterAuthority = 0;

        protected override void OnEnable()
        {
            attackCounterAuthority = 0;
            body.onSkillActivatedAuthority += onSkillActivatedAuthority;
        }

        protected override void OnDisable()
        {
            body.onSkillActivatedAuthority -= onSkillActivatedAuthority;

            if (NetworkServer.active)
            {
                body.RemoveAllQualityBuffs(ItemQualitiesContent.BuffQualityGroups.ArmorReductionOnHitCounter);
            }
        }

        private void onSkillActivatedAuthority(GenericSkill skill)
        {
            if (ReferenceEquals(skill, body.skillLocator?.primary))
            {
                attackCounterAuthority++;
                if (attackCounterAuthority >= primaryAttacksPerLaser)
                {
                    attackCounterAuthority = 0;
                    firePrimaryBeamAuthority();
                }

                body.SetBuffCountAuthority(ItemQualitiesContent.BuffQualityGroups.ArmorReductionOnHitCounter.GetBuffIndex(stacks.HighestQuality), attackCounterAuthority);
            }
        }

        private void firePrimaryBeamAuthority()
        {
            ref readonly ItemQualityCounts armorReductionOnHit = ref stacks;

            float damageCoefficient = (armorReductionOnHit.UncommonCount * 5f) +
                                      (armorReductionOnHit.RareCount * 9f) +
                                      (armorReductionOnHit.EpicCount * 15f) +
                                      (armorReductionOnHit.LegendaryCount * 20f);

            Ray aimRay = body.inputBank.GetCameraAimRay().ray;

            new BulletAttack
            {
                origin = aimRay.origin,
                aimVector = aimRay.direction,
                owner = body.gameObject,
                weapon = body.gameObject,
                muzzleName = "Chest",
                bulletCount = 1,
                falloffModel = BulletAttack.FalloffModel.None,
                damage = damageCoefficient * body.damage,
                procCoefficient = 1f,
                isCrit = body.RollCrit(),
                damageType = DamageType.Generic,
                damageColorIndex = DamageColorIndex.Item,
                stopperMask = 0,
                hitMask = LayerIndex.CommonMasks.bullet,
                allowTrajectoryAimAssist = false,
                maxSpread = 0f,
                minSpread = 0f,
                queryTriggerInteraction = QueryTriggerInteraction.Ignore,
                trajectoryAimAssistMultiplier = 0f,
                tracerEffectPrefab = tracerEffectPrefab,
                radius = 1f,
                maxDistance = 30f,
            }.Fire();
        }

        protected override void OnStacksChanged()
        {
            if (NetworkServer.active)
            {
                body.ConvertQualityBuffsToTier(ItemQualitiesContent.BuffQualityGroups.ArmorReductionOnHitCounter, stacks.HighestQuality);
            }
        }
    }
}
