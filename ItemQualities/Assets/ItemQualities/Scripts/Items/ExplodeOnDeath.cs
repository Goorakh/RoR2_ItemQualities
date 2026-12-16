using EntityStates;
using HG;
using HG.Coroutines;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using R2API;
using RoR2;
using RoR2.AsyncManagement;
using RoR2.ContentManagement;
using RoR2.Items;
using RoR2.Orbs;
using RoR2.Projectile;
using RoR2.VoidRaidCrab;
using RoR2BepInExPack.GameAssetPathsBetter;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ItemQualities.Items
{
    internal static class ExplodeOnDeath
    {
        private static GameObject _banditSmokeBombScalingFixPrefab;

        private static GameObject _lightningStrikeScalingFixPrefab;
        private static GameObject _simpleLightningStrikeScalingFixPrefab;

        private static GameObject _meteorWarningEffectScalingFixPrefab;
        private static GameObject _meteorTravelEffectScalingFixPrefab;
        private static GameObject _meteorImpactEffectScalingFixPrefab;

        private static GameObject _brotherFistSlamImpactScaleFixPrefab;

        private static GameObject _brotherWeaponSlamImpactScaleFixPrefab;

        private static GameObject _golemLaserImpactScaleFixPrefab;

        private static GameObject _halcyoniteTriLaserImpactScaleFixPrefab;

        private static GameObject _impBossBlinkScaleFixPrefab;

        private static GameObject _impBossGroundPoundSlamScaleFixPrefab;

        private static GameObject _mageFlyUpBlinkScaleFixPrefab;

        private static GameObject _commandoSabotageExplosionScalingFixPrefab;

        private static GameObject _enforcerLeapImpactScalingFixPrefab;

        private static GameObject _lilReaperSpawnVFXScalingFixPrefab;

        private static GameObject _droneTechCommandCleanupDroneVacuumScalingFixPrefab;

        private static GameObject _warpGateTeleportEffectScalingFixPrefab;

        // RoR2.Orbs.LightningStrikeOrb.OnArrival
        private const float LightningStrikeOrbRadius = 3f;

        // RoR2.Orbs.SimpleLightningStrikeOrb.OnArrival
        private const float SimpleLightningStrikeOrbRadius = 3f;

        // EntityStates.DefectiveUnit.Detonate.FixedUpdate
        private const float DefectiveUnitDetonateBlastRadius = 12f;

        public static float GetExplosionRadius(float radius, CharacterBody attacker)
        {
            if (attacker)
            {
                if (attacker.inventory)
                {
                    ItemQualityCounts explodeOnDeath = attacker.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.ExplodeOnDeath);
                    if (explodeOnDeath.TotalQualityCount > 0)
                    {
                        float radiusIncrease = (0.25f * explodeOnDeath.UncommonCount) +
                                               (0.5f * explodeOnDeath.RareCount) +
                                               (1.0f * explodeOnDeath.EpicCount) +
                                               (2.0f * explodeOnDeath.LegendaryCount);

                        if (radiusIncrease > 0)
                        {
                            radius *= 1f + radiusIncrease;
                        }
                    }
                }

                QualityTier bodyQualityTier = BodyQualityManager.GetBodyHeldQualityTier(attacker);
                if (bodyQualityTier != QualityTier.None)
                {
                    float bodyScale = BodyQualityManager.GetBodyScale(bodyQualityTier);
                    radius *= bodyScale;
                }
            }

            return radius;
        }

        private static bool isScaledExplosion(float baseRadius, CharacterBody attacker)
        {
            if (baseRadius <= 0f)
                return false;

            float radius = GetExplosionRadius(baseRadius, attacker);
            return Mathf.Abs((radius / baseRadius) - 1f) > Mathf.Epsilon;
        }

        private static void spawnEffectAtMuzzle(GameObject effectPrefab, EffectData effectData, GameObject entityObject, string muzzleName, bool transmit)
        {
            if (entityObject &&
                entityObject.TryGetComponent(out ModelLocator modelLocator) &&
                modelLocator.modelChildLocator)
            {
                int muzzleTransformIndex = modelLocator.modelChildLocator.FindChildIndex(muzzleName);
                Transform muzzleTransform = muzzleTransformIndex < 0 ? null : modelLocator.modelChildLocator.FindChild(muzzleTransformIndex);
                if (muzzleTransform)
                {
                    effectData.origin = muzzleTransform.position;
                    effectData.SetChildLocatorTransformReference(entityObject, muzzleTransformIndex);

                    EffectManager.SpawnEffect(effectPrefab, effectData, transmit);
                }
            }
        }

        #region EffectScaleFix
        private class EffectScaleFixContext
        {
            public static readonly EffectScaleFixContext instance = new EffectScaleFixContext();

            protected EffectScaleFixContext()
            {
            }

            public bool ExpectType<TContext>(out TContext context)
            {
                if (this is TContext tContext)
                {
                    context = tContext;
                    return true;
                }

                Log.Error($"Expected context of type {typeof(TContext).FullName}: {new StackTrace()}");

                context = default;
                return false;
            }
        }

        private sealed class EntityStateEffectScaleFixContext : EffectScaleFixContext
        {
            public readonly EntityStateConfiguration entityStateConfiguration;
            public readonly string entityStateFieldName;

            public EntityStateEffectScaleFixContext(EntityStateConfiguration entityStateConfiguration, string entityStateFieldName)
                : base()
            {
                this.entityStateConfiguration = entityStateConfiguration;
                this.entityStateFieldName = entityStateFieldName;
            }
        }

        private interface IEffectScaleFixOutput<T>
        {
            bool AllowUnloadingSourceAsset { get; }

            void SetResult(T scaleFixEffect, EffectScaleFixContext context);
        }

        private readonly struct EffectScaleFixEntityStateFieldOutput : IEffectScaleFixOutput<GameObject>
        {
            public readonly bool AllowUnloadingSourceAsset => false;

            public readonly void SetResult(GameObject scaleFixEffect, EffectScaleFixContext context)
            {
                if (context.ExpectType(out EntityStateEffectScaleFixContext entityStateContext))
                {
                    entityStateContext.entityStateConfiguration.TrySetFieldValue(entityStateContext.entityStateFieldName, scaleFixEffect);
                }
            }
        }

        private readonly struct EffectScaleFixAssignFieldOutput<T> : IEffectScaleFixOutput<T>
        {
            public readonly FieldInfo fieldInfo;

            public readonly bool AllowUnloadingSourceAsset => true;

            public EffectScaleFixAssignFieldOutput(string fieldName)
            {
                FieldInfo field = typeof(ExplodeOnDeath).GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null && field.FieldType == typeof(T))
                {
                    fieldInfo = field;
                }
                else
                {
                    fieldInfo = null;
                    Log.Error($"Field '{fieldName}' in {typeof(ExplodeOnDeath).Name} is missing or invalid");
                }
            }

            public readonly void SetResult(T scaleFixEffect, EffectScaleFixContext context)
            {
                fieldInfo?.SetValue(null, scaleFixEffect);
            }
        }

        private interface IEffectScaleFixTransformer<TFrom, TTo, TConvertedOutput> : IEffectScaleFixOutput<TFrom>
            where TConvertedOutput : IEffectScaleFixOutput<TTo>
        {
        }

        private readonly struct EffectScaleFixEffectDefPrefabAccessor<TOutput> : IEffectScaleFixTransformer<EffectDef, GameObject, TOutput>
            where TOutput : IEffectScaleFixOutput<GameObject>
        {
            private readonly TOutput output;

            public readonly bool AllowUnloadingSourceAsset => output.AllowUnloadingSourceAsset;

            public EffectScaleFixEffectDefPrefabAccessor(TOutput output)
            {
                this.output = output;
            }

            public readonly void SetResult(EffectDef scaleFixEffect, EffectScaleFixContext context)
            {
                output.SetResult(scaleFixEffect?.prefab, context);
            }
        }

        private static class EffectScaleFixTransformerFactory
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static EffectScaleFixEffectDefPrefabAccessor<TOutput> EffectDefToPrefab<TOutput>(TOutput output)
                where TOutput : IEffectScaleFixOutput<GameObject>
            {
                return new EffectScaleFixEffectDefPrefabAccessor<TOutput>(output);
            }
        }

        private readonly struct EffectScaleFixAssetCollectionOutput<T> : IEffectScaleFixOutput<T>
        {
            public readonly NamedAssetCollection<T> destAssetCollection;

            public bool AllowUnloadingSourceAsset => true;

            public EffectScaleFixAssetCollectionOutput(NamedAssetCollection<T> destAssetCollection)
            {
                this.destAssetCollection = destAssetCollection;
            }

            public void SetResult(T scaleFixEffect, EffectScaleFixContext context)
            {
                destAssetCollection.Add(scaleFixEffect);
            }
        }

        private readonly struct EffectScaleFixEffectDefOutput : IEffectScaleFixOutput<GameObject>, IEffectScaleFixOutput<EffectDef>
        {
            public readonly NamedAssetCollection<EffectDef> destEffectDefs;

            public bool AllowUnloadingSourceAsset => true;

            public EffectScaleFixEffectDefOutput(NamedAssetCollection<EffectDef> destEffectDefs)
            {
                this.destEffectDefs = destEffectDefs;
            }

            public void SetResult(GameObject scaleFixEffect, EffectScaleFixContext context)
            {
                destEffectDefs.Add(new EffectDef(scaleFixEffect));
            }

            public void SetResult(EffectDef scaleFixEffect, EffectScaleFixContext context)
            {
                destEffectDefs.Add(scaleFixEffect);
            }
        }

        private readonly struct EffectScaleFixOutputSequence<TOutputA, TOutputB, TResult> : IEffectScaleFixOutput<TResult>
            where TOutputA : IEffectScaleFixOutput<TResult>
            where TOutputB : IEffectScaleFixOutput<TResult>
        {
            private readonly TOutputA outputA;
            private readonly TOutputB outputB;

            public readonly bool AllowUnloadingSourceAsset => outputA.AllowUnloadingSourceAsset && outputB.AllowUnloadingSourceAsset;

            public EffectScaleFixOutputSequence(TOutputA outputA, TOutputB outputB)
            {
                this.outputA = outputA;
                this.outputB = outputB;
            }

            public readonly void SetResult(TResult scaleFixEffect, EffectScaleFixContext context)
            {
                outputA.SetResult(scaleFixEffect, context);
                outputB.SetResult(scaleFixEffect, context);
            }
        }

        private interface IEffectScaleFixProvider<TResult>
        {
            TResult CreateFixedScalingCopy(GameObject original, float baseRadius);
        }

        private readonly struct GameObjectEffectScaleFixProvider : IEffectScaleFixProvider<GameObject>
        {
            public readonly GameObject CreateFixedScalingCopy(GameObject original, float baseRadius)
            {
                return EffectScalingFixer.CreateFixedScalingCopy(original, baseRadius);
            }
        }

        private readonly struct CachedEffectDefScaleFixProvider : IEffectScaleFixProvider<EffectDef>
        {
            public EffectDef CreateFixedScalingCopy(GameObject original, float baseRadius)
            {
                return EffectScalingFixer.GetOrCreateFixedScalingCopy(original, baseRadius);
            }
        }

        private readonly struct EffectScaleFixPipeline<TProvider, TOutput, TResult>
            where TProvider : IEffectScaleFixProvider<TResult>
            where TOutput : IEffectScaleFixOutput<TResult>
        {
            private readonly TProvider provider;
            private readonly TOutput output;

            public readonly bool AllowUnloadingSourceAsset => output.AllowUnloadingSourceAsset;

            public EffectScaleFixPipeline(TProvider provider, TOutput output)
            {
                this.provider = provider;
                this.output = output;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public readonly void Run(GameObject original, float baseRadius, EffectScaleFixContext context)
            {
                TResult fixedScalingCopy = provider.CreateFixedScalingCopy(original, baseRadius);

                output.SetResult(fixedScalingCopy, context);
            }
        }

        private static class EffectScaleFixPipelineFactory<TResult>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static EffectScaleFixPipeline<TProvider, TOutput, TResult> Create<TProvider, TOutput>(TProvider provider, TOutput output)
                where TProvider : IEffectScaleFixProvider<TResult>
                where TOutput : IEffectScaleFixOutput<TResult>
            {
                return new EffectScaleFixPipeline<TProvider, TOutput, TResult>(provider, output);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static EffectScaleFixPipeline<TProvider, EffectScaleFixOutputSequence<TOutputA, TOutputB, TResult>, TResult> Create<TProvider, TOutputA, TOutputB>(TProvider provider, TOutputA outputA, TOutputB outputB)
                where TProvider : IEffectScaleFixProvider<TResult>
                where TOutputA : IEffectScaleFixOutput<TResult>
                where TOutputB : IEffectScaleFixOutput<TResult>
            {
                return Create(provider, Combine(outputA, outputB));
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static EffectScaleFixPipeline<TProvider, EffectScaleFixOutputSequence<EffectScaleFixOutputSequence<TOutputA, TOutputB, TResult>, TOutputC, TResult>, TResult> Create<TProvider, TOutputA, TOutputB, TOutputC>(TProvider provider, TOutputA outputA, TOutputB outputB, TOutputC outputC)
                where TProvider : IEffectScaleFixProvider<TResult>
                where TOutputA : IEffectScaleFixOutput<TResult>
                where TOutputB : IEffectScaleFixOutput<TResult>
                where TOutputC : IEffectScaleFixOutput<TResult>
            {
                return Create(provider, Combine(outputA, outputB, outputC));
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static EffectScaleFixOutputSequence<TOutputA, TOutputB, TResult> Combine<TOutputA, TOutputB>(TOutputA outputA, TOutputB outputB)
                where TOutputA : IEffectScaleFixOutput<TResult>
                where TOutputB : IEffectScaleFixOutput<TResult>
            {
                return new EffectScaleFixOutputSequence<TOutputA, TOutputB, TResult>(outputA, outputB);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static EffectScaleFixOutputSequence<EffectScaleFixOutputSequence<TOutputA, TOutputB, TResult>, TOutputC, TResult> Combine<TOutputA, TOutputB, TOutputC>(TOutputA outputA, TOutputB outputB, TOutputC outputC)
                where TOutputA : IEffectScaleFixOutput<TResult>
                where TOutputB : IEffectScaleFixOutput<TResult>
                where TOutputC : IEffectScaleFixOutput<TResult>
            {
                return Combine(Combine(outputA, outputB), outputC);
            }
        }

        private interface IEffectScaleFixBaseRadiusProvider
        {
            bool TryGetBaseRadius(EffectScaleFixContext context, out float baseRadius);
        }

        private readonly struct EffectScaleFixEntityStateFieldBaseRadiusProvider : IEffectScaleFixBaseRadiusProvider
        {
            private readonly string fieldName;

            public EffectScaleFixEntityStateFieldBaseRadiusProvider(string fieldName)
            {
                this.fieldName = fieldName;
            }

            public readonly bool TryGetBaseRadius(EffectScaleFixContext context, out float baseRadius)
            {
                if (context.ExpectType(out EntityStateEffectScaleFixContext entityStateContext) &&
                    entityStateContext.entityStateConfiguration.TryGetFieldValue(fieldName, out baseRadius))
                {
                    return true;
                }

                baseRadius = default;
                return false;
            }
        }

        private readonly struct EffectScaleFixConstantBaseRadiusProvider : IEffectScaleFixBaseRadiusProvider
        {
            private readonly float baseRadius;

            public EffectScaleFixConstantBaseRadiusProvider(float baseRadius)
            {
                this.baseRadius = baseRadius;
            }

            public readonly bool TryGetBaseRadius(EffectScaleFixContext context, out float baseRadius)
            {
                baseRadius = this.baseRadius;
                return true;
            }
        }
        #endregion

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            ParallelProgressCoroutine coroutine = new ParallelProgressCoroutine(args.ProgressReceiver);

            static IEnumerator meteorStormScaleFixAsync<TProgress>(TProgress progressReceiver)
                where TProgress : IProgress<float>
            {
                AsyncOperationHandle<GameObject> meteorStormLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_Base_Meteor.MeteorStorm_prefab);

                yield return meteorStormLoad.AsProgressCoroutine(progressReceiver);

                if (!meteorStormLoad.AssertLoaded("MeteorStorm"))
                    yield break;

                MeteorStormController meteorStormController = meteorStormLoad.Result.GetComponent<MeteorStormController>();
                if (!meteorStormController)
                {
                    Log.Error($"Missing MeteorStormController on {meteorStormLoad.Result}");
                    yield break;
                }

                float defaultRadius = meteorStormController.blastRadius;

                if (meteorStormController.warningEffectPrefab)
                {
                    EffectDef warningEffectScaleFix = EffectScalingFixer.GetOrCreateFixedScalingCopy(meteorStormController.warningEffectPrefab, defaultRadius);
                    if (warningEffectScaleFix != null)
                    {
                        _meteorWarningEffectScalingFixPrefab = warningEffectScaleFix.prefab;
                    }
                }

                if (meteorStormController.impactEffectPrefab)
                {
                    EffectDef impactEffectScaleFix = EffectScalingFixer.GetOrCreateFixedScalingCopy(meteorStormController.impactEffectPrefab, defaultRadius);
                    if (impactEffectScaleFix != null)
                    {
                        _meteorImpactEffectScalingFixPrefab = impactEffectScaleFix.prefab;
                    }
                }

                if (meteorStormController.travelEffectPrefab)
                {
                    EffectDef travelEffectScaleFix = EffectScalingFixer.GetOrCreateFixedScalingCopy(meteorStormController.travelEffectPrefab, defaultRadius);
                    if (travelEffectScaleFix != null)
                    {
                        _meteorTravelEffectScalingFixPrefab = travelEffectScaleFix.prefab;
                    }
                }
            }

            coroutine.AddProgressCoroutine(meteorStormScaleFixAsync);

            static IEnumerator falseSonBossPrimarySlamScaleFixAsync<TProgress>(ExtendedContentPack contentPack, TProgress progressReceiver)
                where TProgress : IProgress<float>
            {
                AssetReferenceT<AnimationClip> falseSonBossPrimarySlamClipReference = new AssetReferenceT<AnimationClip>(RoR2_DLC2_FalseSon.AS_FalseSon_PrimarySlam_fbx_FSArmature_BossPrimarySlam_);
                AsyncOperationHandle<AnimationClip> falseSonBossPrimarySlamClipLoad = AssetAsyncReferenceManager<AnimationClip>.LoadAsset(falseSonBossPrimarySlamClipReference);
                AsyncOperationHandle<EntityStateConfiguration> falseSonFissureSlamConfigurationLoad = AddressableUtil.LoadTempAssetAsync<EntityStateConfiguration>(RoR2_DLC2_FalseSonBoss.EntityStates_FalseSonBoss_FissureSlam_asset);

                ParallelProgressCoroutine coroutine = new ParallelProgressCoroutine(progressReceiver);
                coroutine.Add(falseSonBossPrimarySlamClipLoad);
                coroutine.Add(falseSonFissureSlamConfigurationLoad);

                yield return coroutine;

                if (!falseSonBossPrimarySlamClipLoad.AssertLoaded("FSArmature|BossPrimarySlam") ||
                    !falseSonFissureSlamConfigurationLoad.AssertLoaded("EntityStates.FalseSonBoss.FissureSlam"))
                {
                    yield break;
                }

                if (!falseSonFissureSlamConfigurationLoad.Result.TryGetFieldValue(nameof(EntityStates.FalseSonBoss.FissureSlam.blastRadius), out float baseRadius))
                {
                    Log.Error("Failed to get EntityStates.FalseSonBoss.FissureSlam.blastRadius field");
                    yield break;
                }

                // FissureSlam adds 3 to the radius for the blast attack because ???
                baseRadius += 3f;

                AnimationEvent[] events = falseSonBossPrimarySlamClipLoad.Result.events;
                bool eventsChanged = false;
                bool foundCreateImpactEffectEvent = false;

                foreach (AnimationEvent evnt in events)
                {
                    if (evnt.functionName == nameof(AnimationEvents.CreatePrefab) &&
                        evnt.stringParameter == "ClubExplosionPoint" &&
                        evnt.objectReferenceParameter is GameObject explosionEffectPrefab && explosionEffectPrefab)
                    {
                        GameObject falseSonBossPrimarySlamImpactScaleFixPrefab = EffectScalingFixer.CreateFixedScalingCopy(explosionEffectPrefab, baseRadius);
                        falseSonBossPrimarySlamImpactScaleFixPrefab.name += "_FissureSlam";

                        falseSonBossPrimarySlamImpactScaleFixPrefab.EnsureComponent<LocalEffectOwnership>();

                        ExplosionRangeIndicatorScaler scaler = falseSonBossPrimarySlamImpactScaleFixPrefab.EnsureComponent<ExplosionRangeIndicatorScaler>();
                        scaler.ExplosionInfoIndex = ExplosionInfoIndex.FalseSonBossFissureSlam;
                        scaler.IndicatorTransforms = new Transform[] { falseSonBossPrimarySlamImpactScaleFixPrefab.transform };

                        evnt.objectReferenceParameter = falseSonBossPrimarySlamImpactScaleFixPrefab;

                        contentPack.effectDefs.Add(new EffectDef(falseSonBossPrimarySlamImpactScaleFixPrefab));

                        eventsChanged = true;
                        foundCreateImpactEffectEvent = true;
                    }
                }

                if (eventsChanged)
                {
                    falseSonBossPrimarySlamClipLoad.Result.events = events;
                }
                else
                {
                    if (!foundCreateImpactEffectEvent)
                    {
                        Log.Error($"Failed to find create impact effect animation event in {falseSonBossPrimarySlamClipLoad.Result.name}");
                    }

                    AssetAsyncReferenceManager<AnimationClip>.UnloadAsset(falseSonBossPrimarySlamClipReference);
                }
            }

            coroutine.AddProgressCoroutine(falseSonBossPrimarySlamScaleFixAsync, args.ContentPack);

            static IEnumerator falseSonBossPrimeDevastatorScaleFixAsync<TProgress>(ExtendedContentPack contentPack, TProgress progressReceiver)
                where TProgress : IProgress<float>
            {
                AssetReferenceT<AnimationClip> falseSonBossPrimeDevastatorClipReference = new AssetReferenceT<AnimationClip>(RoR2_DLC2_FalseSon.AS_FalseSonBoss_PrimeDevastator_fbx_FSArmature_BossPrimaryDevastator_);
                AsyncOperationHandle<AnimationClip> falseSonBossPrimeDevastatorClipLoad = AssetAsyncReferenceManager<AnimationClip>.LoadAsset(falseSonBossPrimeDevastatorClipReference);
                AsyncOperationHandle<EntityStateConfiguration> falseSonPrimeDevastatorConfigurationLoad = AddressableUtil.LoadTempAssetAsync<EntityStateConfiguration>(RoR2_DLC2_FalseSonBoss.EntityStates_FalseSonBoss_PrimeDevastator_asset);

                ParallelProgressCoroutine coroutine = new ParallelProgressCoroutine(progressReceiver);
                coroutine.Add(falseSonBossPrimeDevastatorClipLoad);
                coroutine.Add(falseSonPrimeDevastatorConfigurationLoad);

                yield return coroutine;

                if (!falseSonBossPrimeDevastatorClipLoad.AssertLoaded("FSArmature|BossPrimaryDevastator") ||
                    !falseSonPrimeDevastatorConfigurationLoad.AssertLoaded("EntityStates.FalseSonBoss.PrimeDevastator"))
                {
                    yield break;
                }

                if (!falseSonPrimeDevastatorConfigurationLoad.Result.TryGetFieldValue(nameof(EntityStates.FalseSonBoss.PrimeDevastator.blastRadius), out float baseRadius))
                {
                    Log.Error("Failed to get EntityStates.FalseSonBoss.PrimeDevastator.blastRadius field");
                    yield break;
                }

                AnimationEvent[] events = falseSonBossPrimeDevastatorClipLoad.Result.events;
                bool eventsChanged = false;
                bool foundCreateImpactEffectEvent = false;

                foreach (AnimationEvent evnt in events)
                {
                    if (evnt.functionName == nameof(AnimationEvents.CreatePrefab) &&
                        evnt.objectReferenceParameter is GameObject explosionEffectPrefab && explosionEffectPrefab)
                    {
                        GameObject falseSonBossPrimeDevastatorImpactScaleFixPrefab = EffectScalingFixer.CreateFixedScalingCopy(explosionEffectPrefab, baseRadius);
                        falseSonBossPrimeDevastatorImpactScaleFixPrefab.name += "_PrimeDevastator";

                        falseSonBossPrimeDevastatorImpactScaleFixPrefab.EnsureComponent<LocalEffectOwnership>();

                        ExplosionRangeIndicatorScaler scaler = falseSonBossPrimeDevastatorImpactScaleFixPrefab.EnsureComponent<ExplosionRangeIndicatorScaler>();
                        scaler.ExplosionInfoIndex = ExplosionInfoIndex.FalseSonBossPrimeDevastator;
                        scaler.IndicatorTransforms = new Transform[] { falseSonBossPrimeDevastatorImpactScaleFixPrefab.transform };

                        evnt.objectReferenceParameter = falseSonBossPrimeDevastatorImpactScaleFixPrefab;

                        contentPack.effectDefs.Add(new EffectDef(falseSonBossPrimeDevastatorImpactScaleFixPrefab));

                        eventsChanged = true;
                        foundCreateImpactEffectEvent = true;
                    }
                }

                if (eventsChanged)
                {
                    falseSonBossPrimeDevastatorClipLoad.Result.events = events;
                }
                else
                {
                    if (!foundCreateImpactEffectEvent)
                    {
                        Log.Error($"Failed to find create impact effect animation event(s) in {falseSonBossPrimeDevastatorClipLoad.Result.name}");
                    }

                    AssetAsyncReferenceManager<AnimationClip>.UnloadAsset(falseSonBossPrimeDevastatorClipReference);
                }
            }

            coroutine.AddProgressCoroutine(falseSonBossPrimeDevastatorScaleFixAsync, args.ContentPack);

            static IEnumerator golemClapScaleFixAsync<TProgress>(ExtendedContentPack contentPack, TProgress progressReceiver)
                where TProgress : IProgress<float>
            {
                AssetReferenceT<AnimationClip> golemClapClipReference = new AssetReferenceT<AnimationClip>(RoR2_Base_Golem.mdlGolem_fbx_GolemArmature_Smack_);
                AsyncOperationHandle<AnimationClip> golemClapClipLoad = AssetAsyncReferenceManager<AnimationClip>.LoadAsset(golemClapClipReference);
                AsyncOperationHandle<EntityStateConfiguration> golemClapConfigurationLoad = AddressableUtil.LoadTempAssetAsync<EntityStateConfiguration>(RoR2_Base_Golem.EntityStates_GolemMonster_ClapState_asset);

                ParallelProgressCoroutine coroutine = new ParallelProgressCoroutine(progressReceiver);
                coroutine.Add(golemClapClipLoad);
                coroutine.Add(golemClapConfigurationLoad);

                yield return coroutine;

                if (!golemClapClipLoad.AssertLoaded("GolemArmature|Smack") ||
                    !golemClapConfigurationLoad.AssertLoaded("EntityStates.GolemMonster.ClapState"))
                {
                    yield break;
                }

                if (!golemClapConfigurationLoad.Result.TryGetFieldValue(nameof(EntityStates.GolemMonster.ClapState.radius), out float baseRadius))
                {
                    Log.Error("Failed to get EntityStates.GolemMonster.ClapState.radius field");
                    yield break;
                }

                AnimationEvent[] events = golemClapClipLoad.Result.events;
                bool eventsChanged = false;
                bool foundCreateImpactEffectEvent = false;

                foreach (AnimationEvent evnt in events)
                {
                    if (evnt.functionName == nameof(AnimationEvents.CreatePrefab) &&
                        evnt.objectReferenceParameter is GameObject explosionEffectPrefab && explosionEffectPrefab)
                    {
                        GameObject golemClapImpactScaleFixPrefab = EffectScalingFixer.CreateFixedScalingCopy(explosionEffectPrefab, baseRadius);
                        golemClapImpactScaleFixPrefab.name += "_GolemClap";

                        golemClapImpactScaleFixPrefab.EnsureComponent<LocalEffectOwnership>();

                        ExplosionRangeIndicatorScaler scaler = golemClapImpactScaleFixPrefab.EnsureComponent<ExplosionRangeIndicatorScaler>();
                        scaler.ExplosionInfoIndex = ExplosionInfoIndex.GolemClap;
                        scaler.IndicatorTransforms = new Transform[] { golemClapImpactScaleFixPrefab.transform };

                        evnt.objectReferenceParameter = golemClapImpactScaleFixPrefab;

                        contentPack.effectDefs.Add(new EffectDef(golemClapImpactScaleFixPrefab));

                        eventsChanged = true;
                        foundCreateImpactEffectEvent = true;
                    }
                }

                if (eventsChanged)
                {
                    golemClapClipLoad.Result.events = events;
                }
                else
                {
                    if (!foundCreateImpactEffectEvent)
                    {
                        Log.Error($"Failed to find create impact effect animation event(s) in {golemClapClipLoad.Result.name}");
                    }

                    AssetAsyncReferenceManager<AnimationClip>.UnloadAsset(golemClapClipReference);
                }
            }

            coroutine.AddProgressCoroutine(golemClapScaleFixAsync, args.ContentPack);

            static IEnumerator impBossBlinkScaleFixAsync<TProgress>(TProgress progressReceiver)
                where TProgress : IProgress<float>
            {
                AsyncOperationHandle<EntityStateConfiguration> impBossBlinkConfigurationLoad = AddressableUtil.LoadAssetAsync<EntityStateConfiguration>(RoR2_Base_ImpBoss.EntityStates_ImpBossMonster_BlinkState_asset);

                yield return impBossBlinkConfigurationLoad.AsProgressCoroutine(progressReceiver);

                if (!impBossBlinkConfigurationLoad.AssertLoaded("EntityStates.ImpBossMonster.BlinkState"))
                    yield break;

                if (!impBossBlinkConfigurationLoad.Result.TryGetFieldValue(nameof(EntityStates.ImpBossMonster.BlinkState.blastAttackRadius), out float baseRadius))
                {
                    Log.Error("Failed to get EntityStates.ImpBossMonster.BlinkState.blastAttackRadius field");
                    yield break;
                }

                if (impBossBlinkConfigurationLoad.Result.TryGetFieldValue(nameof(EntityStates.ImpBossMonster.BlinkState.blinkPrefab), out GameObject impBossBlinkPrefab))
                {
                    EffectDef impBossBlinkScaleFixPrefab = EffectScalingFixer.GetOrCreateFixedScalingCopy(impBossBlinkPrefab, baseRadius);
                    if (impBossBlinkScaleFixPrefab != null)
                    {
                        _impBossBlinkScaleFixPrefab = impBossBlinkScaleFixPrefab.prefab;
                    }
                }
                else
                {
                    Log.Error("Failed to get EntityStates.ImpBossMonster.BlinkState.blinkPrefab field");
                }

                if (impBossBlinkConfigurationLoad.Result.TryGetFieldValue(nameof(EntityStates.ImpBossMonster.BlinkState.blinkDestinationPrefab), out GameObject impBossBlinkDestinationPrefab))
                {
                    GameObject impBossBlinkDestinationScaleFixPrefab = EffectScalingFixer.CreateFixedScalingCopy(impBossBlinkDestinationPrefab, baseRadius);
                    if (impBossBlinkDestinationScaleFixPrefab)
                    {
                        impBossBlinkDestinationScaleFixPrefab.EnsureComponent<EffectManagerHelper>();
                        impBossBlinkDestinationScaleFixPrefab.EnsureComponent<LocalEffectOwnership>();

                        ExplosionRangeIndicatorScaler scaler = impBossBlinkDestinationScaleFixPrefab.EnsureComponent<ExplosionRangeIndicatorScaler>();
                        scaler.ExplosionInfoIndex = ExplosionInfoIndex.ImpBossBlink;
                        scaler.IndicatorTransforms = new Transform[] { impBossBlinkDestinationScaleFixPrefab.transform };

                        if (!impBossBlinkConfigurationLoad.Result.TrySetFieldValue(nameof(EntityStates.ImpBossMonster.BlinkState.blinkDestinationPrefab), impBossBlinkDestinationScaleFixPrefab))
                        {
                            Log.Error("Failed to set EntityStates.ImpBossMonster.BlinkState.blinkDestinationPrefab field");
                        }
                    }
                }
                else
                {
                    Log.Error("Failed to get EntityStates.ImpBossMonster.BlinkState.blinkDestinationPrefab field");
                }
            }

            coroutine.AddProgressCoroutine(impBossBlinkScaleFixAsync);

            static IEnumerator parentGroundSlamScaleFixAsync<TProgress>(TProgress progressReceiver)
                where TProgress : IProgress<float>
            {
                AssetReferenceT<AnimationClip> parentGroundSlamClipReference = new AssetReferenceT<AnimationClip>(RoR2_Base_Parent.mdlParent_fbx_ParentArmature_Slam_);
                AsyncOperationHandle<AnimationClip> parentGroundSlamClipLoad = AssetAsyncReferenceManager<AnimationClip>.LoadAsset(parentGroundSlamClipReference);
                AsyncOperationHandle<EntityStateConfiguration> parentGroundSlamConfigurationLoad = AddressableUtil.LoadTempAssetAsync<EntityStateConfiguration>(RoR2_Base_Parent.EntityStates_ParentMonster_GroundSlam_asset);

                ParallelProgressCoroutine coroutine = new ParallelProgressCoroutine(progressReceiver);
                coroutine.Add(parentGroundSlamClipLoad);
                coroutine.Add(parentGroundSlamConfigurationLoad);

                yield return coroutine;

                if (!parentGroundSlamClipLoad.AssertLoaded("ParentArmature|Slam") ||
                    !parentGroundSlamConfigurationLoad.AssertLoaded("EntityStates.ParentMonster.GroundSlam"))
                {
                    yield break;
                }

                if (!parentGroundSlamConfigurationLoad.Result.TryGetFieldValue(nameof(EntityStates.ParentMonster.GroundSlam.radius), out float baseRadius))
                {
                    Log.Error("Failed to get EntityStates.ParentMonster.GroundSlam.radius field");
                    yield break;
                }

                AnimationEvent[] events = parentGroundSlamClipLoad.Result.events;
                bool eventsChanged = false;
                bool foundCreateImpactEffectEvent = false;

                foreach (AnimationEvent evnt in events)
                {
                    if (evnt.functionName == nameof(AnimationEvents.CreateEffect) &&
                        evnt.objectReferenceParameter is GameObject explosionEffectPrefab && explosionEffectPrefab)
                    {
                        EffectDef parentGroundSlamImpactScaleFixPrefab = EffectScalingFixer.GetOrCreateFixedScalingCopy(explosionEffectPrefab, baseRadius);
                        if (parentGroundSlamImpactScaleFixPrefab != null)
                        {
                            evnt.objectReferenceParameter = parentGroundSlamImpactScaleFixPrefab.prefab;
                            AnimationEffectSetExplosionScalePatch.SetEncodedExplosionIndex(evnt, ExplosionInfoIndex.ParentGroundSlam);

                            eventsChanged = true;
                        }

                        foundCreateImpactEffectEvent = true;
                    }
                }

                if (eventsChanged)
                {
                    parentGroundSlamClipLoad.Result.events = events;
                }
                else
                {
                    if (!foundCreateImpactEffectEvent)
                    {
                        Log.Error($"Failed to find create impact effect animation event(s) in {parentGroundSlamClipLoad.Result.name}");
                    }

                    AssetAsyncReferenceManager<AnimationClip>.UnloadAsset(parentGroundSlamClipReference);
                }
            }

            coroutine.AddProgressCoroutine(parentGroundSlamScaleFixAsync);

            static IEnumerator commandoSabotageExplosionScaleFixAsync<TProgress>(ExtendedContentPack contentPack, TProgress progressReceiver)
                where TProgress : IProgress<float>
            {
                AsyncOperationHandle<GameObject> sabotageExplosionPrefabLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_Base_Commando.CommandoStickyGrenadeExplosion2_prefab);
                sabotageExplosionPrefabLoad.OnSuccess(sabotageExplosionPrefab =>
                {
                    _commandoSabotageExplosionScalingFixPrefab = sabotageExplosionPrefab.InstantiateClone(sabotageExplosionPrefab.name + "_ScaleFix", false);

                    if (_commandoSabotageExplosionScalingFixPrefab.ExpectComponent(out EffectComponent effectComponent))
                    {
                        effectComponent.applyScale = true;
                    }

                    contentPack.effectDefs.Add(new EffectDef(_commandoSabotageExplosionScalingFixPrefab));
                });

                return sabotageExplosionPrefabLoad.AsProgressCoroutine(progressReceiver);
            }

            coroutine.AddProgressCoroutine(commandoSabotageExplosionScaleFixAsync, args.ContentPack);

            static IEnumerator warpGateTeleportEffectScaleFixAsync<TProgress>(TProgress progressReceiver)
                where TProgress : IProgress<float>
            {
                AsyncOperationHandle<GameObject> warpGateVehicleLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_DLC4_CursedBook.WarpGateVehicle_prefab);

                yield return warpGateVehicleLoad.AsProgressCoroutine(progressReceiver);

                if (!warpGateVehicleLoad.AssertLoaded())
                {
                    yield break;
                }

                if (warpGateVehicleLoad.Result.ExpectComponent(out WarpGateVehicleController warpGateVehicleController) && warpGateVehicleController.teleportEffectPrefab)
                {
                    EffectDef fixedScalingEffectDef = EffectScalingFixer.GetOrCreateFixedScalingCopy(warpGateVehicleController.teleportEffectPrefab, warpGateVehicleController.blastRadius);
                    if (fixedScalingEffectDef != null)
                    {
                        _warpGateTeleportEffectScalingFixPrefab = fixedScalingEffectDef.prefab;
                    }
                }
            }

            coroutine.AddProgressCoroutine(warpGateTeleportEffectScaleFixAsync);

            static IEnumerator simplePrefabEffectScaleFixAsync<TProgress, TBaseRadiusProvider, TPipelineFixProvider, TPipelineOutputHandler, TPipelineResult>(string effectAssetGuid, TBaseRadiusProvider baseRadiusProvider, EffectScaleFixPipeline<TPipelineFixProvider, TPipelineOutputHandler, TPipelineResult> pipeline, TProgress progressReceiver)
                where TProgress : IProgress<float>
                where TBaseRadiusProvider : IEffectScaleFixBaseRadiusProvider
                where TPipelineFixProvider : IEffectScaleFixProvider<TPipelineResult>
                where TPipelineOutputHandler : IEffectScaleFixOutput<TPipelineResult>
            {
                AsyncOperationHandle<GameObject> effectPrefabLoad = AddressableUtil.LoadAssetAsync<GameObject>(effectAssetGuid, pipeline.AllowUnloadingSourceAsset ? AsyncReferenceHandleUnloadType.Preload : AsyncReferenceHandleUnloadType.AtWill);

                yield return effectPrefabLoad.AsProgressCoroutine(progressReceiver);

                if (!effectPrefabLoad.AssertLoaded())
                    yield break;

                EffectScaleFixContext context = EffectScaleFixContext.instance;

                if (!baseRadiusProvider.TryGetBaseRadius(context, out float baseRadius))
                {
                    yield break;
                }

                pipeline.Run(effectPrefabLoad.Result, baseRadius, context);
            }

            static IEnumerator simpleEntityStateEffectScaleFixAsync<TProgress, TBaseRadiusProvider, TPipelineFixProvider, TPipelineOutputHandler, TPipelineResult>(string stateConfigAssetGuid, TBaseRadiusProvider baseRadiusProvider, string effectPrefabFieldName, EffectScaleFixPipeline<TPipelineFixProvider, TPipelineOutputHandler, TPipelineResult> pipeline, TProgress progressReceiver)
                where TProgress : IProgress<float>
                where TBaseRadiusProvider : IEffectScaleFixBaseRadiusProvider
                where TPipelineFixProvider : IEffectScaleFixProvider<TPipelineResult>
                where TPipelineOutputHandler : IEffectScaleFixOutput<TPipelineResult>
            {
                AsyncOperationHandle<EntityStateConfiguration> entityStateConfigLoad = AddressableUtil.LoadAssetAsync<EntityStateConfiguration>(stateConfigAssetGuid, pipeline.AllowUnloadingSourceAsset ? AsyncReferenceHandleUnloadType.Preload : AsyncReferenceHandleUnloadType.AtWill);

                PartitionedProgress<TProgress> totalProgress = new PartitionedProgress<TProgress>(progressReceiver);
                ProgressPartition entityStateConfigLoadProgress = totalProgress.AddPartition();
                ProgressPartition effectPrefabLoadProgress = totalProgress.AddPartition();

                yield return entityStateConfigLoad.AsProgressCoroutine(entityStateConfigLoadProgress);

                if (!entityStateConfigLoad.AssertLoaded())
                {
                    yield break;
                }

                EntityStateEffectScaleFixContext context = new EntityStateEffectScaleFixContext(entityStateConfigLoad.Result, effectPrefabFieldName);

                if (!baseRadiusProvider.TryGetBaseRadius(context, out float baseRadius))
                {
                    yield break;
                }

                FieldInfo effectPrefabField = entityStateConfigLoad.Result.GetSerializedFieldInfo(effectPrefabFieldName);
                if (effectPrefabField == null)
                {
                    Log.Error($"Failed to find serialized field '{effectPrefabFieldName}' in {entityStateConfigLoad.Result}");
                    yield break;
                }

                GameObject effectPrefab;

                if (effectPrefabField.FieldType == typeof(GameObject))
                {
                    if (!entityStateConfigLoad.Result.TryGetFieldValue(effectPrefabFieldName, out effectPrefab))
                    {
                        effectPrefab = null;
                    }

                    effectPrefabLoadProgress.Report(1f);
                }
                else if (effectPrefabField.FieldType == typeof(EntityStateGameObject))
                {
                    if (entityStateConfigLoad.Result.TryGetFieldValue(effectPrefabFieldName, out EntityStateGameObject effectPrefabReference))
                    {
                        CoroutineResult<GameObject> effectPrefabLoadResult = CoroutineResultPool<GameObject>.instance.Request();
                        try
                        {
                            yield return AddressableUtil.LoadTempAssetOrDirectReferenceAsync(effectPrefabReference, effectPrefabLoadProgress, effectPrefabLoadResult);
                        }
                        finally
                        {
                            effectPrefab = effectPrefabLoadResult.Value;
                            effectPrefabLoadResult = CoroutineResultPool<GameObject>.instance.Return(effectPrefabLoadResult);
                        }
                    }
                    else
                    {
                        effectPrefab = null;
                    }
                }
                else
                {
                    effectPrefabLoadProgress.Report(1f);
                    Log.Error($"Unsupported field type {effectPrefabField.FieldType.FullName} ({effectPrefabFieldName}) in {entityStateConfigLoad.Result}");
                    yield break;
                }

                if (effectPrefab)
                {
                    pipeline.Run(effectPrefab, baseRadius, context);
                }
                else
                {
                    Log.Warning($"Null effect prefab at '{effectPrefabFieldName}' in {entityStateConfigLoad.Result}");
                }
            }

            coroutine.AddProgressCoroutine(
                simplePrefabEffectScaleFixAsync, RoR2_Base_Lightning.LightningStrikeImpact_prefab,
                new EffectScaleFixConstantBaseRadiusProvider(LightningStrikeOrbRadius),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_lightningStrikeScalingFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simplePrefabEffectScaleFixAsync, RoR2_Base_LightningStrikeOnHit.SimpleLightningStrikeImpact_prefab,
                new EffectScaleFixConstantBaseRadiusProvider(SimpleLightningStrikeOrbRadius),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_simpleLightningStrikeScalingFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_Base_Bandit2.EntityStates_Bandit2_StealthMode_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.Bandit2.StealthMode.blastAttackRadius)),
                nameof(EntityStates.Bandit2.StealthMode.smokeBombEffectPrefab),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_banditSmokeBombScalingFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_Base_Brother.EntityStates_BrotherMonster_FistSlam_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.BrotherMonster.FistSlam.radius)),
                nameof(EntityStates.BrotherMonster.FistSlam.slamImpactEffect),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_brotherFistSlamImpactScaleFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_Base_Brother.EntityStates_BrotherMonster_WeaponSlam_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.BrotherMonster.WeaponSlam.radius)),
                nameof(EntityStates.BrotherMonster.WeaponSlam.slamImpactEffect),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_brotherWeaponSlamImpactScaleFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_Base_Golem.EntityStates_GolemMonster_FireLaser_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.GolemMonster.FireLaser.blastRadius)),
                nameof(EntityStates.GolemMonster.FireLaser.hitEffectPrefab),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_golemLaserImpactScaleFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_DLC2_Halcyonite.EntityStates_HalcyoniteMonster_TriLaser_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.Halcyonite.TriLaser.blastRadius)),
                nameof(EntityStates.Halcyonite.TriLaser.hitEffectPrefab),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_halcyoniteTriLaserImpactScaleFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_Base_ImpBoss.EntityStates_ImpBossMonster_GroundPound_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.ImpBossMonster.GroundPound.blastAttackRadius)),
                nameof(EntityStates.ImpBossMonster.GroundPound.slamEffectPrefab),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_impBossGroundPoundSlamScaleFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_Base_Mage.EntityStates_Mage_FlyUpState_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.Mage.FlyUpState.blastAttackRadius)),
                nameof(EntityStates.Mage.FlyUpState.blinkPrefab),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_mageFlyUpBlinkScaleFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_DLC4_Enforcer.EntityStates_Enforcer_ShieldSlamImpact_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.Enforcer.ShieldSlamImpact.slamRadius)),
                nameof(EntityStates.Enforcer.ShieldSlamImpact.slamEffectPrefab),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_enforcerLeapImpactScalingFixPrefab)))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_DLC4_LilReaper.EntityStates_LilReaper_SpawnState_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.LilReaper.SpawnState.stunRadius)),
                nameof(EntityStates.LilReaper.SpawnState.effectPrefab),
                EffectScaleFixPipelineFactory<GameObject>.Create(
                    new GameObjectEffectScaleFixProvider(),
                    new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_lilReaperSpawnVFXScalingFixPrefab))));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_DLC3_Drone_Tech.EntityStates_Drone_Command_CommandCleanup_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.Drone.Command.CommandCleanup.radius)),
                nameof(EntityStates.Drone.Command.CommandCleanup.effectPrefab),
                EffectScaleFixPipelineFactory<GameObject>.Create(
                    new GameObjectEffectScaleFixProvider(),
                    new EffectScaleFixAssignFieldOutput<GameObject>(nameof(_droneTechCommandCleanupDroneVacuumScalingFixPrefab))));

            void addJunkCubeDamageStateScaleFix(string damageStateGuid)
            {
                coroutine.AddProgressCoroutine(
                    simpleEntityStateEffectScaleFixAsync, damageStateGuid,
                    new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.JunkCube.Damage.DamageRadius)),
                    nameof(EntityStates.JunkCube.Damage.AttackVfxPrefab),
                    EffectScaleFixPipelineFactory<EffectDef>.Create(
                        new CachedEffectDefScaleFixProvider(),
                        EffectScaleFixTransformerFactory.EffectDefToPrefab(new EffectScaleFixEntityStateFieldOutput())));
            }

            addJunkCubeDamageStateScaleFix(RoR2_DLC3_Drifter.JunkCube_DamageSmall_asset);
            addJunkCubeDamageStateScaleFix(RoR2_DLC3_Drifter.JunkCube_DamageMedium_asset);
            addJunkCubeDamageStateScaleFix(RoR2_DLC3_Drifter.JunkCube_DamageLarge_asset);

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_DLC3_Drifter.EntityStates_JunkCube_Launched_asset,
                new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.JunkCube.Launched.blastRadius)),
                nameof(EntityStates.JunkCube.Launched.impactEffectPrefab),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(new EffectScaleFixEntityStateFieldOutput())));

            void addJunkCubeDeathStateScaleFix(string deathStateGuid)
            {
                coroutine.AddProgressCoroutine(
                    simpleEntityStateEffectScaleFixAsync, deathStateGuid,
                    new EffectScaleFixEntityStateFieldBaseRadiusProvider(nameof(EntityStates.JunkCube.DeathState.explosionRadius)),
                    nameof(EntityStates.JunkCube.DeathState.explosionEffectPrefab),
                    EffectScaleFixPipelineFactory<EffectDef>.Create(
                        new CachedEffectDefScaleFixProvider(),
                        EffectScaleFixTransformerFactory.EffectDefToPrefab(new EffectScaleFixEntityStateFieldOutput())));
            }

            addJunkCubeDeathStateScaleFix(RoR2_DLC3_Drifter.JunkCube_DeathSmall_asset);
            addJunkCubeDeathStateScaleFix(RoR2_DLC3_Drifter.JunkCube_DeathMedium_asset);
            addJunkCubeDeathStateScaleFix(RoR2_DLC3_Drifter.JunkCube_DeathLarge_asset);

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_DLC3_DefectiveUnit.DefectiveUnit_Detonate_asset,
                new EffectScaleFixConstantBaseRadiusProvider(DefectiveUnitDetonateBlastRadius),
                nameof(EntityStates.DefectiveUnit.Detonate.chargeEffectPrefab),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixEntityStateFieldOutput())));

            coroutine.AddProgressCoroutine(
                simpleEntityStateEffectScaleFixAsync, RoR2_DLC3_DefectiveUnit.DefectiveUnit_Detonate_asset,
                new EffectScaleFixConstantBaseRadiusProvider(DefectiveUnitDetonateBlastRadius),
                nameof(EntityStates.DefectiveUnit.Detonate.detonateVFX),
                EffectScaleFixPipelineFactory<EffectDef>.Create(
                    new CachedEffectDefScaleFixProvider(),
                    EffectScaleFixTransformerFactory.EffectDefToPrefab(
                        new EffectScaleFixEntityStateFieldOutput())));

            return coroutine;
        }

        [SystemInitializer]
        private static void Init()
        {
            static void beaconImpactIndicatorScaler(string beaconGuid)
            {
                AddressableUtil.LoadAssetAsync<GameObject>(beaconGuid).OnSuccess(static beaconPrefab =>
                {
                    Transform indicatorRoot = beaconPrefab.transform.Find("Inactive");
                    if (!indicatorRoot)
                    {
                        Log.Error($"Failed to find prediction VFX for beacon prefab: {beaconPrefab}");
                        return;
                    }

                    foreach (ParticleSystem particleSystem in indicatorRoot.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ParticleSystem.MainModule main = particleSystem.main;
                        if (main.scalingMode == ParticleSystemScalingMode.Local)
                        {
                            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

                            // HACK: Assume all child particle systems are not children of each other, and assume no rotation
                            particleSystem.transform.localScale = Vector3.Scale(particleSystem.transform.localScale, particleSystem.transform.lossyScale.Inverse());
                        }
                    }

                    ExplosionRangeIndicatorScaler indicatorScaler = beaconPrefab.EnsureComponent<ExplosionRangeIndicatorScaler>();
                    indicatorScaler.ExplosionInfoIndex = ExplosionInfoIndex.CaptainSupplyDropImpact;
                    indicatorScaler.IndicatorTransforms = new Transform[] { indicatorRoot };
                });
            }

            beaconImpactIndicatorScaler(RoR2_Base_Captain.CaptainSupplyDrop__Base_prefab);
            beaconImpactIndicatorScaler(RoR2_Base_Captain.CaptainSupplyDrop__EquipmentRestock_prefab);
            beaconImpactIndicatorScaler(RoR2_Base_Captain.CaptainSupplyDrop__Hacking_prefab);
            beaconImpactIndicatorScaler(RoR2_Base_Captain.CaptainSupplyDrop__Healing_prefab);
            beaconImpactIndicatorScaler(RoR2_Base_Captain.CaptainSupplyDrop__Plating_prefab);
            beaconImpactIndicatorScaler(RoR2_Base_Captain.CaptainSupplyDrop__Shocking_prefab);

            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_DLC2_FalseSon.FalseSonMeridiansWillIndicator_prefab).OnSuccess(meridiansWillIndicator =>
            {
                meridiansWillIndicator.EnsureComponent<GenericOwnership>();

                ExplosionRangeIndicatorScaler explosionRangeIndicatorScaler = meridiansWillIndicator.EnsureComponent<ExplosionRangeIndicatorScaler>();
                explosionRangeIndicatorScaler.ExplosionInfoIndex = ExplosionInfoIndex.MeridiansWill;
                explosionRangeIndicatorScaler.IndicatorTransforms = new Transform[] { meridiansWillIndicator.transform };
            });

            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_Engi.EngiMine_prefab).OnSuccess(engiMinePrefab =>
            {
                using var _ = ListPool<Transform>.RentCollection(out List<Transform> indicatorTransforms);

                Transform weakIndicator = engiMinePrefab.transform.Find("WeakIndicator");
                if (weakIndicator)
                {
                    indicatorTransforms.Add(weakIndicator);
                }
                else
                {
                    Log.Warning($"Failed to find WeakIndicator transform on {engiMinePrefab}");
                }

                Transform strongIndicator = engiMinePrefab.transform.Find("StrongIndicator");
                if (strongIndicator)
                {
                    indicatorTransforms.Add(strongIndicator);
                }
                else
                {
                    Log.Warning($"Failed to find StrongIndicator transform on {engiMinePrefab}");
                }

                if (indicatorTransforms.Count > 0 && !engiMinePrefab.TryGetComponent(out ExplosionRangeIndicatorScaler indicatorScaler))
                {
                    indicatorScaler = engiMinePrefab.AddComponent<ExplosionRangeIndicatorScaler>();
                    indicatorScaler.ExplosionInfoIndex = ExplosionInfoIndex.EngiMine;
                    indicatorScaler.IndicatorTransforms = indicatorTransforms.ToArray();
                }
            });

            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_Captain.CaptainAirstrikeGhost1_prefab).OnSuccess(captainAirstrikeGhostPrefab =>
            {
                Transform expanderTransform = captainAirstrikeGhostPrefab.transform.Find("Expander");
                if (!expanderTransform)
                {
                    Log.Error($"Failed to find Expander child on {captainAirstrikeGhostPrefab}");
                    return;
                }

                if (!captainAirstrikeGhostPrefab.TryGetComponent(out ExplosionRangeIndicatorScaler indicatorScaler))
                {
                    indicatorScaler = captainAirstrikeGhostPrefab.AddComponent<ExplosionRangeIndicatorScaler>();
                    indicatorScaler.IndicatorTransforms = new Transform[] { expanderTransform };
                }
            });

            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_Captain.CaptainAirstrikeAltGhost_prefab).OnSuccess(captainAirstrikeAltGhostPrefab =>
            {
                using var _ = ListPool<Transform>.RentCollection(out List<Transform> indicatorTransforms);

                for (int i = captainAirstrikeAltGhostPrefab.transform.childCount - 1; i >= 0; i--)
                {
                    indicatorTransforms.Add(captainAirstrikeAltGhostPrefab.transform.GetChild(i));
                }

                if (indicatorTransforms.Count > 0)
                {
                    if (!captainAirstrikeAltGhostPrefab.TryGetComponent(out ExplosionRangeIndicatorScaler indicatorScaler))
                    {
                        indicatorScaler = captainAirstrikeAltGhostPrefab.AddComponent<ExplosionRangeIndicatorScaler>();
                        indicatorScaler.IndicatorTransforms = indicatorTransforms.ToArray();
                    }
                }
                else
                {
                    Log.Warning($"Failed to find indicator transforms for {captainAirstrikeAltGhostPrefab}");
                }
            });

            // Seed Barrage
            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_Treebot.TreebotMortar2_prefab).OnSuccess(mortarProjectilePrefab =>
            {
                Transform expanderTransform = mortarProjectilePrefab.transform.Find("Expander");
                if (!expanderTransform)
                {
                    Log.Error($"Failed to find Expander child on {mortarProjectilePrefab}");
                    return;
                }

                if (!mortarProjectilePrefab.TryGetComponent(out ExplosionRangeIndicatorScaler indicatorScaler))
                {
                    indicatorScaler = mortarProjectilePrefab.AddComponent<ExplosionRangeIndicatorScaler>();
                    indicatorScaler.IndicatorTransforms = new Transform[] { expanderTransform };
                }
            });

            // Lunar Stakes
            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_DLC2_FalseSon.FalseSonLightningProjectile_prefab).OnSuccess(falseSonLightningProjectilePrefab =>
            {
                Transform areaIndicatorTransform = falseSonLightningProjectilePrefab.transform.Find("TeamAreaIndicator, GroundOnly");
                if (!areaIndicatorTransform)
                {
                    Log.Error($"Failed to find area indicator child on {falseSonLightningProjectilePrefab}");
                    return;
                }

                if (!falseSonLightningProjectilePrefab.TryGetComponent(out ExplosionRangeIndicatorScaler indicatorScaler))
                {
                    indicatorScaler = falseSonLightningProjectilePrefab.AddComponent<ExplosionRangeIndicatorScaler>();
                    indicatorScaler.IndicatorTransforms = new Transform[] { areaIndicatorTransform };
                }
            });
            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_DLC2_FalseSon.FalseSonLightningPredictGhost_prefab).OnSuccess(falseSonLightningProjectileGhostPrefab =>
            {
                Transform particleIndicatorTransform = falseSonLightningProjectileGhostPrefab.transform.Find("ParticleInitial");
                if (!particleIndicatorTransform)
                {
                    Log.Error($"Failed to find area indicator child on {falseSonLightningProjectileGhostPrefab}");
                    return;
                }

                if (!falseSonLightningProjectileGhostPrefab.TryGetComponent(out ExplosionRangeIndicatorScaler indicatorScaler))
                {
                    indicatorScaler = falseSonLightningProjectileGhostPrefab.AddComponent<ExplosionRangeIndicatorScaler>();
                    indicatorScaler.IndicatorTransforms = new Transform[] { particleIndicatorTransform };

                    foreach (ParticleSystem particleSystem in particleIndicatorTransform.GetComponentsInChildren<ParticleSystem>())
                    {
                        ParticleSystem.MainModule main = particleSystem.main;
                        if (main.scalingMode == ParticleSystemScalingMode.Local)
                        {
                            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                            particleSystem.transform.localScale = Vector3.Scale(particleSystem.transform.localScale, particleSystem.transform.lossyScale.Inverse());
                        }
                    }
                }
            });

            // Invalidator projectile
            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_DLC3_DefectiveUnit.ArtilleryLandedChildProjectileGhost_prefab).OnSuccess(artilleryLandedChildProjectileGhost =>
            {
                using var _ = ListPool<Transform>.RentCollection(out List<Transform> indicatorTransforms);

                for (int i = artilleryLandedChildProjectileGhost.transform.childCount - 1; i >= 0; i--)
                {
                    indicatorTransforms.Add(artilleryLandedChildProjectileGhost.transform.GetChild(i));
                }

                if (indicatorTransforms.Count > 0)
                {
                    if (!artilleryLandedChildProjectileGhost.TryGetComponent(out ExplosionRangeIndicatorScaler indicatorScaler))
                    {
                        indicatorScaler = artilleryLandedChildProjectileGhost.AddComponent<ExplosionRangeIndicatorScaler>();
                        indicatorScaler.IndicatorTransforms = indicatorTransforms.ToArray();
                    }
                }
                else
                {
                    Log.Warning($"Failed to find indicator transforms for {artilleryLandedChildProjectileGhost}");
                }
            });

            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_DLC1_ClayGrenadier.ClayGrenadierMortarProjectile_prefab).OnSuccess(mortarProjectilePrefab =>
            {
                if (mortarProjectilePrefab.transform.ExpectChild("Expander", out Transform expanderTransform))
                {
                    if (!mortarProjectilePrefab.TryGetComponent(out ExplosionRangeIndicatorScaler indicatorScaler))
                    {
                        indicatorScaler = mortarProjectilePrefab.AddComponent<ExplosionRangeIndicatorScaler>();
                        indicatorScaler.IndicatorTransforms = new Transform[] { expanderTransform };
                    }
                }
            });

            IL.EntityStates.Chef.RolyPoly.GearShift += getVisualBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody, false);

            IL.EntityStates.Chef.YesChef.OnEnter += getSimpleEffectDataScaleManipulator(emitGetEntityStateAttackerBody);
            IL.EntityStates.Chef.YesChef.FixedUpdate += groupManipulators(getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody), getSimpleSphereSearchRadiusManipulator(emitGetEntityStateAttackerBody));

            IL.EntityStates.Drone.DroneBombardment.BombardmentDroneProjectileEffect.ExecuteRadialAttack += groupManipulators(getSimpleSphereSearchRadiusManipulator(emitGetEntityStateAttackerBody), getSimpleEffectDataScaleManipulator(emitGetEntityStateAttackerBody));
            IL.EntityStates.Drone.DroneBombardment.BombardmentDroneSkill.SpawnBombardmentRays += groupManipulators(getSimpleSphereSearchRadiusManipulator(emitGetEntityStateAttackerBody), getSimpleEffectDataScaleManipulator(emitGetEntityStateAttackerBody));

            IL.EntityStates.JellyfishMonster.JellyNova.OnEnter += JellyNova_ReplaceNovaRadius;

            IL.EntityStates.JunkCube.DeathState.Explode += JunkCube_DeathState_Explode_ReplaceRadius;

            IL.EntityStates.Mage.FlyUpState.OnEnter += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);
            IL.EntityStates.Mage.FlyUpState.CreateBlinkEffect += Mage_FlyUpState_CreateBlinkEffect_ReplaceEffectRadius;

            On.EntityStates.Seeker.Meditate.CalculateBlastEffectScale += Seeker_Meditate_CalculateBlastEffectScale;

            IL.EntityStates.SolusAmalgamator.ShockArmor.OnEnter += getSimpleEffectDataScaleManipulator(emitGetEntityStateAttackerBody);
            IL.EntityStates.SolusAmalgamator.ShockArmor.StartShock += getSimpleEffectDataScaleManipulator(emitGetEntityStateAttackerBody);
            IL.EntityStates.SolusAmalgamator.ShockArmor.ApplyShock += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);

            IL.EntityStates.VagrantMonster.ChargeMegaNova.OnEnter += ChargeMegaNova_ReplaceNovaRadius;
            IL.EntityStates.VagrantMonster.ChargeMegaNova.FixedUpdate += ChargeMegaNova_ReplaceNovaRadius;

            IL.EntityStates.VagrantNovaItem.ChargeState.OnEnter += VagrantNovaItem_ReplaceBlastRadius;
            IL.EntityStates.VagrantNovaItem.DetonateState.OnEnter += VagrantNovaItem_ReplaceBlastRadius;

            IL.RoR2.FireballVehicle.DetonateServer += getVisualBlastAttackRadiusManipulator(emitGetVehicleSeatPassengerBody);

            IL.RoR2.FissureSlamCracksController.DetonateMeteor += getVisualBlastAttackRadiusManipulator(emitGetFissureSlamCracksControllerOwnerBody);
            IL.RoR2.FissureSlamCracksController.DoMeteorEffect += getSimpleEffectDataScaleManipulator(emitGetFissureSlamCracksControllerOwnerBody);

            IL.RoR2.GlobalEventManager.FrozenExplosion += getVisualBlastAttackRadiusManipulator(emitGetMethodParameterBody);

            IL.RoR2.GlobalEventManager.OnHitAllProcess += getVisualBlastAttackRadiusManipulator(emitGetMethodParameterDamageInfoAttackerBody);

            IL.RoR2.GlobalEventManager.ProcIgniteOnKill += groupManipulators(getVisualBlastAttackRadiusManipulator(emitGetMethodParameterDamageReportAttackerBody), getSimpleSphereSearchRadiusManipulator(emitGetMethodParameterDamageReportAttackerBody));
            IL.RoR2.GlobalEventManager.ProcMidasTouch += getVisualBlastAttackRadiusManipulator(emitGetMethodParameterBody);

            On.RoR2.Items.JumpDamageStrikeBodyBehavior.GetRadius += JumpDamageStrikeBodyBehavior_GetRadius_ReplaceRadius;

            IL.RoR2.Projectile.ProjectileExplosion.DetonateServer += getSimpleEffectDataScaleManipulator(emitGetProjectileOwner);
            IL.RoR2.Projectile.ProjectileExplosion.PerformDamage += getSimpleBlastAttackRadiusManipulator(emitGetProjectileOwner);
            IL.RoR2.Projectile.ProjectileImpactExplosionTorus.PerformDamage += getSimpleSphereSearchRadiusManipulator(emitGetProjectileOwner);

            IL.RoR2.SojournVehicle.EndSojournVehicle += getVisualBlastAttackRadiusManipulator(emitGetVehicleSeatPassengerBody);

            IL.RoR2.VoidRaidCrab.LegController.DoToeConcussionBlastAuthority += getVisualBlastAttackRadiusManipulator(emitGetVoidRaidCrabLegControllerMainBody);

            IL.RoR2.WormBodyPositions2.FireImpactBlastAttack += getVisualBlastAttackRadiusManipulator(emitGetBodyComponentBody);

            On.RoR2.Projectile.DroneBallShootableController.Start += DroneBallShootableController_Start_ReplaceRadius;

            IL.EntityStates.Bandit2.StealthMode.FireSmokebomb += StealthMode_FireSmokebomb_ReplaceRadius;

            IL.RoR2.Projectile.ProjectileFunballBehavior.FixedUpdate += getVisualBlastAttackRadiusManipulator(emitGetProjectileOwner);

            IL.EntityStates.CaptainSupplyDrop.HitGroundState.OnEnter += HitGroundState_OnEnter_ReplaceRadius;

            IL.EntityStates.FalseSon.ClubGroundSlam.DetonateAuthority += ClubGroundSlam_DetonateAuthority_ReplaceRadius;

            IL.EntityStates.FalseSon.ChargedClubSwing.DoBlastAttack += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);
            IL.EntityStates.FalseSon.ChargedClubSwing.InitializeBlastAttackAsCharged += ChargedClubSwing_InitializeBlastAttackAsCharged_ReplaceEffectRadius;

            IL.EntityStates.FalseSon.MeridiansWillFire.GetHurtBoxs += getSimpleSphereSearchRadiusManipulator(emitGetEntityStateAttackerBody);

            On.EntityStates.FalseSon.MeridiansWillAim.OnEnter += MeridiansWillAim_OnEnter_SetIndicatorOwner;
            On.EntityStates.FalseSon.MeridiansWillAim.OnExit += MeridiansWillAim_OnExit_UnsetIndicatorOwner;

            IL.EntityStates.FalseSon.StepBrothers.FixedUpdate += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);

            IL.RoR2.Orbs.LightningStrikeOrb.OnArrival += LightningStrikeOrb_OnArrival_ReplaceRadius;

            IL.RoR2.Orbs.SimpleLightningStrikeOrb.OnArrival += SimpleLightningStrikeOrb_OnArrival_ReplaceRadius;

            IL.RoR2.MeteorStormController.FixedUpdate += MeteorStormController_FixedUpdate_ReplaceRadius;
            IL.RoR2.MeteorStormController.DetonateMeteor += MeteorStormController_DetonateMeteor_ReplaceRadius;

            IL.RoR2.MeteorStormController.DoMeteorEffect += MeteorStormController_DoMeteorEffect_ReplaceTravelEffectRadius;

            IL.EntityStates.BrotherMonster.FistSlam.FixedUpdate += FistSlam_FixedUpdate_ReplaceRadius;
            IL.EntityStates.BrotherMonster.WeaponSlam.FixedUpdate += WeaponSlam_FixedUpdate_ReplaceRadius;

            IL.EntityStates.FalseSonBoss.FissureSlam.DetonateAuthority += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);

            IL.EntityStates.FalseSonBoss.CorruptedPathsDash.FixedUpdate += CorruptedPathsDash_FixedUpdate_ReplaceRadius;

            IL.EntityStates.FalseSonBoss.PrimeDevastator.DetonateAuthority += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);

            IL.EntityStates.GolemMonster.ClapState.DoAttack += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);

            IL.EntityStates.GolemMonster.FireLaser.OnEnter += FireLaser_OnEnter_ReplaceRadius;

            IL.EntityStates.Halcyonite.TriLaser.FireTriLaser += TriLaser_FireTriLaser_ReplaceRadius;

            IL.EntityStates.ImpBossMonster.BlinkState.ExitCleanup += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);
            IL.EntityStates.ImpBossMonster.BlinkState.CreateBlinkEffect += ImpBoss_BlinkState_CreateBlinkEffect_ReplaceRadius;
            IL.EntityStates.ImpBossMonster.BlinkState.FixedUpdate += ImpBoss_BlinkState_FixedUpdate_SetBlinkDestinationEffectOwner;

            IL.EntityStates.ImpBossMonster.GroundPound.OnEnter += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);
            IL.EntityStates.ImpBossMonster.GroundPound.FixedUpdate += ImpBoss_GroundPound_FixedUpdate_ReplaceEffectRadius;

            IL.EntityStates.ParentMonster.GroundSlam.DoAttackAuthority += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);

            IL.EntityStates.AimThrowableBaseAimOnly.PopulateTrajectoryInfo += AimThrowableBaseAimOnly_PopulateTrajectoryInfo;

            IL.RoR2.Projectile.LunarStakesLightningController.FireLightning += LunarStakesLightningController_FixProjectileInitializeDispatch;
            IL.RoR2.Projectile.LunarStakesLightningController.FireLastLightning += LunarStakesLightningController_FixProjectileInitializeDispatch;

            On.RoR2.LightningStrikeInstance.Initialize += LightningStrikeInstance_Initialize;

            On.EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState.OnEnter += Commando_StickyGrenade_StickyGrenadeExplodeState_OnEnter_SetChargeEffectScale;
            IL.EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState.Fire += groupManipulators(getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody), Commando_StickyGrenade_StickyGrenadeExplodeState_Fire_ReplaceExplodeChainRadius, Commando_StickyGrenade_StickyGrenadeExplodeState_Fire_ReplaceEffectRadius);

            IL.EntityStates.Enforcer.KineticChargeExplode.FixedUpdate += getVisualBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody, false);

            On.EntityStates.Enforcer.ShieldLeap.UpdateIndicator += Enforcer_ShieldLeap_UpdateIndicator_ReplaceRadius;

            IL.EntityStates.Enforcer.ShieldSlamImpact.OnEnter += Enforcer_ShieldSlamImpact_OnEnter_ReplaceRadius;

            On.RoR2.Items.BigmanController.GetCurrentSize += BigmanController_GetCurrentSize_ReplaceRadius;

            On.EntityStates.Acolyte.FinishReturn.OnEnter += Acolyte_FinishReturn_OnEnter;
            On.EntityStates.Acolyte.TransformBackpack.OnEnter += Acolyte_TransformBackpack_OnEnter;

            IL.RoR2.Projectile.AcolyteJavelinProjectile.Detonate += getVisualBlastAttackRadiusManipulator(emitGetProjectileOwner, false);

            On.EntityStates.LilReaper.SpawnState.OnEnter += LilReaper_SpawnState_OnEnter_ReplaceStunRadius;
            IL.EntityStates.LilReaper.SpawnState.OnEnter += LilReaper_SpawnState_OnEnter_ReplaceSpawnEffectRadius;

            IL.EntityStates.LilReaper.Weapon.SoulStorm.Fire += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);
            On.EntityStates.LilReaper.Weapon.AimSoulStorm.UpdateAreaIndicator += LilReaper_AimSoulStorm_UpdateAreaIndicator_ReplaceRadius;

            IL.EntityStates.Drone.Command.CommandCleanup.Fire += getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody);
            On.EntityStates.Drone.Command.CommandCleanup.FixedUpdate += Drone_CommandCleanup_CommandCleanup_FixedUpdate_UpdateIndicatorRadius;

            IL.RoR2.WarpGateVehicleController.DoBlastAttackAuthority += getSimpleBlastAttackRadiusManipulator(emitGetVehicleSeatPassengerBody);
            On.RoR2.WarpGateVehicleController.UpdateVisuals += WarpGateVehicleController_UpdateVisuals_ReplaceIndicatorRadius;
            IL.RoR2.WarpGateVehicleController.OnPassengerExit += WarpGateVehicleController_OnPassengerExit_ReplaceEffectRadius;

            IL.EntityStates.DefectiveUnit.Detonate.FixedUpdate += groupManipulators(getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody), DefectiveUnit_Detonate_SetEffectDataScale);
            IL.EntityStates.DefectiveUnit.Detonate.OnEnter += DefectiveUnit_Detonate_SetEffectDataScale;

            EntityStatePatcher.AddPatcher(new EntityStatePatcher.PatcherInfo("ExplodeOnDeath", getVisualBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody))
            {
                ShouldApplyPredicate = matchSetupBlastAttack,
            });
        }

        private static bool matchLoadValue(Instruction x, out Instruction instruction)
        {
            if (x.MatchCallOrCallvirt(out _) ||
                x.MatchLdsfld(out _) ||
                x.MatchLdfld(out _) ||
                x.MatchLdloc(out _) ||
                x.MatchLdarg(out _) ||
                x.MatchLdcR4(out _))
            {
                instruction = x;
                return true;
            }

            instruction = null;
            return false;
        }

        private static bool instructionsEqual(Instruction a, Instruction b)
        {
            if (a.MatchLdcR4(out float constFloat))
            {
                return b.MatchLdcR4(constFloat);
            }

            if (a.MatchLdarg(out int argIndex))
            {
                return b.MatchLdarg(argIndex);
            }

            if (a.MatchLdloc(out int locIndex))
            {
                return b.MatchLdloc(locIndex);
            }

            if (a.MatchLdfld(out FieldReference fieldA))
            {
                return b.MatchLdfld(out FieldReference fieldB) && fieldA.FullName == fieldB.FullName;
            }

            if (a.MatchLdsfld(out FieldReference staticFieldA))
            {
                return b.MatchLdsfld(out FieldReference staticFieldB) && staticFieldA.FullName == staticFieldB.FullName;
            }

            if (a.MatchCallOrCallvirt(out MethodReference methodA))
            {
                return b.MatchCallOrCallvirt(out MethodReference methodB) && methodA.FullName == methodB.FullName;
            }

            return false;
        }

        private static bool matchSetupBlastAttack(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            Instruction loadRadiusValueInstruction = null;
            if (!c.TryGotoNext(MoveType.After,
                               x => matchLoadValue(x, out loadRadiusValueInstruction),
                               x => x.MatchStfld<BlastAttack>(nameof(BlastAttack.radius))))
            {
                return false;
            }

            Func<Instruction, bool>[] setEffectScaleMatch = new Func<Instruction, bool>[]
            {
                x => instructionsEqual(x, loadRadiusValueInstruction),
                x => x.MatchStfld<EffectData>(nameof(EffectData.scale))
            };

            return c.TryGotoNext(setEffectScaleMatch) || c.TryGotoPrev(setEffectScaleMatch);
        }

        // FML
        private static void JellyNova_ReplaceNovaRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;

            while (c.TryGotoNext(MoveType.After,
                                 x => x.MatchLdsfld<EntityStates.JellyfishMonster.JellyNova>(nameof(EntityStates.JellyfishMonster.JellyNova.novaRadius))))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<float, EntityState, float>>(getRadius);

                static float getRadius(float radius, EntityState entityState)
                {
                    return GetExplosionRadius(radius, entityState?.characterBody);
                }

                patchCount++;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"Found {patchCount} patch location(s)");
            }
        }

        private static void ChargeMegaNova_ReplaceNovaRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;

            while (c.TryGotoNext(MoveType.After,
                                 x => x.MatchLdsfld<EntityStates.VagrantMonster.ChargeMegaNova>(nameof(EntityStates.VagrantMonster.ChargeMegaNova.novaRadius))))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<float, EntityState, float>>(getRadius);

                static float getRadius(float radius, EntityState entityState)
                {
                    return GetExplosionRadius(radius, entityState?.characterBody);
                }

                patchCount++;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"Found {patchCount} patch location(s)");
            }
        }

        private static void VagrantNovaItem_ReplaceBlastRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;

            while (c.TryGotoNext(MoveType.After,
                                 x => x.MatchLdsfld<EntityStates.VagrantNovaItem.DetonateState>(nameof(EntityStates.VagrantNovaItem.DetonateState.blastRadius))))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<float, EntityState, float>>(getRadius);

                static float getRadius(float radius, EntityState entityState)
                {
                    return GetExplosionRadius(radius, entityState?.characterBody);
                }

                patchCount++;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"Found {patchCount} patch location(s)");
            }
        }

        private static float JumpDamageStrikeBodyBehavior_GetRadius_ReplaceRadius(On.RoR2.Items.JumpDamageStrikeBodyBehavior.orig_GetRadius orig, JumpDamageStrikeBodyBehavior self, int charge, int stacks)
        {
            return GetExplosionRadius(orig(self, charge, stacks), self.body);
        }

        private static void DroneBallShootableController_Start_ReplaceRadius(On.RoR2.Projectile.DroneBallShootableController.orig_Start orig, DroneBallShootableController self)
        {
            if (self &&
                self.TryGetComponent(out ProjectileController projectileController) &&
                projectileController.owner &&
                projectileController.owner.TryGetComponent(out CharacterBody ownerBody))
            {
                self.minRadius = GetExplosionRadius(self.minRadius, ownerBody);
                self.maxRadius = GetExplosionRadius(self.maxRadius, ownerBody);
            }

            orig(self);
        }

        private static void StealthMode_FireSmokebomb_ReplaceRadius(ILContext il)
        {
            getSimpleBlastAttackRadiusManipulator(emitGetEntityStateAttackerBody).Invoke(il);

            ILCursor c = new ILCursor(il);

            ILLabel afterSpawnBlastEffectLabel = null;
            if (!c.TryGotoNext(MoveType.AfterLabel,
                               x => x.MatchLdsfld<EntityStates.Bandit2.StealthMode>(nameof(EntityStates.Bandit2.StealthMode.smokeBombEffectPrefab)),
                               x => x.MatchImplicitConversion<UnityEngine.Object, bool>(),
                               x => x.MatchBrfalse(out afterSpawnBlastEffectLabel)))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EntityStates.Bandit2.StealthMode, bool>>(trySpawnEffectScaled);
            c.Emit(OpCodes.Brtrue, afterSpawnBlastEffectLabel);

            static bool trySpawnEffectScaled(EntityStates.Bandit2.StealthMode stealthMode)
            {
                if (!_banditSmokeBombScalingFixPrefab)
                    return false;

                if (!isScaledExplosion(EntityStates.Bandit2.StealthMode.blastAttackRadius, stealthMode?.characterBody))
                    return false;

                spawnEffectAtMuzzle(_banditSmokeBombScalingFixPrefab, new EffectData
                {
                    scale = GetExplosionRadius(EntityStates.Bandit2.StealthMode.blastAttackRadius, stealthMode.characterBody)
                }, stealthMode.gameObject, EntityStates.Bandit2.StealthMode.smokeBombMuzzleString, false);

                return true;
            }
        }

        private static void HitGroundState_OnEnter_ReplaceRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;

            while (c.TryGotoNext(MoveType.After,
                                 x => x.MatchLdsfld<EntityStates.CaptainSupplyDrop.HitGroundState>(nameof(EntityStates.CaptainSupplyDrop.HitGroundState.impactBulletRadius))))
            {
                emitGetEntityStateAttackerBody(c);
                c.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);

                patchCount++;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"Found {patchCount} patch location(s)");
            }
        }

        private static void ClubGroundSlam_DetonateAuthority_ReplaceRadius(ILContext il)
        {
            if (!simpleBlastAttackRadiusManipulator(il, emitGetEntityStateAttackerBody))
                return;

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdsfld<EntityStates.FalseSon.ClubGroundSlam>(nameof(EntityStates.FalseSon.ClubGroundSlam.blastVFXScaleMultiplier)),
                               x => x.MatchMul()))
            {
                Log.PatchError(il, "Failed to find effect scale patch location");
                return;
            }

            emitGetEntityStateAttackerBody(c);
            c.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);
        }

        private static void ChargedClubSwing_InitializeBlastAttackAsCharged_ReplaceEffectRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdarg(0),
                               x => x.MatchLdfld<EntityStates.FalseSon.ChargedClubSwing>(nameof(EntityStates.FalseSon.ChargedClubSwing.charge)),
                               x => x.MatchLdsfld<EntityStates.FalseSon.ChargedClubSwing>(nameof(EntityStates.FalseSon.ChargedClubSwing.blastVFXScaleMultiplier)),
                               x => x.MatchMul()))
            {
                Log.PatchError(il, "Failed to find effect scale patch location");
                return;
            }

            emitGetEntityStateAttackerBody(c);
            c.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);
        }

        private static void MeridiansWillAim_OnEnter_SetIndicatorOwner(On.EntityStates.FalseSon.MeridiansWillAim.orig_OnEnter orig, EntityStates.FalseSon.MeridiansWillAim self)
        {
            orig(self);

            try
            {
                if (self?.areaIndicatorInstance && self.areaIndicatorInstance.TryGetComponent(out GenericOwnership areaIndicatorOwnership))
                {
                    areaIndicatorOwnership.ownerObject = self.gameObject;
                }
            }
            catch (Exception e)
            {
                Log.Error_NoCallerPrefix(e.ToString());
            }
        }

        private static void MeridiansWillAim_OnExit_UnsetIndicatorOwner(On.EntityStates.FalseSon.MeridiansWillAim.orig_OnExit orig, EntityStates.FalseSon.MeridiansWillAim self)
        {
            try
            {
                if (self?.areaIndicatorInstance && self.areaIndicatorInstance.TryGetComponent(out GenericOwnership areaIndicatorOwnership))
                {
                    areaIndicatorOwnership.ownerObject = null;
                }
            }
            catch (Exception e)
            {
                Log.Error_NoCallerPrefix(e.ToString());
            }

            orig(self);
        }

        private static void LightningStrikeOrb_OnArrival_ReplaceRadius(ILContext il)
        {
            if (!simpleBlastAttackRadiusManipulator(il, emitGetOrbOwnerBody))
                return;

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdstr("Prefabs/Effects/ImpactEffects/LightningStrikeImpact"),
                               x => x.MatchCallOrCallvirt(typeof(OrbStorageUtility), nameof(OrbStorageUtility.Get))))
            {
                Log.PatchError(il, "Failed to find impact prefab patch location");
                return;
            }

            static bool isScaledImpact(LightningStrikeOrb self)
            {
                CharacterBody attackerBody = self?.attacker ? self.attacker.GetComponent<CharacterBody>() : null;

                float scaledRadius = GetExplosionRadius(LightningStrikeOrbRadius, attackerBody);

                return Mathf.Abs((scaledRadius / LightningStrikeOrbRadius) - 1f) > Mathf.Epsilon;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<GameObject, LightningStrikeOrb, GameObject>>(getImpactPrefab);

            static GameObject getImpactPrefab(GameObject prefab, LightningStrikeOrb self)
            {
                return isScaledImpact(self) && _lightningStrikeScalingFixPrefab ? _lightningStrikeScalingFixPrefab : prefab;
            }

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchNewobj<EffectData>()))
            {
                Log.PatchError(il, "Failed to find impact effect patch location");
                return;
            }

            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Action<EffectData, LightningStrikeOrb>>(populateImpactEffect);

            static void populateImpactEffect(EffectData effectData, LightningStrikeOrb self)
            {
                if (isScaledImpact(self))
                {
                    CharacterBody attackerBody = self?.attacker ? self.attacker.GetComponent<CharacterBody>() : null;
                    effectData.scale = GetExplosionRadius(LightningStrikeOrbRadius, attackerBody);
                }
            }
        }

        private static void SimpleLightningStrikeOrb_OnArrival_ReplaceRadius(ILContext il)
        {
            if (!simpleBlastAttackRadiusManipulator(il, emitGetOrbOwnerBody))
                return;

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdstr("Prefabs/Effects/ImpactEffects/SimpleLightningStrikeImpact"),
                               x => x.MatchCallOrCallvirt(typeof(OrbStorageUtility), nameof(OrbStorageUtility.Get))))
            {
                Log.PatchError(il, "Failed to find impact prefab patch location");
                return;
            }

            static bool isScaledImpact(SimpleLightningStrikeOrb self)
            {
                CharacterBody attackerBody = self?.attacker ? self.attacker.GetComponent<CharacterBody>() : null;
                if (!attackerBody)
                    return false;

                float scaledRadius = GetExplosionRadius(SimpleLightningStrikeOrbRadius, attackerBody);

                return Mathf.Abs((scaledRadius / SimpleLightningStrikeOrbRadius) - 1f) > Mathf.Epsilon;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<GameObject, SimpleLightningStrikeOrb, GameObject>>(getImpactPrefab);

            static GameObject getImpactPrefab(GameObject prefab, SimpleLightningStrikeOrb self)
            {
                return isScaledImpact(self) && _simpleLightningStrikeScalingFixPrefab ? _simpleLightningStrikeScalingFixPrefab : prefab;
            }

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchNewobj<EffectData>()))
            {
                Log.PatchError(il, "Failed to find impact effect patch location");
                return;
            }

            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Action<EffectData, SimpleLightningStrikeOrb>>(populateImpactEffect);

            static void populateImpactEffect(EffectData effectData, SimpleLightningStrikeOrb self)
            {
                if (isScaledImpact(self))
                {
                    CharacterBody attackerBody = self?.attacker ? self.attacker.GetComponent<CharacterBody>() : null;
                    effectData.scale = GetExplosionRadius(SimpleLightningStrikeOrbRadius, attackerBody);
                }
            }
        }

        private static void MeteorStormController_ReplaceRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;

            while (c.TryGotoNext(MoveType.After,
                                 x => x.MatchLdfld<MeteorStormController>(nameof(MeteorStormController.blastRadius))))
            {
                emitGetMeteorStormControllerOwner(c);
                c.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);

                patchCount++;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"{il.Method.FullName}: Found {patchCount} patch location(s)");
            }
        }

        private static void MeteorStormController_FixedUpdate_ReplaceRadius(ILContext il)
        {
            MeteorStormController_ReplaceRadius(il);

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdfld<MeteorStormController>(nameof(MeteorStormController.warningEffectPrefab))))
            {
                Log.PatchError(il, "Failed to find warning prefab patch location");
                return;
            }

            static bool isScaledImpact(MeteorStormController self)
            {
                if (!self)
                    return false;

                CharacterBody attackerBody = self.owner ? self.owner.GetComponent<CharacterBody>() : null;

                float scaledRadius = GetExplosionRadius(self.blastRadius, attackerBody);

                return Mathf.Abs((scaledRadius / self.blastRadius) - 1f) > Mathf.Epsilon;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<GameObject, MeteorStormController, GameObject>>(getWarningPrefab);

            static GameObject getWarningPrefab(GameObject prefab, MeteorStormController self)
            {
                return isScaledImpact(self) && _meteorWarningEffectScalingFixPrefab ? _meteorWarningEffectScalingFixPrefab : prefab;
            }
        }

        private static void MeteorStormController_DetonateMeteor_ReplaceRadius(ILContext il)
        {
            MeteorStormController_ReplaceRadius(il);

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdfld<MeteorStormController>(nameof(MeteorStormController.impactEffectPrefab))))
            {
                Log.PatchError(il, "Failed to find impact prefab patch location");
                return;
            }

            static bool isScaledImpact(MeteorStormController self)
            {
                if (!self)
                    return false;

                CharacterBody attackerBody = self.owner ? self.owner.GetComponent<CharacterBody>() : null;

                float scaledRadius = GetExplosionRadius(self.blastRadius, attackerBody);

                return Mathf.Abs((scaledRadius / self.blastRadius) - 1f) > Mathf.Epsilon;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<GameObject, MeteorStormController, GameObject>>(getImpactPrefab);

            static GameObject getImpactPrefab(GameObject prefab, MeteorStormController self)
            {
                return isScaledImpact(self) && _meteorImpactEffectScalingFixPrefab ? _meteorImpactEffectScalingFixPrefab : prefab;
            }

            if (!c.TryGotoPrev(MoveType.After,
                               x => x.MatchNewobj<EffectData>()))
            {
                Log.PatchError(il, "Failed to find impact effect patch location");
                return;
            }

            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Action<EffectData, MeteorStormController>>(populateImpactEffect);

            static void populateImpactEffect(EffectData effectData, MeteorStormController self)
            {
                if (self && isScaledImpact(self))
                {
                    CharacterBody attackerBody = self.owner ? self.owner.GetComponent<CharacterBody>() : null;
                    effectData.scale = GetExplosionRadius(self.blastRadius, attackerBody);
                }
            }
        }

        private static void MeteorStormController_DoMeteorEffect_ReplaceTravelEffectRadius(ILContext il)
        {

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdfld<MeteorStormController>(nameof(MeteorStormController.travelEffectPrefab))))
            {
                Log.PatchError(il, "Failed to find travel prefab patch location");
                return;
            }

            static bool isScaledImpact(MeteorStormController self)
            {
                if (!self)
                    return false;

                CharacterBody attackerBody = self.owner ? self.owner.GetComponent<CharacterBody>() : null;

                float scaledRadius = GetExplosionRadius(self.blastRadius, attackerBody);

                return Mathf.Abs((scaledRadius / self.blastRadius) - 1f) > Mathf.Epsilon;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<GameObject, MeteorStormController, GameObject>>(getTravelEffectPrefab);

            static GameObject getTravelEffectPrefab(GameObject prefab, MeteorStormController self)
            {
                return isScaledImpact(self) && _meteorTravelEffectScalingFixPrefab ? _meteorTravelEffectScalingFixPrefab : prefab;
            }

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchNewobj<EffectData>()))
            {
                Log.PatchError(il, "Failed to find travel effect patch location");
                return;
            }

            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Action<EffectData, MeteorStormController>>(populateTravelEffect);

            static void populateTravelEffect(EffectData effectData, MeteorStormController self)
            {
                if (self && isScaledImpact(self))
                {
                    CharacterBody attackerBody = self.owner ? self.owner.GetComponent<CharacterBody>() : null;
                    effectData.scale = GetExplosionRadius(self.blastRadius, attackerBody);
                }
            }
        }

        private static void FistSlam_FixedUpdate_ReplaceRadius(ILContext il)
        {
            if (!simpleBlastAttackRadiusManipulator(il, emitGetEntityStateAttackerBody))
                return;

            ILCursor c = new ILCursor(il);

            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdsfld<EntityStates.BrotherMonster.FistSlam>(nameof(EntityStates.BrotherMonster.FistSlam.slamImpactEffect)),
                               x => x.MatchCallOrCallvirt(typeof(EffectManager), nameof(EffectManager.SimpleMuzzleFlash))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[1].Next, MoveType.After);
            ILLabel afterSpawnEffectLabel = c.MarkLabel();

            c.Goto(foundCursors[0].Next, MoveType.AfterLabel);

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EntityStates.BrotherMonster.FistSlam, bool>>(trySpawnScaledEffect);
            c.Emit(OpCodes.Brtrue, afterSpawnEffectLabel);

            static bool trySpawnScaledEffect(EntityStates.BrotherMonster.FistSlam self)
            {
                if (!isScaledExplosion(EntityStates.BrotherMonster.FistSlam.radius, self?.characterBody) || !_brotherFistSlamImpactScaleFixPrefab)
                    return false;

                spawnEffectAtMuzzle(_brotherWeaponSlamImpactScaleFixPrefab, new EffectData
                {
                    scale = GetExplosionRadius(EntityStates.BrotherMonster.FistSlam.radius, self.characterBody)
                }, self.gameObject, EntityStates.BrotherMonster.FistSlam.muzzleString, false);

                return true;
            }
        }

        private static void WeaponSlam_FixedUpdate_ReplaceRadius(ILContext il)
        {
            if (!simpleBlastAttackRadiusManipulator(il, emitGetEntityStateAttackerBody))
                return;

            ILCursor c = new ILCursor(il);

            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdsfld<EntityStates.BrotherMonster.WeaponSlam>(nameof(EntityStates.BrotherMonster.WeaponSlam.slamImpactEffect)),
                               x => x.MatchCallOrCallvirt(typeof(EffectManager), nameof(EffectManager.SimpleMuzzleFlash))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[1].Next, MoveType.After);
            ILLabel afterSpawnEffectLabel = c.MarkLabel();

            c.Goto(foundCursors[0].Next, MoveType.AfterLabel);

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EntityStates.BrotherMonster.WeaponSlam, bool>>(trySpawnScaledEffect);
            c.Emit(OpCodes.Brtrue, afterSpawnEffectLabel);

            static bool trySpawnScaledEffect(EntityStates.BrotherMonster.WeaponSlam self)
            {
                if (!isScaledExplosion(EntityStates.BrotherMonster.WeaponSlam.radius, self?.characterBody) || !_brotherWeaponSlamImpactScaleFixPrefab)
                    return false;

                spawnEffectAtMuzzle(_brotherWeaponSlamImpactScaleFixPrefab, new EffectData
                {
                    scale = GetExplosionRadius(EntityStates.BrotherMonster.WeaponSlam.radius, self.characterBody)
                }, self.gameObject, EntityStates.BrotherMonster.WeaponSlam.muzzleString, false);

                return true;
            }
        }

        private static void CorruptedPathsDash_FixedUpdate_ReplaceRadius(ILContext il)
        {
            const float DefaultBlastRadius = 20f;

            if (!simpleBlastAttackRadiusManipulator(il, emitGetEntityStateAttackerBody))
                return;

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.Before,
                               x => x.MatchStfld<EffectData>(nameof(EffectData.scale))))
            {
                Log.PatchError(il, "Failed to find effect scale patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EntityStates.FalseSonBoss.CorruptedPathsDash, float>>(getScaleMultiplier);
            c.Emit(OpCodes.Mul);

            static float getScaleMultiplier(EntityStates.FalseSonBoss.CorruptedPathsDash corruptedPathsDash)
            {
                if (!corruptedPathsDash?.characterBody)
                    return 1f;

                float blastRadius = GetExplosionRadius(DefaultBlastRadius, corruptedPathsDash.characterBody);
                return blastRadius / DefaultBlastRadius;
            }
        }

        private static void FireLaser_OnEnter_ReplaceRadius(ILContext il)
        {
            if (!simpleBlastAttackRadiusManipulator(il, emitGetEntityStateAttackerBody))
                return;

            ILCursor c = new ILCursor(il);

            VariableDefinition effectDataVar = null;
            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdsfld<EntityStates.GolemMonster.FireLaser>(nameof(EntityStates.GolemMonster.FireLaser.hitEffectPrefab)),
                               x => x.MatchLdloc(typeof(EffectData), il, out effectDataVar)))
            {
                Log.PatchError(il, "Failed to find hit effect scale patch location");
                return;
            }

            c.Goto(foundCursors[0].Next, MoveType.After);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<GameObject, EntityStates.GolemMonster.FireLaser, GameObject>>(getHitEffectPrefab);

            static GameObject getHitEffectPrefab(GameObject prefab, EntityStates.GolemMonster.FireLaser self)
            {
                return isScaledExplosion(EntityStates.GolemMonster.FireLaser.blastRadius, self?.characterBody) && _golemLaserImpactScaleFixPrefab ? _golemLaserImpactScaleFixPrefab : prefab;
            }

            c.Goto(foundCursors[1].Next, MoveType.After);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EffectData, EntityStates.GolemMonster.FireLaser, EffectData>>(getHitEffectData);

            static EffectData getHitEffectData(EffectData effectData, EntityStates.GolemMonster.FireLaser self)
            {
                if (isScaledExplosion(EntityStates.GolemMonster.FireLaser.blastRadius, self?.characterBody))
                {
                    effectData = effectData.Clone();
                    effectData.scale = GetExplosionRadius(EntityStates.GolemMonster.FireLaser.blastRadius, self.characterBody);
                }

                return effectData;
            }
        }

        private static void TriLaser_FireTriLaser_ReplaceRadius(ILContext il)
        {
            if (!simpleBlastAttackRadiusManipulator(il, emitGetEntityStateAttackerBody))
                return;

            ILCursor c = new ILCursor(il);

            int patchCount = 0;

            while (c.TryGotoNext(MoveType.After,
                                 x => x.MatchLdsfld<EntityStates.Halcyonite.TriLaser>(nameof(EntityStates.Halcyonite.TriLaser.hitEffectPrefab))))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<EntityStateGameObject, EntityStates.Halcyonite.TriLaser, EntityStateGameObject>>(getHitEffectPrefab);

                static EntityStateGameObject getHitEffectPrefab(EntityStateGameObject prefab, EntityStates.Halcyonite.TriLaser self)
                {
                    if (isScaledExplosion(EntityStates.Halcyonite.TriLaser.blastRadius, self?.characterBody) && _halcyoniteTriLaserImpactScaleFixPrefab)
                    {
                        EntityStateGameObject prefabEntityStateGameObject = new EntityStateGameObject();
                        prefabEntityStateGameObject.SetDirectRef(_halcyoniteTriLaserImpactScaleFixPrefab, true);
                        return prefabEntityStateGameObject;
                    }
                    else
                    {
                        return prefab;
                    }
                }

                patchCount++;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find hit effect prefab patch location");
            }
            else
            {
                Log.Debug($"Found {patchCount} hit effect prefab patch location(s)");
            }

            c.Index = 0;

            VariableDefinition effectDataVar = null;
            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdsfld<EntityStates.Halcyonite.TriLaser>(nameof(EntityStates.Halcyonite.TriLaser.hitEffectPrefab)),
                               x => x.MatchLdloc(typeof(EffectData), il, out effectDataVar)))
            {
                Log.PatchError(il, "Failed to find hit effect scale patch location");
                return;
            }

            c.Goto(foundCursors[1].Next, MoveType.After);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EffectData, EntityStates.Halcyonite.TriLaser, EffectData>>(getHitEffectData);

            static EffectData getHitEffectData(EffectData effectData, EntityStates.Halcyonite.TriLaser self)
            {
                if (isScaledExplosion(EntityStates.Halcyonite.TriLaser.blastRadius, self?.characterBody))
                {
                    effectData = effectData.Clone();
                    effectData.scale = GetExplosionRadius(EntityStates.Halcyonite.TriLaser.blastRadius, self.characterBody);
                }

                return effectData;
            }
        }

        private static void ImpBoss_BlinkState_CreateBlinkEffect_ReplaceRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (c.TryGotoNext(MoveType.After,
                              x => x.MatchCallOrCallvirt<EffectData>("set_" + nameof(EffectData.origin))))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Action<EntityStates.ImpBossMonster.BlinkState>>(trySetEffectDataScale);

                static void trySetEffectDataScale(EntityStates.ImpBossMonster.BlinkState self)
                {
                    if (self == null || self._effectData == null)
                        return;

                    self._effectData.scale = GetExplosionRadius(self.blastAttackRadius, self.characterBody);
                }
            }
            else
            {
                Log.PatchError(il, "Failed to find blink effect scale set patch location");
            }

            if (c.TryGotoNext(MoveType.After,
                              x => x.MatchLdfld<EntityStates.ImpBossMonster.BlinkState>(nameof(EntityStates.ImpBossMonster.BlinkState.blinkPrefab))))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<GameObject, EntityStates.ImpBossMonster.BlinkState, GameObject>>(getBlinkPrefab);

                static GameObject getBlinkPrefab(GameObject blinkPrefab, EntityStates.ImpBossMonster.BlinkState self)
                {
                    return self != null && isScaledExplosion(self.blastAttackRadius, self.characterBody) && _impBossBlinkScaleFixPrefab ? _impBossBlinkScaleFixPrefab : blinkPrefab;
                }
            }
            else
            {
                Log.PatchError(il, "Failed to find blink effect prefab patch location");
            }
        }

        private static void ImpBoss_BlinkState_FixedUpdate_SetBlinkDestinationEffectOwner(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            ILLabel afterInstantiateBlinkDestinationInstanceLabel = null;
            if (!c.TryGotoNext(MoveType.Before,
                               x => x.MatchLdarg(0),
                               x => x.MatchLdfld<EntityStates.ImpBossMonster.BlinkState>(nameof(EntityStates.ImpBossMonster.BlinkState.blinkDestinationPrefab)),
                               x => x.MatchImplicitConversion<UnityEngine.Object, bool>(),
                               x => x.MatchBrfalse(out afterInstantiateBlinkDestinationInstanceLabel)))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(afterInstantiateBlinkDestinationInstanceLabel.Target, MoveType.Before);

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Action<EntityStates.ImpBossMonster.BlinkState>>(setBlinkDestinationEffectOwner);

            static void setBlinkDestinationEffectOwner(EntityStates.ImpBossMonster.BlinkState self)
            {
                if (self?.blinkDestinationInstance && self.blinkDestinationInstance.TryGetComponent(out LocalEffectOwnership ownership))
                {
                    CharacterBody ownerBody = entityStateGetAttackerBody(self);
                    ownership.OwnerObject = ownerBody ? ownerBody.gameObject : self.gameObject;
                }
            }
        }

        private static void ImpBoss_GroundPound_FixedUpdate_ReplaceEffectRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdsfld<EntityStates.ImpBossMonster.GroundPound>(nameof(EntityStates.ImpBossMonster.GroundPound.slamEffectPrefab)),
                               x => x.MatchCallOrCallvirt(typeof(EffectManager), nameof(EffectManager.SimpleMuzzleFlash))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[1].Next, MoveType.After);
            ILLabel afterMuzzleFlashLabel = c.MarkLabel();

            c.Goto(foundCursors[0].Next, MoveType.AfterLabel);

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EntityStates.ImpBossMonster.GroundPound, bool>>(trySpawnScaledEffect);
            c.Emit(OpCodes.Brtrue, afterMuzzleFlashLabel);

            static bool trySpawnScaledEffect(EntityStates.ImpBossMonster.GroundPound self)
            {
                if (!isScaledExplosion(EntityStates.ImpBossMonster.GroundPound.blastAttackRadius, self?.characterBody) ||
                    !_impBossGroundPoundSlamScaleFixPrefab)
                {
                    return false;
                }

                spawnEffectAtMuzzle(_impBossGroundPoundSlamScaleFixPrefab, new EffectData
                {
                    scale = GetExplosionRadius(EntityStates.ImpBossMonster.GroundPound.blastAttackRadius, self.characterBody)
                }, self.gameObject, "GroundPoundCenter", true);

                return true;
            }
        }

        private static void Mage_FlyUpState_CreateBlinkEffect_ReplaceEffectRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            VariableDefinition effectDataVar = null;
            if (c.TryGotoNext(MoveType.After,
                              x => x.MatchNewobj<EffectData>(),
                              x => x.MatchStloc(typeof(EffectData), il, out effectDataVar)))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.Emit(OpCodes.Ldloc, effectDataVar);
                c.EmitDelegate<Action<EntityStates.Mage.FlyUpState, EffectData>>(trySetEffectDataScale);

                static void trySetEffectDataScale(EntityStates.Mage.FlyUpState self, EffectData effectData)
                {
                    if (self == null || effectData == null)
                        return;

                    effectData.scale = GetExplosionRadius(EntityStates.Mage.FlyUpState.blastAttackRadius, self.characterBody);
                }
            }
            else
            {
                Log.PatchError(il, "Failed to find blink effect scale set patch location");
            }

            if (c.TryGotoNext(MoveType.After,
                              x => x.MatchLdsfld<EntityStates.Mage.FlyUpState>(nameof(EntityStates.Mage.FlyUpState.blinkPrefab))))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<GameObject, EntityStates.Mage.FlyUpState, GameObject>>(getBlinkPrefab);

                static GameObject getBlinkPrefab(GameObject blinkPrefab, EntityStates.Mage.FlyUpState self)
                {
                    return self != null && isScaledExplosion(EntityStates.Mage.FlyUpState.blastAttackRadius, self.characterBody) && _mageFlyUpBlinkScaleFixPrefab ? _mageFlyUpBlinkScaleFixPrefab : blinkPrefab;
                }
            }
            else
            {
                Log.PatchError(il, "Failed to find blink effect prefab patch location");
            }
        }

        private static float Seeker_Meditate_CalculateBlastEffectScale(On.EntityStates.Seeker.Meditate.orig_CalculateBlastEffectScale orig, EntityStates.Seeker.Meditate self, int chakraAmount)
        {
            return GetExplosionRadius(orig(self, chakraAmount), self.characterBody);
        }

        private static void JunkCube_DeathState_Explode_ReplaceRadius(ILContext il)
        {
            if (!simpleBlastAttackRadiusManipulator(il, emitGetEntityStateAttackerBody))
                return;

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchNewobj<EffectData>()))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Action<EffectData, EntityStates.JunkCube.DeathState>>(setEffectScale);

            static void setEffectScale(EffectData effectData, EntityStates.JunkCube.DeathState self)
            {
                if (effectData == null || self == null)
                    return;

                effectData.scale = GetExplosionRadius(self.explosionRadius, entityStateGetAttackerBody(self));
            }
        }

        private static void AimThrowableBaseAimOnly_PopulateTrajectoryInfo(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int projectileExplosionComponentVarIndex = -1;
            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdloc(out projectileExplosionComponentVarIndex),
                               x => x.MatchLdfld<ProjectileExplosion>(nameof(ProjectileExplosion.blastRadius))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            emitGetEntityStateAttackerBody(c);
            c.Emit(OpCodes.Ldloc, projectileExplosionComponentVarIndex);
            c.EmitDelegate<Func<float, CharacterBody, ProjectileExplosion, float>>(getImpactExplosionRadius);

            static float getImpactExplosionRadius(float radius, CharacterBody attackerBody, ProjectileExplosion projectileExplosionPrefabComponent)
            {
                if (!projectileExplosionPrefabComponent || !projectileExplosionPrefabComponent.enabled)
                    return radius;

                return GetExplosionRadius(radius, attackerBody);
            }
        }

        // Fixes dumb false son code that instantiates a projectile prefab directly for no reason, thus not invoking the onInitialized event.
        private static void LunarStakesLightningController_FixProjectileInitializeDispatch(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.AfterLabel,
                               x => x.MatchCallOrCallvirt(typeof(NetworkServer), nameof(NetworkServer.Spawn))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Dup);
            c.EmitDelegate<Action<GameObject>>(dispatchOnInitialized);

            static void dispatchOnInitialized(GameObject projectileObj)
            {
                if (projectileObj && projectileObj.TryGetComponent(out ProjectileController projectileController))
                {
                    projectileController.DispatchOnInitialized();
                }
            }
        }

        private static bool LightningStrikeInstance_Initialize(On.RoR2.LightningStrikeInstance.orig_Initialize orig, LightningStrikeInstance self, Vector3 _impactPosition, BlastAttack _blastInfo, float _impactDelay, bool _isIndependentOfStorm)
        {
            bool result = orig(self, _impactPosition, _blastInfo, _impactDelay, _isIndependentOfStorm);

            if (self.blastAttack != null && self.blastAttack.attacker && self.blastAttack.attacker.TryGetComponent(out CharacterBody attackerBody))
            {
                self.blastAttack.radius = GetExplosionRadius(self.blastAttack.radius, attackerBody);
            }

            return result;
        }

        private static void Commando_StickyGrenade_StickyGrenadeExplodeState_OnEnter_SetChargeEffectScale(On.EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState.orig_OnEnter orig, EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState self)
        {
            orig(self);

            if (self.chargeEffectInstance &&
                self.projectileController &&
                self.projectileController.owner &&
                self.projectileController.owner.TryGetComponent(out CharacterBody ownerBody))
            {
                float explosionRadius = GetExplosionRadius(EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState.blastRadius, ownerBody);

                float chargeEffectScaleMultiplier = explosionRadius / EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState.blastRadius;
                if (Mathf.Abs(1f - chargeEffectScaleMultiplier) >= Mathf.Epsilon)
                {
                    self.chargeEffectInstance.transform.localScale *= chargeEffectScaleMultiplier;
                }
            }
        }

        private static void Commando_StickyGrenade_StickyGrenadeExplodeState_Fire_ReplaceExplodeChainRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (c.TryGotoNext(MoveType.Before,
                              x => x.MatchCallOrCallvirt<SabotageProjectileController>(nameof(SabotageProjectileController.KillAllProjectilesOfComboAndAttacker)))
                && c.TryGotoPrev(MoveType.After, x => x.MatchLdsfld(typeof(EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState), nameof(EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState.blastRadius))))
            {
                emitGetEntityStateAttackerBody(c);
                c.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);
            }
            else
            {
                Log.PatchError(il, "Failed to find patch location");
            }
        }

        private static void Commando_StickyGrenade_StickyGrenadeExplodeState_Fire_ReplaceEffectRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            ILLabel afterSpawnExplosionEffectLabel = null;
            if (!c.TryGotoNext(MoveType.AfterLabel,
                               x => x.MatchLdsfld<EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState>(nameof(EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState.explosionEffectPrefab)),
                               x => x.MatchImplicitConversion<UnityEngine.Object, bool>(),
                               x => x.MatchBrfalse(out afterSpawnExplosionEffectLabel)))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState, bool>>(trySpawnEffectScaled);
            c.Emit(OpCodes.Brtrue, afterSpawnExplosionEffectLabel);

            static bool trySpawnEffectScaled(EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState explodeState)
            {
                if (!_commandoSabotageExplosionScalingFixPrefab)
                    return false;

                CharacterBody attackerBody = entityStateGetAttackerBody(explodeState);
                if (!isScaledExplosion(EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState.blastRadius, attackerBody))
                    return false;

                EffectManager.SpawnEffect(_commandoSabotageExplosionScalingFixPrefab, new EffectData
                {
                    origin = explodeState.transform.position,
                    rotation = Util.QuaternionSafeLookRotation(explodeState.direction),
                    scale = GetExplosionRadius(EntityStates.Commando.StickyGrenade.StickyGrenadeExplodeState.blastRadius, attackerBody)
                }, true);

                return true;
            }
        }

        private static void Enforcer_ShieldLeap_UpdateIndicator_ReplaceRadius(On.EntityStates.Enforcer.ShieldLeap.orig_UpdateIndicator orig, EntityStates.Enforcer.ShieldLeap self)
        {
            orig(self);

            if (self.indicatorInstance)
            {
                self.indicatorInstance.transform.localScale = Vector3.one * GetExplosionRadius(self.indicatorRadius, self.characterBody);
            }
        }

        private static void Enforcer_ShieldSlamImpact_OnEnter_ReplaceRadius(ILContext il)
        {
            if (!simpleBlastAttackRadiusManipulator(il, emitGetEntityStateAttackerBody))
            {
                return;
            }

            ILCursor c = new ILCursor(il);

            ILLabel afterSpawnSlamEffectLabel = null;
            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdfld<EntityStates.Enforcer.ShieldSlamImpact>(nameof(EntityStates.Enforcer.ShieldSlamImpact.slamEffectPrefab)),
                               x => x.MatchBrfalse(out afterSpawnSlamEffectLabel)))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[^1].Next, MoveType.After);

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EntityStates.Enforcer.ShieldSlamImpact, bool>>(trySpawnEffectScaled);
            c.Emit(OpCodes.Brtrue, afterSpawnSlamEffectLabel);

            static bool trySpawnEffectScaled(EntityStates.Enforcer.ShieldSlamImpact slamImpactState)
            {
                if (!_enforcerLeapImpactScalingFixPrefab)
                    return false;

                CharacterBody attackerBody = slamImpactState.characterBody;
                if (!isScaledExplosion(slamImpactState.slamRadius, attackerBody))
                    return false;

                EffectManager.SpawnEffect(_enforcerLeapImpactScalingFixPrefab, new EffectData
                {
                    origin = slamImpactState.crashPoint,
                    rotation = Quaternion.identity,
                    scale = GetExplosionRadius(slamImpactState.slamRadius, attackerBody)
                }, false);

                return true;
            }
        }

        private static float BigmanController_GetCurrentSize_ReplaceRadius(On.RoR2.Items.BigmanController.orig_GetCurrentSize orig, BigmanController self, float yVelocity)
        {
            return GetExplosionRadius(orig(self, yVelocity), self.body);
        }

        private static void Acolyte_FinishReturn_OnEnter(On.EntityStates.Acolyte.FinishReturn.orig_OnEnter orig, EntityStates.Acolyte.FinishReturn self)
        {
            self.stunRadius = GetExplosionRadius(self.stunRadius, self.characterBody);

            orig(self);
        }

        private static void Acolyte_TransformBackpack_OnEnter(On.EntityStates.Acolyte.TransformBackpack.orig_OnEnter orig, EntityStates.Acolyte.TransformBackpack self)
        {
            self.stunRadius = GetExplosionRadius(self.stunRadius, self.characterBody);

            orig(self);
        }

        private static void LilReaper_SpawnState_OnEnter_ReplaceStunRadius(On.EntityStates.LilReaper.SpawnState.orig_OnEnter orig, EntityStates.LilReaper.SpawnState self)
        {
            self.stunRadius = GetExplosionRadius(self.stunRadius, self.characterBody);

            orig(self);
        }

        private static void LilReaper_SpawnState_OnEnter_ReplaceSpawnEffectRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            ILLabel afterCreateSpawnEffectLabel = null;
            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdsfld<EntityStates.LilReaper.SpawnState>(nameof(EntityStates.LilReaper.SpawnState.effectPrefab)),
                               x => x.MatchBrfalse(out afterCreateSpawnEffectLabel)))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[0].Next, MoveType.Before);

            int effectPrefabPatchCount = 0;

            while (c.TryGotoNext(MoveType.After,
                                 x => x.MatchLdsfld<EntityStates.LilReaper.SpawnState>(nameof(EntityStates.LilReaper.SpawnState.effectPrefab)),
                                 x => x.MatchCallOrCallvirt<EntityStateGameObject>("get_" + nameof(EntityStateGameObject.gameObject)))
                && c.IsBefore(afterCreateSpawnEffectLabel.Target))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<GameObject, EntityStates.LilReaper.SpawnState, GameObject>>(getEffectPrefab);

                static GameObject getEffectPrefab(GameObject effectPrefab, EntityStates.LilReaper.SpawnState spawnState)
                {
                    if (_lilReaperSpawnVFXScalingFixPrefab)
                    {
                        effectPrefab = _lilReaperSpawnVFXScalingFixPrefab;
                    }

                    return effectPrefab;
                }

                effectPrefabPatchCount++;
            }

            if (effectPrefabPatchCount == 0)
            {
                Log.PatchError(il, "Failed to find effectPrefab instantiation");
            }
            else
            {
                Log.Debug($"Found {effectPrefabPatchCount} effectPrefab instantiation patch location(s)");
            }

            c.Goto(foundCursors[0].Next, MoveType.Before);

            if (c.TryGotoNext(MoveType.After,
                              x => x.MatchStfld<EntityStates.LilReaper.SpawnState>(nameof(EntityStates.LilReaper.SpawnState.effectInstance)))
                && c.IsBefore(afterCreateSpawnEffectLabel.Target))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Action<EntityStates.LilReaper.SpawnState>>(setSpawnEffectScale);

                static void setSpawnEffectScale(EntityStates.LilReaper.SpawnState spawnState)
                {
                    if (spawnState.effectInstance)
                    {
                        spawnState.effectInstance.transform.localScale = Vector3.one * spawnState.stunRadius;
                    }
                }
            }
        }

        private static void LilReaper_AimSoulStorm_UpdateAreaIndicator_ReplaceRadius(On.EntityStates.LilReaper.Weapon.AimSoulStorm.orig_UpdateAreaIndicator orig, EntityStates.LilReaper.Weapon.AimSoulStorm self)
        {
            orig(self);

            if (self.areaIndicatorInstance)
            {
                self.areaIndicatorInstance.transform.localScale = Vector3.one * GetExplosionRadius(EntityStates.LilReaper.Weapon.AimSoulStorm.radius, self.characterBody);
            }
        }

        private static void Drone_CommandCleanup_CommandCleanup_FixedUpdate_UpdateIndicatorRadius(On.EntityStates.Drone.Command.CommandCleanup.orig_FixedUpdate orig, EntityStates.Drone.Command.CommandCleanup self)
        {
            orig(self);

            if (self.effectInstance)
            {
                self.effectInstance.transform.localScale = Vector3.one * GetExplosionRadius(self.radius, self.GetAttackerBody());
            }
        }

        private static void WarpGateVehicleController_UpdateVisuals_ReplaceIndicatorRadius(On.RoR2.WarpGateVehicleController.orig_UpdateVisuals orig, WarpGateVehicleController self)
        {
            orig(self);

            if (self.currentEndPointScalar)
            {
                self.currentEndPointScalar.localScale = Vector3.one * GetExplosionRadius(self.blastRadius, self.currentPassenger.body);
            }
        }

        private static void WarpGateVehicleController_OnPassengerExit_ReplaceEffectRadius(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            ILLabel afterSpawnTeleportEffectLabel = null;
            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdfld<WarpGateVehicleController>(nameof(WarpGateVehicleController.teleportEffectPrefab)),
                               x => x.MatchBrfalse(out afterSpawnTeleportEffectLabel)))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[1].Next, MoveType.After);

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<WarpGateVehicleController, bool>>(trySpawnScaledEffect);
            c.Emit(OpCodes.Brtrue, afterSpawnTeleportEffectLabel);

            static bool trySpawnScaledEffect(WarpGateVehicleController warpGateVehicleController)
            {
                if (!_warpGateTeleportEffectScalingFixPrefab)
                {
                    return false;
                }

                if (!isScaledExplosion(warpGateVehicleController.blastRadius, warpGateVehicleController.currentPassenger.body))
                {
                    Log.Debug($"Warp gate explosion from {warpGateVehicleController.currentPassenger.body} is not scaled");
                    return false;
                }

                float blastRadius = GetExplosionRadius(warpGateVehicleController.blastRadius, warpGateVehicleController.currentPassenger.body);

                Log.Debug($"Warp gate explosion from {warpGateVehicleController.currentPassenger.body} is scaled ({blastRadius / warpGateVehicleController.blastRadius}x)");

                EffectManager.SpawnEffect(_warpGateTeleportEffectScalingFixPrefab, new EffectData
                {
                    origin = warpGateVehicleController.transform.position,
                    scale = blastRadius,
                }, true);

                EffectManager.SpawnEffect(_warpGateTeleportEffectScalingFixPrefab, new EffectData
                {
                    origin = warpGateVehicleController.targetPositionAuthority,
                    scale = blastRadius,
                }, true);

                return true;
            }
        }

        private static void DefectiveUnit_Detonate_SetEffectDataScale(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;

            while (c.TryGotoNext(MoveType.After,
                                 x => x.MatchNewobj<EffectData>()))
            {
                c.Emit(OpCodes.Dup);
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Action<EffectData, EntityStates.DefectiveUnit.Detonate>>(setScale);

                static void setScale(EffectData effectData, EntityStates.DefectiveUnit.Detonate detonateState)
                {
                    effectData.scale = GetExplosionRadius(DefectiveUnitDetonateBlastRadius, detonateState.characterBody);
                }

                patchCount++;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"[{il.Method.FullName}] Found {patchCount} patch location(s)");
            }
        }

        private static ILContext.Manipulator groupManipulators(params ILContext.Manipulator[] manipulators)
        {
            return il =>
            {
                foreach (ILContext.Manipulator manipulator in manipulators)
                {
                    manipulator(il);
                }
            };
        }

        private static CharacterBody entityStateGetAttackerBody(EntityState entityState)
        {
            if (entityState == null)
                return null;

            if (entityState.projectileController)
            {
                GameObject owner = entityState.projectileController.owner;
                if (owner && owner.TryGetComponent(out CharacterBody ownerBody))
                {
                    return ownerBody;
                }
            }
            else if (entityState.TryGetComponent(out NetworkedBodyAttachment networkedBodyAttachment))
            {
                CharacterBody attachedBody = networkedBodyAttachment.attachedBody;
                if (attachedBody)
                {
                    return attachedBody;
                }
            }
            else if (entityState.TryGetComponent(out GenericOwnership genericOwnership))
            {
                GameObject owner = genericOwnership.ownerObject;
                if (owner && owner.TryGetComponent(out CharacterBody ownerBody))
                {
                    return ownerBody;
                }
            }
            else if (entityState.TryGetComponent(out DroneCommandReceiver droneCommandReceiver))
            {
                CharacterBody leaderBody = droneCommandReceiver.leaderBody;
                if (leaderBody)
                {
                    return leaderBody;
                }
            }
            else if (entityState.TryGetComponent(out DestructibleSpawerDynamiteController destructibleSpawerDynamiteController))
            {
                GameObject owner = destructibleSpawerDynamiteController.owner;
                if (owner && owner.TryGetComponent(out CharacterBody ownerBody))
                {
                    return ownerBody;
                }
            }
            else if (entityState.TryGetComponent(out JunkCubeController junkCubeController))
            {
                GameObject owner = junkCubeController.owner;
                if (owner && owner.TryGetComponent(out CharacterBody ownerBody))
                {
                    return ownerBody;
                }
            }

            return entityState.characterBody;
        }

        private static void emitGetEntityStateAttackerBody(ILCursor c)
        {
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<EntityState, CharacterBody>>(entityStateGetAttackerBody);
        }

        private static T tryGetAsComponent<T>(Component component)
            where T : Component
        {
            if (component)
            {
                if (component is T tComponent || component.TryGetComponent(out tComponent))
                    return tComponent;
            }

            return null;
        }

        private static void emitGetVehicleSeatPassengerBody(ILCursor c)
        {
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<MonoBehaviour, CharacterBody>>(getPassenger);

            static CharacterBody getPassenger(MonoBehaviour component)
            {
                VehicleSeat vehicleSeat = tryGetAsComponent<VehicleSeat>(component);
                return vehicleSeat ? vehicleSeat.currentPassengerBody : null;
            }
        }

        private static void emitGetBodyComponentBody(ILCursor c)
        {
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<MonoBehaviour, CharacterBody>>(getBody);

            static CharacterBody getBody(MonoBehaviour component)
            {
                return tryGetAsComponent<CharacterBody>(component);
            }
        }

        private static void emitGetMethodParameterBody(ILCursor c)
        {
            if (c.Context.Method.TryFindParameter<CharacterBody>(out ParameterDefinition bodyParameter))
            {
                c.Emit(OpCodes.Ldarg, bodyParameter);
            }
            else
            {
                Log.PatchError(c.Context, "Failed to find body parameter");
                c.Emit(OpCodes.Ldnull);
            }
        }

        private static void emitGetMethodParameterDamageInfoAttackerBody(ILCursor c)
        {
            if (c.Context.Method.TryFindParameter<DamageInfo>(out ParameterDefinition damageInfoParameter))
            {
                c.Emit(OpCodes.Ldarg, damageInfoParameter);
                c.EmitDelegate<Func<DamageInfo, CharacterBody>>(getAttackerBody);

                static CharacterBody getAttackerBody(DamageInfo damageInfo)
                {
                    return damageInfo?.attacker ? damageInfo.attacker.GetComponent<CharacterBody>() : null;
                }
            }
            else
            {
                Log.PatchError(c.Context, "Failed to find DamageInfo parameter");
                c.Emit(OpCodes.Ldnull);
            }
        }

        private static void emitGetMethodParameterDamageReportAttackerBody(ILCursor c)
        {
            FieldInfo attackerBodyField = typeof(DamageReport).GetField(nameof(DamageReport.attackerBody), BindingFlags.Public | BindingFlags.Instance);
            if (attackerBodyField == null)
            {
                Log.Warning("Failed to find DamageReport.attackerBody field");
            }

            if (c.Context.Method.TryFindParameter<DamageReport>(out ParameterDefinition damageReportParameter))
            {
                c.Emit(OpCodes.Ldarg, damageReportParameter);
                if (attackerBodyField != null)
                {
                    c.Emit(OpCodes.Ldfld, attackerBodyField);
                }
                else
                {
                    c.EmitDelegate<Func<DamageReport, CharacterBody>>(getAttackerBody);

                    static CharacterBody getAttackerBody(DamageReport damageReport)
                    {
                        return damageReport?.attackerBody;
                    }
                }
            }
            else
            {
                Log.PatchError(c.Context, "Failed to find DamageReport parameter");
                c.Emit(OpCodes.Ldnull);
            }
        }

        private static void emitGetProjectileOwner(ILCursor c)
        {
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<MonoBehaviour, CharacterBody>>(getBody);

            static CharacterBody getBody(MonoBehaviour component)
            {
                ProjectileController projectileController = tryGetAsComponent<ProjectileController>(component);
                if (!projectileController || !projectileController.owner)
                    return null;

                return projectileController.owner.GetComponent<CharacterBody>();
            }
        }

        private static void emitGetVoidRaidCrabLegControllerMainBody(ILCursor c)
        {
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<MonoBehaviour, CharacterBody>>(getBody);

            static CharacterBody getBody(MonoBehaviour component)
            {
                LegController legController = tryGetAsComponent<LegController>(component);
                return legController ? legController.mainBody : null;
            }
        }

        private static void emitGetFissureSlamCracksControllerOwnerBody(ILCursor c)
        {
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<MonoBehaviour, CharacterBody>>(getBody);

            static CharacterBody getBody(MonoBehaviour component)
            {
                FissureSlamCracksController fissureSlamCracksController = tryGetAsComponent<FissureSlamCracksController>(component);
                GameObject owner = fissureSlamCracksController ? fissureSlamCracksController.owner : null;
                return owner ? owner.GetComponent<CharacterBody>() : null;
            }
        }

        private static void emitGetOrbOwnerBody(ILCursor c)
        {
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<Orb, CharacterBody>>(getBody);

            static CharacterBody getBody(Orb orb)
            {
                switch (orb)
                {
                    case BounceOrb bounceOrb:
                        return bounceOrb.attacker ? bounceOrb.attacker.GetComponent<CharacterBody>() : null;
                    case DamageOrb damageOrb:
                        return damageOrb.attacker ? damageOrb.attacker.GetComponent<CharacterBody>() : null;
                    case DevilOrb devilOrb:
                        return devilOrb.attacker ? devilOrb.attacker.GetComponent<CharacterBody>() : null;
                    case GenericDamageOrb genericDamageOrb:
                        return genericDamageOrb.attacker ? genericDamageOrb.attacker.GetComponent<CharacterBody>() : null;
                    case LightningOrb lightningOrb:
                        return lightningOrb.attacker ? lightningOrb.attacker.GetComponent<CharacterBody>() : null;
                    case LunarDetonatorOrb lunarDetonatorOrb:
                        return lunarDetonatorOrb.attacker ? lunarDetonatorOrb.attacker.GetComponent<CharacterBody>() : null;
                    case VoidLightningOrb voidLightningOrb:
                        return voidLightningOrb.attacker ? voidLightningOrb.attacker.GetComponent<CharacterBody>() : null;
                    default:
                        Log.Error($"Unhandled orb type {orb}");
                        return null;
                }
            }
        }

        private static void emitGetMeteorStormControllerOwner(ILCursor c)
        {
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<MonoBehaviour, CharacterBody>>(getBody);

            static CharacterBody getBody(MonoBehaviour component)
            {
                MeteorStormController meteorStormController = tryGetAsComponent<MeteorStormController>(component);
                GameObject owner = meteorStormController ? meteorStormController.owner : null;
                return owner ? owner.GetComponent<CharacterBody>() : null;
            }
        }

        private static ILContext.Manipulator getVisualBlastAttackRadiusManipulator(Action<ILCursor> emitGetAttackerBody, bool strictRadiusMatch = true)
        {
            return il =>
            {
                visualBlastAttackRadiusManipulator(il, emitGetAttackerBody, strictRadiusMatch);
            };
        }

        private static ILContext.Manipulator getSimpleBlastAttackRadiusManipulator(Action<ILCursor> emitGetAttackerBody)
        {
            return il =>
            {
                simpleBlastAttackRadiusManipulator(il, emitGetAttackerBody);
            };
        }

        private static ILContext.Manipulator getSimpleSphereSearchRadiusManipulator(Action<ILCursor> emitGetAttackerBody)
        {
            return il =>
            {
                simpleSphereSearchRadiusManipulator(il, emitGetAttackerBody);
            };
        }

        private static ILContext.Manipulator getSimpleEffectDataScaleManipulator(Action<ILCursor> emitGetAttackerBody)
        {
            return il =>
            {
                simpleEffectDataScaleManipulator(il, emitGetAttackerBody);
            };
        }

        private static void visualBlastAttackRadiusManipulator(ILContext il, Action<ILCursor> emitGetAttackerBody, bool strictRadiusMatch = true)
        {
            ILCursor c = new ILCursor(il);

            HashSet<Instruction> patchedEffectDataScaleSetters = new HashSet<Instruction>();

            Instruction loadRadiusValueInstruction = null;

            Func<Instruction, bool>[] setEffectScaleMatch = new Func<Instruction, bool>[]
            {
                x => !strictRadiusMatch || instructionsEqual(x, loadRadiusValueInstruction),
                x => x.MatchStfld<EffectData>(nameof(EffectData.scale)) && !patchedEffectDataScaleSetters.Contains(x)
            };

            int patchCount = 0;
            int effectDataPatchCount = 0;
            while (c.TryGotoNext(MoveType.After,
                                 x => matchLoadValue(x, out loadRadiusValueInstruction),
                                 x => x.MatchStfld<BlastAttack>(nameof(BlastAttack.radius))))
            {
                ILCursor effectDataCursor = c.Clone();

                if (effectDataCursor.TryGotoNext(MoveType.After, setEffectScaleMatch) ||
                    effectDataCursor.TryGotoPrev(MoveType.After, setEffectScaleMatch))
                {
                    // move before set scale
                    effectDataCursor.Index--;

                    patchedEffectDataScaleSetters.Add(effectDataCursor.Next);

                    emitGetAttackerBody(effectDataCursor);
                    effectDataCursor.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);

                    effectDataPatchCount++;
                }

                // move before set radius
                c.Index--;

                emitGetAttackerBody(c);
                c.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);

                patchCount++;

                c.SearchTarget = SearchTarget.Next;
            }

            if (patchCount == 0 || effectDataPatchCount != patchCount)
            {
                Log.PatchError(il, $"Failed to find valid patch location(s) (found {patchCount} radius location(s), {effectDataPatchCount} effect radius location(s))");
            }
            else
            {
                Log.Debug($"{il.Method.FullName}: Found {patchCount} radius and {effectDataPatchCount} effect radius patch location(s)");
            }
        }

        private static bool simpleBlastAttackRadiusManipulator(ILContext il, Action<ILCursor> emitGetAttackerBody)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;
            while (c.TryGotoNext(MoveType.Before,
                                 x => x.MatchStfld<BlastAttack>(nameof(BlastAttack.radius))))
            {
                emitGetAttackerBody(c);
                c.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);

                patchCount++;

                c.SearchTarget = SearchTarget.Next;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"{il.Method.FullName}: Found {patchCount} patch location(s)");
            }

            return patchCount > 0;
        }

        private static void simpleSphereSearchRadiusManipulator(ILContext il, Action<ILCursor> emitGetAttackerBody)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;
            while (c.TryGotoNext(MoveType.Before,
                                 x => x.MatchStfld<SphereSearch>(nameof(SphereSearch.radius))))
            {
                emitGetAttackerBody(c);
                c.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);

                patchCount++;

                c.SearchTarget = SearchTarget.Next;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"{il.Method.FullName}: Found {patchCount} patch location(s)");
            }
        }

        private static void simpleEffectDataScaleManipulator(ILContext il, Action<ILCursor> emitGetAttackerBody)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;
            while (c.TryGotoNext(MoveType.Before,
                                 x => x.MatchStfld<EffectData>(nameof(EffectData.scale))))
            {
                emitGetAttackerBody(c);
                c.EmitDelegate<Func<float, CharacterBody, float>>(GetExplosionRadius);

                patchCount++;

                c.SearchTarget = SearchTarget.Next;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"{il.Method.FullName}: Found {patchCount} patch location(s)");
            }
        }
    }
}
