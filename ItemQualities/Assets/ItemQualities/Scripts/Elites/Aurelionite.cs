using HG.Coroutines;
using ItemQualities.Buffs;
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

namespace ItemQualities.Elites
{
    internal static class Aurelionite
    {
        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            ParallelProgressCoroutine coroutine = new ParallelProgressCoroutine(args.ProgressReceiver);

            AsyncOperationHandle<GameObject> warbannerWardLoad = AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_WardOnLevel.WarbannerWard_prefab);
            coroutine.Add(warbannerWardLoad);
            warbannerWardLoad.OnSuccess(warbannerWardPrefab =>
            {
                GameObject eliteAurelioniteWard = warbannerWardPrefab.InstantiateClone(nameof(ItemQualitiesContent.NetworkedPrefabs.EliteAurelioniteQualityWard));

                eliteAurelioniteWard.AddComponent<DestroyOnTimer>().duration = 999999f;

                if (eliteAurelioniteWard.ExpectComponent(out BuffWard buffWard))
                {
                    buffWard.buffDuration = 2f;
                    buffWard.interval = 0.5f;

                    if (args.ContentPack.buffDefs.ExpectAsset("bd" + nameof(ItemQualitiesContent.Buffs.EliteAurelioniteWardBuff), out BuffDef buff))
                    {
                        buffWard.buffDef = buff;
                    }
                }

                if (eliteAurelioniteWard.transform.ExpectChildComponent("Indicator/IndicatorSphere", out MeshRenderer indicatorRenderer))
                {
                    Material indicatorMaterial = new Material(indicatorRenderer.sharedMaterial);
                    indicatorMaterial.name = "matEliteAurelioniteWardSphereIndicator";

                    indicatorMaterial.SetColor("_TintColor", new Color32(255, 66, 0, 255));
                    indicatorMaterial.SetFloat("_InvFade", 0.75f);
                    indicatorMaterial.SetFloat("_IntersectionStrength", 0.65f);

                    indicatorRenderer.sharedMaterial = indicatorMaterial;
                    args.ContentPack.materials.Add(indicatorMaterial);
                }

                if (eliteAurelioniteWard.transform.ExpectChildComponent("mdlWarbanner/Plane", out SkinnedMeshRenderer flagRenderer) &&
                    args.ContentPack.textures.ExpectAsset("tex" + nameof(ItemQualitiesContent.Textures.GildedWarbannerFlagDiffuse), out Texture flagTexture))
                {
                    Material flagMaterial = new Material(flagRenderer.sharedMaterial);
                    flagMaterial.name = "matEliteAurelioniteQualityWardFlag";

                    flagMaterial.SetTexture("_MainTex", flagTexture);

                    flagRenderer.sharedMaterial = flagMaterial;
                    args.ContentPack.materials.Add(flagMaterial);
                }

                args.ContentPack.networkedObjectPrefabs.Add(eliteAurelioniteWard);
            });

