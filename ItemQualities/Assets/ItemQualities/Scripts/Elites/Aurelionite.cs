using HG;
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
using UnityEngine.Events;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ItemQualities.Elites
{
    internal static class Aurelionite
    {
        private static readonly GameObject[] qualityEliteWards = new GameObject[(int)QualityTier.Count];

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            ParallelProgressCoroutine coroutine = new ParallelProgressCoroutine(args.ProgressReceiver);

            AsyncOperationHandle<GameObject> warbannerWardLoad = AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_WardOnLevel.WarbannerWard_prefab);
            coroutine.Add(warbannerWardLoad);
            warbannerWardLoad.OnSuccess(warbannerWardPrefab =>
            {
                Material indicatorMaterial = null;
                {
                    if (warbannerWardPrefab.transform.ExpectChildComponent("Indicator/IndicatorSphere", out MeshRenderer indicatorRenderer))
                    {
                        indicatorMaterial = new Material(indicatorRenderer.sharedMaterial);
                        indicatorMaterial.name = "matEliteAurelioniteWardSphereIndicator";

                        indicatorMaterial.SetColor(ShaderProperties._TintColor, new Color32(255, 66, 0, 255));
                        indicatorMaterial.SetFloat(ShaderProperties._InvFade, 0.75f);
                        indicatorMaterial.SetFloat(ShaderProperties._IntersectionStrength, 0.65f);

                        args.ContentPack.materials.Add(indicatorMaterial);
                    }
                }

                Material flagMaterial = null;
                {
                    if (warbannerWardPrefab.transform.ExpectChildComponent("mdlWarbanner/Plane", out SkinnedMeshRenderer flagRenderer) &&
                        args.ContentPack.textures.ExpectAsset("tex" + nameof(ItemQualitiesContent.Textures.GildedWarbannerFlagDiffuse), out Texture flagTexture))
                    {
                        flagMaterial = new Material(flagRenderer.sharedMaterial);
                        flagMaterial.name = "matEliteAurelioniteQualityWardFlag";

                        flagMaterial.SetTexture(ShaderProperties._MainTex, flagTexture);

                        args.ContentPack.materials.Add(flagMaterial);
                    }
                }

                for (QualityTier qualityTier = 0; qualityTier < QualityTier.Count; qualityTier++)
                {
                    GameObject eliteAurelioniteWard = warbannerWardPrefab.InstantiateClone("EliteAurelioniteQualityWard" + qualityTier.ToString());

                    if (eliteAurelioniteWard.transform.ExpectChild("mdlWarbanner", out Transform modelTransform))
                    {
                        float scaleMult = qualityTier switch
                        {
                            QualityTier.Uncommon => 1.75f,
                            QualityTier.Rare => 2f,
                            QualityTier.Epic => 2.25f,
                            QualityTier.Legendary => 2.5f,
                            _ => 1f
                        };

                        modelTransform.localScale *= scaleMult;
                        modelTransform.localPosition *= scaleMult;
                    }

                    if (eliteAurelioniteWard.ExpectComponent(out BuffWard buffWard))
                    {
                        buffWard.buffDuration = 2f;
                        buffWard.interval = 0.5f;

                        if (args.ContentPack.buffQualityGroups.ExpectAsset("bg" + nameof(ItemQualitiesContent.BuffQualityGroups.EliteAurelioniteWardBuff), out BuffQualityGroup buffGroup))
                        {
                            buffWard.buffDef = buffGroup.GetBuffDef(qualityTier);
                        }
                    }

                    if (indicatorMaterial &&
                        eliteAurelioniteWard.transform.ExpectChildComponent("Indicator/IndicatorSphere", out MeshRenderer indicatorRenderer))
                    {
                        indicatorRenderer.sharedMaterial = indicatorMaterial;
                    }

                    if (flagMaterial &&
                        eliteAurelioniteWard.transform.ExpectChildComponent("mdlWarbanner/Plane", out SkinnedMeshRenderer flagRenderer))
                    {
                        flagRenderer.sharedMaterial = flagMaterial;
                    }

                    Deployable deployable = eliteAurelioniteWard.EnsureComponent<Deployable>();
                    deployable.onUndeploy = new UnityEvent();
                    deployable.onUndeploy.AddPersistentListener(deployable.DestroyGameObject);

                    args.ContentPack.networkedObjectPrefabs.Add(eliteAurelioniteWard);

                    qualityEliteWards[(int)qualityTier] = eliteAurelioniteWard;
                }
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
                    main.startSize = new ParticleSystem.MinMaxCurve(2f);

                    if (symbolParticleSystem.ExpectComponent(out ParticleSystemRenderer symbolParticleRenderer) &&
                        args.ContentPack.textures.ExpectAsset("tex" + nameof(ItemQualitiesContent.Textures.GildedWarbannerMask), out Texture symbolMask))
                    {
                        Material symbolMaterial = new Material(symbolParticleRenderer.sharedMaterial);

                        symbolMaterial.SetTexture(ShaderProperties._MainTex, symbolMask);

                        symbolParticleRenderer.sharedMaterial = symbolMaterial;
                        args.ContentPack.materials.Add(symbolMaterial);
                    }
                }

                args.ContentPack.prefabs.Add(buffEffect);
            });

            return coroutine;
        }

        private static DeployableSlot gildedBannerDeployableSlot = DeployableSlot.None;
        private static int getGildedBannerLimit(CharacterMaster master, int swarmsMultiplier)
        {
            return 1;
        }

        private const float postDeathBannerDuration = 10f;

        [SystemInitializer]
        private static void Init()
        {
            gildedBannerDeployableSlot = DeployableAPI.RegisterDeployableSlot(getGildedBannerLimit);

            GlobalEventManager.onCharacterDeathServer += onCharacterDeathServer;

            RecalculateStatsAPI.GetStatCoefficients += getStatCoefficients;

            BuffHooks.OnBuffFirstStackGainedGlobal += onBuffFirstStackGainedGlobal;

            On.RoR2.AffixAurelioniteBehavior.FireAurelioniteAttack += AffixAurelioniteBehavior_FireAurelioniteAttack;
        }

        private static void onCharacterDeathServer(DamageReport damageReport)
        {
            if (damageReport.victimMaster)
            {
                foreach (DeployableInfo deployableInfo in damageReport.victimMaster.GetDeployables())
                {
                    if (deployableInfo.slot == gildedBannerDeployableSlot && deployableInfo.deployable)
                    {
                        deployableInfo.deployable.gameObject.AddComponent<DestroyOnTimer>().duration = postDeathBannerDuration;
                    }
                }
            }
        }

        private static void onBuffFirstStackGainedGlobal(CharacterBody body, BuffDef buffDef)
        {
            BuffQualityGroupIndex buffGroupIndex = QualityCatalog.FindBuffQualityGroupIndex(buffDef.buffIndex);
            if (buffGroupIndex == ItemQualitiesContent.BuffQualityGroups.EliteAurelioniteWardBuff.GroupIndex)
            {
                if (body.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.EliteAurelionite).TotalQualityCount == 0)
                {
                    if (NetworkServer.active)
                    {
                        body.healthComponent.AddBarrier(body.healthComponent.fullCombinedHealth * 0.5f);
                    }

                    if (body.hasEffectiveAuthority)
                    {
                        foreach (GenericSkill skill in body.skillLocator.AllSkills)
                        {
                            skill.AddOneStock();
                        }
                    }
                }
            }
        }

        private static void getStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            if (sender.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.EliteAurelionite).TotalQualityCount == 0)
            {
                BuffQualityCounts wardBuffCounts = sender.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.EliteAurelioniteWardBuff);
                QualityTier wardQualityTier = wardBuffCounts.HighestQuality;
                if (wardQualityTier != QualityTier.None)
                {
                    float moveSpeedAdd;
                    float attackSpeedAdd;
                    float damageAdd;
                    switch (wardBuffCounts.HighestQuality)
                    {
                        case QualityTier.Uncommon:
                            moveSpeedAdd = 0.5f;
                            attackSpeedAdd = 0.5f;
                            damageAdd = 0.2f;
                            break;
                        case QualityTier.Rare:
                            moveSpeedAdd = 0.75f;
                            attackSpeedAdd = 0.8f;
                            damageAdd = 0.5f;
                            break;
                        case QualityTier.Epic:
                            moveSpeedAdd = 1f;
                            attackSpeedAdd = 1.2f;
                            damageAdd = 0.7f;
                            break;
                        case QualityTier.Legendary:
                            moveSpeedAdd = 1.25f;
                            attackSpeedAdd = 1.5f;
                            damageAdd = 1f;
                            break;
                        default:
                            moveSpeedAdd = 0f;
                            attackSpeedAdd = 0f;
                            damageAdd = 0f;
                            break;
                    }

                    args.moveSpeedMultAdd += moveSpeedAdd;
                    args.attackSpeedMultAdd += attackSpeedAdd;
                    args.armorAdd += sender.healthComponent.barrier > 0f ? 50f : 0f;
                    args.damageMultAdd += damageAdd;
                    args.allSkills.bonusStockAdd += 1;
                }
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

            QualityTier eliteQualityTier = attackerBody.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.EliteAurelionite).HighestQuality;
            if (eliteQualityTier > attackQualityTier)
            {
                attackQualityTier = eliteQualityTier;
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
                GameObject wardPrefab = ArrayUtils.GetSafe(qualityEliteWards, (int)attackQualityTier);
                if (wardPrefab)
                {
                    GameObject wardObj = GameObject.Instantiate(wardPrefab, groundPosition, Quaternion.LookRotation(UnityEngine.Random.onUnitSphere, groundNormal));

                    wardObj.GetComponent<BuffWard>().Networkradius = attackerBody.radius + attackQualityTier switch
                    {
                        QualityTier.Uncommon => 25f,
                        QualityTier.Rare => 35f,
                        QualityTier.Epic => 50f,
                        QualityTier.Legendary => 75f,
                        _ => 10f
                    };

                    wardObj.GetComponent<TeamFilter>().teamIndex = attackerBody.teamComponent.teamIndex;

                    NetworkServer.Spawn(wardObj);

                    if (attackerBody.master)
                    {
                        attackerBody.master.AddDeployable(wardObj.GetComponent<Deployable>(), gildedBannerDeployableSlot);
                    }

                    if (!attackerBody.healthComponent.alive)
                    {
                        wardObj.AddComponent<DestroyOnTimer>().duration = postDeathBannerDuration;
                    }
                }
            }
        }
    }
}