            AsyncOperationHandle<GameObject> warbannerBuffEffectLoad = AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_WardOnLevel.WarbannerBuffEffect_prefab);
            coroutine.Add(warbannerBuffEffectLoad);
            warbannerBuffEffectLoad.OnSuccess(warbannerBuffEffect =>
            {
                GameObject buffEffect = warbannerBuffEffect.InstantiateClone(nameof(ItemQualitiesContent.Prefabs.EliteAurelioniteBuffEffect), false);

                if (buffEffect.transform.ExpectChildComponent("Visual/PulseEffect, Ring", out ParticleSystem symbolParticleSystem))
                {
                    ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = symbolParticleSystem.sizeOverLifetime;
                    sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f);

                    ParticleSystem.MainModule main = symbolParticleSystem.main;
                    main.startSize = new ParticleSystem.MinMaxCurve(1.75f);

                    if (symbolParticleSystem.ExpectComponent(out ParticleSystemRenderer symbolParticleRenderer) &&
                        args.ContentPack.textures.ExpectAsset("tex" + nameof(ItemQualitiesContent.Textures.GildedWarbannerMask), out Texture symbolMask))
                    {
                        Material symbolMaterial = new Material(symbolParticleRenderer.sharedMaterial);

                        symbolMaterial.SetTexture("_MainTex", symbolMask);

                        symbolParticleRenderer.sharedMaterial = symbolMaterial;
                        args.ContentPack.materials.Add(symbolMaterial);
                    }
                }

                args.ContentPack.prefabs.Add(buffEffect);
            });

            return coroutine;
        }

        [SystemInitializer]
        private static void Init()
        {
            RecalculateStatsAPI.GetStatCoefficients += getStatCoefficients;

            BuffHooks.OnBuffFirstStackGainedGlobal += onBuffFirstStackGainedGlobal;

            On.RoR2.AffixAurelioniteBehavior.FireAurelioniteAttack += AffixAurelioniteBehavior_FireAurelioniteAttack;
        }

        private static void onBuffFirstStackGainedGlobal(CharacterBody body, BuffDef buffDef)
        {
            if (NetworkServer.active && ReferenceEquals(buffDef, ItemQualitiesContent.Buffs.EliteAurelioniteWardBuff))
            {
                body.healthComponent.AddBarrier(body.healthComponent.fullBarrier * 0.3f);
            }
        }

        private static void getStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            if (sender.HasBuff(ItemQualitiesContent.Buffs.EliteAurelioniteWardBuff))
            {
                args.moveSpeedMultAdd += 0.5f;
                args.attackSpeedMultAdd += 0.5f;
                args.allSkills.bonusStockAdd += 1;
            }
        }

        private static void AffixAurelioniteBehavior_FireAurelioniteAttack(On.RoR2.AffixAurelioniteBehavior.orig_FireAurelioniteAttack orig, Vector3 groundPosition, Vector3 groundNormal, CharacterBody attackerBody, bool fireOuter)
        {
            orig(groundPosition, groundNormal, attackerBody, fireOuter);

            if (!NetworkServer.active || !attackerBody)
            {
                return;
            }

            QualityTier attackQualityTier = QualityTier.None;

            if (attackerBody.inventory)
            {
                EquipmentState currentEquipment = attackerBody.inventory.GetEquipment(attackerBody.inventory.activeEquipmentLocation);
                EquipmentIndex currentEquipmentIndex = currentEquipment.equipmentIndex;
                EquipmentQualityGroupIndex currentEquipmentGroupIndex = QualityCatalog.FindEquipmentQualityGroupIndex(currentEquipmentIndex);
                if (currentEquipmentGroupIndex == ItemQualitiesContent.EquipmentQualityGroups.EliteAurelioniteEquipment.GroupIndex)
                {
                    QualityTier currentEquipmentQualityTier = QualityCatalog.GetQualityTier(currentEquipmentIndex);
                    if (currentEquipmentQualityTier > attackQualityTier)
                    {
                        attackQualityTier = currentEquipmentQualityTier;
                    }
                }
            }

            if (attackerBody.equipmentSlot)
            {
                QualityTier equipmentActionQualityTier = attackerBody.equipmentSlot.GetCurrentEquipmentActionQualityTier();
                if (equipmentActionQualityTier > attackQualityTier)
                {
                    attackQualityTier = equipmentActionQualityTier;
                }
            }

            if (attackQualityTier != QualityTier.None)
            {
                GameObject wardObj = GameObject.Instantiate(ItemQualitiesContent.NetworkedPrefabs.EliteAurelioniteQualityWard, groundPosition, Quaternion.LookRotation(UnityEngine.Random.onUnitSphere, groundNormal));

                wardObj.GetComponent<DestroyOnTimer>().duration = attackQualityTier switch
                {
                    QualityTier.Uncommon => 8f,
                    QualityTier.Rare => 12f,
                    QualityTier.Epic => 16f,
                    QualityTier.Legendary => 20f,
                    _ => 5f
                };

                wardObj.GetComponent<BuffWard>().Networkradius = attackerBody.radius + attackQualityTier switch
                {
                    QualityTier.Uncommon => 12f,
                    QualityTier.Rare => 16f,
                    QualityTier.Epic => 20f,
                    QualityTier.Legendary => 24f,
                    _ => 10f
                };

                wardObj.GetComponent<TeamFilter>().teamIndex = attackerBody.teamComponent.teamIndex;

                NetworkServer.Spawn(wardObj);
            }
        }
    }
}
