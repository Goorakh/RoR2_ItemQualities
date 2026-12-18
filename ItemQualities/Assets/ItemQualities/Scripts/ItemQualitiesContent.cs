using HG.Coroutines;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using RoR2;
using RoR2.ContentManagement;
using RoR2.Projectile;
using RoR2.Skills;
using ShaderSwapper;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

using Path = System.IO.Path;

namespace ItemQualities
{
    public sealed class ItemQualitiesContent : IContentPackProvider
    {
        private readonly ExtendedContentPack _contentPack = new ExtendedContentPack();

        public string identifier => ItemQualitiesPlugin.PluginGUID;

        private QualityContagiousItemHelper _qualityContagiousItemHelper;
        private ProjectileExplosionEffectScaleFixHelper _projectileExplosionEffectScaleFixHelper;

        internal ItemQualitiesContent()
        {
        }

        internal void Register()
        {
            ContentManager.collectContentPackProviders += collectContentPackProviders;
        }

        private void collectContentPackProviders(ContentManager.AddContentPackProviderDelegate addContentPackProvider)
        {
            addContentPackProvider(this);
        }

        public IEnumerator LoadStaticContentAsync(LoadStaticContentAsyncArgs args)
        {
            PartitionedProgress<IProgress<float>> partitionedProgress = new PartitionedProgress<IProgress<float>>(args.progressReceiver);
            ProgressPartition loadContentProgress = partitionedProgress.AddPartition(1f);
            ProgressPartition finalizeContentProgress = partitionedProgress.AddPartition(1f);

            ParallelProgressCoroutine loadContentCoroutine = new ParallelProgressCoroutine(loadContentProgress);
            loadContentCoroutine.AddProgressCoroutine(loadAssetBundleContentAsync);
            loadContentCoroutine.AddProgressCoroutine(ContentInitializerAttribute.RunContentInitializers, _contentPack);

            yield return loadContentCoroutine;

            Stopwatch stopwatch = Stopwatch.StartNew();

            ParallelProgressCoroutine finalizeContentCoroutine = new ParallelProgressCoroutine(finalizeContentProgress);
            finalizeContentCoroutine.AddProgressCoroutine(runContentLoadCallbacks);

            yield return finalizeContentCoroutine;

            populateTypeFields(typeof(QualityTiers), _contentPack.qualityTierDefs, fieldName => "qd" + fieldName);
            QualityTiers.AllQualityTiers = new ReadOnlyCollection<QualityTierDef>(_contentPack.qualityTierDefs.ToArray());

            populateTypeFields(typeof(ItemQualityGroups), _contentPack.itemQualityGroups, fieldName => "ig" + fieldName);
            ItemQualityGroups.AllGroups = new ReadOnlyCollection<ItemQualityGroup>(_contentPack.itemQualityGroups.ToArray());

            populateTypeFields(typeof(Items), _contentPack.itemDefs);

            populateTypeFields(typeof(EquipmentQualityGroups), _contentPack.equipmentQualityGroups, fieldName => "eg" + fieldName);
            EquipmentQualityGroups.AllGroups = new ReadOnlyCollection<EquipmentQualityGroup>(_contentPack.equipmentQualityGroups.ToArray());

            populateTypeFields(typeof(BuffQualityGroups), _contentPack.buffQualityGroups, fieldName => "bg" + fieldName);
            BuffQualityGroups.AllGroups = new ReadOnlyCollection<BuffQualityGroup>(_contentPack.buffQualityGroups.ToArray());

            populateTypeFields(typeof(Buffs), _contentPack.buffDefs, fieldName => "bd" + fieldName);

            populateTypeFields(typeof(Prefabs), _contentPack.prefabs);

            populateTypeFields(typeof(NetworkedPrefabs), _contentPack.networkedObjectPrefabs);

            populateTypeFields(typeof(ProjectilePrefabs), _contentPack.projectilePrefabs);

            populateTypeFields(typeof(Materials), _contentPack.materials, fieldName => "mat" + fieldName);

            populateTypeFields(typeof(Textures), _contentPack.textures, fieldName => "tex" + fieldName);

            populateTypeFields(typeof(SpawnCards), _contentPack.spawnCards);
            SpawnCards.AllSpawnCards = new ReadOnlyCollection<SpawnCard>(_contentPack.spawnCards.ToArray());

            populateTypeFields(typeof(Sprites), _contentPack.sprites);

            populateTypeFields(typeof(TMP_SpriteAssets), _contentPack.spriteAssets, fieldName => "tmpspr" + fieldName);
            TMP_SpriteAssets.AllSpriteAssets = new ReadOnlyCollection<TMP_SpriteAsset>(_contentPack.spriteAssets.ToArray());

            populateTypeFields(typeof(NetworkSoundEvents), _contentPack.networkSoundEventDefs, fieldName => "nse" + fieldName);

            populateTypeFields(typeof(SkillDefs), _contentPack.skillDefs);

            Log.Debug($"Finalized content in {stopwatch.Elapsed.TotalMilliseconds:F0}ms");
        }

        private IEnumerator loadAssetBundleContentAsync<TProgress>(TProgress progressReceiver)
            where TProgress : IProgress<float>
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            string assetBundleLocation = Path.Combine(Path.GetDirectoryName(ItemQualitiesPlugin.Instance.Info.Location), "itemqualitiesassets");
            if (!File.Exists(assetBundleLocation))
            {
                throw new FileNotFoundException("Could not find ItemQualities assetbundle file");
            }

            PartitionedProgress<TProgress> totalProgress = new PartitionedProgress<TProgress>(progressReceiver);
            ProgressPartition loadAssetBundleProgress = totalProgress.AddPartition(0.5f);
            ProgressPartition loadAssetsProgress = totalProgress.AddPartition();
            ProgressPartition generateAssetsProgress = totalProgress.AddPartition();

            AssetBundleCreateRequest assetBundleLoad = AssetBundle.LoadFromFileAsync(assetBundleLocation);
            yield return assetBundleLoad.AsProgressCoroutine(loadAssetBundleProgress);

            Log.Debug($"Loaded asset bundle in {stopwatch.Elapsed.TotalMilliseconds:F0}ms (at {assetBundleLocation})");
            stopwatch.Restart();

            AssetBundle assetBundle = assetBundleLoad.assetBundle;

            yield return assetBundle.UpgradeStubbedShadersAsync();

            AssetBundleRequest allAssetsLoad = assetBundle.LoadAllAssetsAsync();
            yield return allAssetsLoad.AsProgressCoroutine(loadAssetsProgress);

            UnityEngine.Object[] assetBundleAssets = allAssetsLoad.allAssets;

            List<UnityEngine.Object> generatedAssets = new List<UnityEngine.Object>();

            ParallelProgressCoroutine generateAssetsCoroutine = new ParallelProgressCoroutine(generateAssetsProgress);
            foreach (UnityEngine.Object asset in assetBundleAssets)
            {
                if (asset is IAsyncAssetGenerator asyncAssetGenerator)
                {
                    generateAssetsCoroutine.AddProgressCoroutine(asyncAssetGenerator.GenerateAssetsAsync, _contentPack);
                }

                if (asset is GameObject gameObject)
                {
                    foreach (IAsyncAssetGenerator asyncAssetGeneratorComponent in gameObject.GetComponentsInChildren<IAsyncAssetGenerator>(true))
                    {
                        generateAssetsCoroutine.AddProgressCoroutine(asyncAssetGeneratorComponent.GenerateAssetsAsync, _contentPack);
                    }
                }
            }

            yield return generateAssetsCoroutine;

            List<GameObject> networkedPrefabsList = new List<GameObject>();
            List<GameObject> prefabsList = new List<GameObject>();

            List<GameObject> projectilePrefabsList = new List<GameObject>();

            List<GameObject> bodyPrefabsList = new List<GameObject>();
            List<GameObject> masterPrefabsList = new List<GameObject>();

            List<EffectDef> effectDefsList = new List<EffectDef>();

            List<QualityTierDef> qualityTierDefsList = new List<QualityTierDef>();

            List<ItemQualityGroup> itemQualityGroupsList = new List<ItemQualityGroup>();
            List<EquipmentQualityGroup> equipmentQualityGroupsList = new List<EquipmentQualityGroup>();
            List<BuffQualityGroup> buffQualityGroupsList = new List<BuffQualityGroup>();

            List<ItemDef> itemDefsList = new List<ItemDef>();
            List<ItemTierDef> itemTierDefsList = new List<ItemTierDef>();

            List<EquipmentDef> equipmentDefsList = new List<EquipmentDef>();

            List<BuffDef> buffDefsList = new List<BuffDef>();

            List<EntityStateConfiguration> entityStateConfigurationsList = new List<EntityStateConfiguration>();

            List<TMP_SpriteAsset> spriteAssetsList = new List<TMP_SpriteAsset>();

            List<Material> materialsList = new List<Material>();

            List<SpawnCard> spawnCardsList = new List<SpawnCard>();

            List<Texture> texturesList = new List<Texture>();

            List<Sprite> spritesList = new List<Sprite>();

            List<NetworkSoundEventDef> networkSoundEventsList = new List<NetworkSoundEventDef>();

            List<SkillDef> skillDefsList = new List<SkillDef>();

            List<SkillFamily> skillFamiliesList = new List<SkillFamily>();

            foreach (UnityEngine.Object obj in assetBundleAssets)
            {
                switch (obj)
                {
                    case GameObject prefab:

                        if (prefab.GetComponent<ProjectileController>())
                        {
                            projectilePrefabsList.Add(prefab);
                        }

                        if (prefab.GetComponent<CharacterBody>())
                        {
                            bodyPrefabsList.Add(prefab);
                        }

                        if (prefab.GetComponent<CharacterMaster>())
                        {
                            masterPrefabsList.Add(prefab);
                        }

                        if (prefab.GetComponent<EffectComponent>())
                        {
                            effectDefsList.Add(new EffectDef(prefab));
                        }

                        if (prefab.GetComponent<NetworkBehaviour>())
                        {
                            networkedPrefabsList.Add(prefab);
                        }
                        else
                        {
                            prefabsList.Add(prefab);
                        }

                        break;
                    case QualityTierDef qualityTierDef:
                        qualityTierDefsList.Add(qualityTierDef);
                        break;
                    case ItemQualityGroup itemQualityGroup:
                        itemQualityGroupsList.Add(itemQualityGroup);
                        break;
                    case EquipmentQualityGroup equipmentQualityGroup:
                        equipmentQualityGroupsList.Add(equipmentQualityGroup);
                        break;
                    case BuffQualityGroup buffQualityGroup:
                        buffQualityGroupsList.Add(buffQualityGroup);
                        break;
                    case ItemDef itemDef:
                        itemDefsList.Add(itemDef);
                        break;
                    case ItemTierDef itemTierDef:
                        itemTierDefsList.Add(itemTierDef);
                        break;
                    case EquipmentDef equipmentDef:
                        equipmentDefsList.Add(equipmentDef);
                        break;
                    case BuffDef buffDef:
                        buffDefsList.Add(buffDef);
                        break;
                    case EntityStateConfiguration entityStateConfiguration:
                        entityStateConfigurationsList.Add(entityStateConfiguration);
                        break;
                    case TMP_SpriteAsset spriteAsset:
                        spriteAssetsList.Add(spriteAsset);
                        break;
                    case Material material:
                        materialsList.Add(material);
                        break;
                    case SpawnCard spawnCard:
                        spawnCardsList.Add(spawnCard);
                        break;
                    case Texture texture:
                        texturesList.Add(texture);
                        break;
                    case Sprite sprite:
                        spritesList.Add(sprite);
                        break;
                    case NetworkSoundEventDef networkSoundEventDef:
                        networkSoundEventsList.Add(networkSoundEventDef);
                        break;
                    case SkillDef skillDef:
                        skillDefsList.Add(skillDef);
                        break;
                    case SkillFamily skillFamily:
                        skillFamiliesList.Add(skillFamily);
                        break;
                }
            }

            _contentPack.prefabs.Add(prefabsList.ToArray());

            _contentPack.qualityTierDefs.Add(qualityTierDefsList.ToArray());

            _contentPack.itemQualityGroups.Add(itemQualityGroupsList.ToArray());
            _contentPack.equipmentQualityGroups.Add(equipmentQualityGroupsList.ToArray());
            _contentPack.buffQualityGroups.Add(buffQualityGroupsList.ToArray());

            _contentPack.itemDefs.Add(itemDefsList.ToArray());
            _contentPack.itemTierDefs.Add(itemTierDefsList.ToArray());

            _contentPack.buffDefs.Add(buffDefsList.ToArray());

            _contentPack.equipmentDefs.Add(equipmentDefsList.ToArray());

            _contentPack.projectilePrefabs.Add(projectilePrefabsList.ToArray());

            _contentPack.masterPrefabs.Add(masterPrefabsList.ToArray());
            _contentPack.bodyPrefabs.Add(bodyPrefabsList.ToArray());

            _contentPack.effectDefs.Add(effectDefsList.ToArray());

            _contentPack.networkedObjectPrefabs.Add(networkedPrefabsList.ToArray());

            _contentPack.entityStateConfigurations.Add(entityStateConfigurationsList.ToArray());
            _contentPack.entityStateTypes.Add(entityStateConfigurationsList.Select(esc => (Type)esc.targetType).Where(t => t != null).ToArray());

            _contentPack.spriteAssets.Add(spriteAssetsList.ToArray());

            _contentPack.materials.Add(materialsList.ToArray());

            _contentPack.spawnCards.Add(spawnCardsList.ToArray());

            _contentPack.textures.Add(texturesList.ToArray());

            _contentPack.sprites.Add(spritesList.ToArray());

            _contentPack.networkSoundEventDefs.Add(networkSoundEventsList.ToArray());

            _contentPack.skillDefs.Add(skillDefsList.ToArray());

            _contentPack.skillFamilies.Add(skillFamiliesList.ToArray());

            Log.Debug($"Loaded asset bundle contents in {stopwatch.Elapsed.TotalMilliseconds:F0}ms");
        }

        private IEnumerator runContentLoadCallbacks<TProgress>(TProgress progressReceiver)
            where TProgress : IProgress<float>
        {
            ParallelProgressCoroutine callbackParallelCoroutine = new ParallelProgressCoroutine(progressReceiver);

            foreach (UnityEngine.Object asset in _contentPack.allAssets)
            {
                if (asset is GameObject gameObject)
                {
                    foreach (IAsyncContentLoadCallback asyncContentLoadCallback in gameObject.GetComponentsInChildren<IAsyncContentLoadCallback>(true))
                    {
                        callbackParallelCoroutine.AddProgressCoroutine(asyncContentLoadCallback.OnContentLoad);
                    }

                    foreach (IContentLoadCallback contentLoadCallback in gameObject.GetComponentsInChildren<IContentLoadCallback>(true))
                    {
                        contentLoadCallback.OnContentLoad();
                    }
                }
                else
                {
                    if (asset is IAsyncContentLoadCallback asyncContentLoadCallback)
                    {
                        callbackParallelCoroutine.AddProgressCoroutine(asyncContentLoadCallback.OnContentLoad);
                    }

                    if (asset is IContentLoadCallback contentLoadCallback)
                    {
                        contentLoadCallback.OnContentLoad();
                    }
                }
            }

            return callbackParallelCoroutine;
        }

        public IEnumerator GenerateContentPackAsync(GetContentPackAsyncArgs args)
        {
            ContentPack.Copy(_contentPack, args.output);

            _qualityContagiousItemHelper ??= new QualityContagiousItemHelper();
            yield return _qualityContagiousItemHelper.Step(_contentPack, args, args.progressReceiver);

            _projectileExplosionEffectScaleFixHelper ??= new ProjectileExplosionEffectScaleFixHelper();
            _projectileExplosionEffectScaleFixHelper.Step(_contentPack, args);

            EffectScalingFixer.AddToContentPack(args.output);
        }

        public IEnumerator FinalizeAsync(FinalizeAsyncArgs args)
        {
            ContentManager.collectContentPackProviders -= collectContentPackProviders;

            _qualityContagiousItemHelper?.Dispose();
            _qualityContagiousItemHelper = null;

            _projectileExplosionEffectScaleFixHelper = null;

            EffectScalingFixer.OnContentFinalized();

            args.ReportProgress(1f);
            yield break;
        }

        private static void populateTypeFields<TAsset>(Type typeToPopulate, NamedAssetCollection<TAsset> assets, Func<string, string> fieldNameToAssetNameConverter = null)
        {
            foreach (FieldInfo fieldInfo in typeToPopulate.GetFields(BindingFlags.Static | BindingFlags.Public))
            {
                if (!typeof(TAsset).IsAssignableFrom(fieldInfo.FieldType))
                    continue;

                TargetAssetNameAttribute customAttribute = fieldInfo.GetCustomAttribute<TargetAssetNameAttribute>();
                string assetName;
                if (customAttribute != null)
                {
                    assetName = customAttribute.targetAssetName;
                }
                else if (fieldNameToAssetNameConverter != null)
                {
                    assetName = fieldNameToAssetNameConverter(fieldInfo.Name);
                }
                else
                {
                    assetName = fieldInfo.Name;
                }

                TAsset tasset = assets.Find(assetName);
                if (tasset != null)
                {
                    fieldInfo.SetValue(null, tasset);
                }
                else
                {
                    Log.Warning($"Failed to assign {fieldInfo.DeclaringType.Name}.{fieldInfo.Name}: Asset \"{assetName}\" not found");
                }
            }
        }

        public static class QualityTiers
        {
            internal static ReadOnlyCollection<QualityTierDef> AllQualityTiers = Empty<QualityTierDef>.ReadOnlyCollection;

            public static QualityTierDef Uncommon;
            public static QualityTierDef Rare;
            public static QualityTierDef Epic;
            public static QualityTierDef Legendary;
        }

        public static class ItemQualityGroups
        {
            internal static ReadOnlyCollection<ItemQualityGroup> AllGroups = Empty<ItemQualityGroup>.ReadOnlyCollection;

            public static ItemQualityGroup QualityTier;

            public static ItemQualityGroup Hoof;

            public static ItemQualityGroup CritGlasses;

            public static ItemQualityGroup SprintBonus;

            public static ItemQualityGroup Syringe;

            public static ItemQualityGroup HealWhileSafe;

            public static ItemQualityGroup Crowbar;

            public static ItemQualityGroup PersonalShield;

            public static ItemQualityGroup BarrierOnKill;

            public static ItemQualityGroup ExtraShrineItem;

            public static ItemQualityGroup Dagger;

            public static ItemQualityGroup FragileDamageBonus;

            public static ItemQualityGroup FragileDamageBonusConsumed;

            public static ItemQualityGroup SecondarySkillMagazine;

            public static ItemQualityGroup Firework;

            public static ItemQualityGroup Medkit;

            public static ItemQualityGroup Mushroom;

            public static ItemQualityGroup EquipmentMagazine;

            public static ItemQualityGroup HealingPotion;

            public static ItemQualityGroup HealingPotionConsumed;

            public static ItemQualityGroup TriggerEnemyDebuffs;

            public static ItemQualityGroup IncreaseDamageOnMultiKill;

            public static ItemQualityGroup NearbyDamageBonus;

            public static ItemQualityGroup AttackSpeedAndMoveSpeed;

            public static ItemQualityGroup Tooth;

            public static ItemQualityGroup GoldOnHurt;

            public static ItemQualityGroup TreasureCache;

            public static ItemQualityGroup FlatHealth;

            public static ItemQualityGroup StickyBomb;

            public static ItemQualityGroup StunChanceOnHit;

            public static ItemQualityGroup BleedOnHit;

            public static ItemQualityGroup Clover;

            public static ItemQualityGroup WardOnLevel;

            public static ItemQualityGroup Bear;

            public static ItemQualityGroup Missile;

            public static ItemQualityGroup WarCryOnMultiKill;

            public static ItemQualityGroup KnockBackHitEnemies;

            public static ItemQualityGroup BonusGoldPackOnKill;

            public static ItemQualityGroup DeathMark;

            public static ItemQualityGroup Bandolier;

            public static ItemQualityGroup SlowOnHit;

            public static ItemQualityGroup ExecuteLowHealthElite;

            public static ItemQualityGroup MoveSpeedOnKill;

            public static ItemQualityGroup Feather;

            public static ItemQualityGroup StrengthenBurn;

            public static ItemQualityGroup Infusion;

            public static ItemQualityGroup FireRing;

            public static ItemQualityGroup Seed;

            public static ItemQualityGroup TPHealingNova;

            public static ItemQualityGroup IncreasePrimaryDamage;

            public static ItemQualityGroup ExtraStatsOnLevelUp;

            public static ItemQualityGroup AttackSpeedOnCrit;

            public static ItemQualityGroup Thorns;

            public static ItemQualityGroup SprintOutOfCombat;

            public static ItemQualityGroup RegeneratingScrap;

            public static ItemQualityGroup RegeneratingScrapConsumed;

            public static ItemQualityGroup SprintArmor;

            public static ItemQualityGroup IceRing;

            public static ItemQualityGroup LowerPricedChests;

            public static ItemQualityGroup LowerPricedChestsConsumed;

            public static ItemQualityGroup HealOnCrit;

            public static ItemQualityGroup FreeChest;

            public static ItemQualityGroup PrimarySkillShuriken;

            public static ItemQualityGroup Squid;

            public static ItemQualityGroup Phasing;

            public static ItemQualityGroup ChainLightning;

            public static ItemQualityGroup TeleportOnLowHealth;

            public static ItemQualityGroup TeleportOnLowHealthConsumed;

            public static ItemQualityGroup EnergizedOnEquipmentUse;

            public static ItemQualityGroup JumpBoost;

            public static ItemQualityGroup BarrierOnOverHeal;

            public static ItemQualityGroup AlienHead;

            public static ItemQualityGroup FallBoots;

            public static ItemQualityGroup Behemoth;

            public static ItemQualityGroup RandomEquipmentTrigger;

            public static ItemQualityGroup ImmuneToDebuff;

            public static ItemQualityGroup KillEliteFrenzy;

            public static ItemQualityGroup ExtraLife;

            public static ItemQualityGroup ExtraLifeConsumed;

            public static ItemQualityGroup ArmorPlate;

            public static ItemQualityGroup StunAndPierce;

            public static ItemQualityGroup Icicle;

            public static ItemQualityGroup OutOfCombatArmor;

            public static ItemQualityGroup BoostAllStats;

            public static ItemQualityGroup GhostOnKill;

            public static ItemQualityGroup UtilitySkillMagazine;

            public static ItemQualityGroup MoreMissile;

            public static ItemQualityGroup Plant;

            public static ItemQualityGroup CritDamage;

            public static ItemQualityGroup IncreaseHealing;

            public static ItemQualityGroup NovaOnHeal;

            public static ItemQualityGroup LaserTurbine;

            public static ItemQualityGroup MeteorAttackOnHighDamage;

            public static ItemQualityGroup BossDamageBonus;

            public static ItemQualityGroup PermanentDebuffOnHit;

            public static ItemQualityGroup SpeedBoostPickup;

            public static ItemQualityGroup BounceNearby;

            public static ItemQualityGroup ItemDropChanceOnKill;

            public static ItemQualityGroup Talisman;

            public static ItemQualityGroup DroneWeapons;

            public static ItemQualityGroup BarrageOnBoss;

            public static ItemQualityGroup CloverVoid;

            public static ItemQualityGroup EquipmentMagazineVoid;

            public static ItemQualityGroup BoostDamageVoid;

            public static ItemQualityGroup IgniteOnKill;

            public static ItemQualityGroup BleedOnHitVoid;

            public static ItemQualityGroup VoidMegaCrabItem;

            public static ItemQualityGroup MissileVoid;

            public static ItemQualityGroup DelayedDamage;

            public static ItemQualityGroup BearVoid;

            public static ItemQualityGroup ArmorReductionOnHit;

            public static ItemQualityGroup SlowOnHitVoid;

            public static ItemQualityGroup ElementalRingVoid;

            public static ItemQualityGroup ChainLightningVoid;

            public static ItemQualityGroup CritGlassesVoid;

            public static ItemQualityGroup ExtraLifeVoid;

            public static ItemQualityGroup ExtraLifeVoidConsumed;

            public static ItemQualityGroup TreasureCacheVoid;

            public static ItemQualityGroup ExplodeOnDeathVoid;

            public static ItemQualityGroup MushroomVoid;

            public static ItemQualityGroup AttackSpeedPerNearbyAllyOrEnemy;

            public static ItemQualityGroup HeadHunter;

            public static ItemQualityGroup ScrapWhite;

            public static ItemQualityGroup ScrapGreen;

            public static ItemQualityGroup ScrapRed;

            public static ItemQualityGroup ScrapYellow;

            public static ItemQualityGroup BarrierOnCooldown;

            public static ItemQualityGroup SpeedOnPickup;

            public static ItemQualityGroup Duplicator;

            public static ItemQualityGroup ExplodeOnDeath;

            public static ItemQualityGroup DronesDropDynamite;

            public static ItemQualityGroup CritAtLowerElevation;

            public static ItemQualityGroup ShieldBooster;

            public static ItemQualityGroup SharedSuffering;

            public static ItemQualityGroup PhysicsProjectile;

            public static ItemQualityGroup JumpDamageStrike;

            public static ItemQualityGroup ShockNearby;

            public static ItemQualityGroup TreebotBuddy;

            public static ItemQualityGroup MinorConstructOnKill;

            public static ItemQualityGroup MinorConstructOnKillConstructItem;

            public static ItemQualityGroup ConstructBubble;

            public static ItemQualityGroup TitanGoldDuringTP;

            public static ItemQualityGroup LightningStrikeOnHit;

            public static ItemQualityGroup NovaOnLowHealth;

            public static ItemQualityGroup ShockDamageAura;
            
            public static ItemQualityGroup SprintWisp;

            public static ItemQualityGroup FireballsOnHit;

            public static ItemQualityGroup BleedOnHitAndExplode;
            
            public static ItemQualityGroup ExtraEquipment;

            public static ItemQualityGroup SiphonOnLowHealth;

            public static ItemQualityGroup Knurl;

            public static ItemQualityGroup Pearl;
            
            public static ItemQualityGroup ParentEgg;
            
            public static ItemQualityGroup ShinyPearl;

            public static ItemQualityGroup RoboBallBuddy;

            public static ItemQualityGroup RoboBallBuddyItem;

            public static ItemQualityGroup BeetleGland;

            public static ItemQualityGroup BeetleGlandGuardItem;
        }

        public static class Items
        {
            public static ItemDef DronesDropDynamiteQualityDroneItem;

            public static ItemDef SquidUpgradeChanceOnKill;

            public static ItemDef SquidUpgradeHidden;

            public static ItemDef KillOnTimer;

            public static ItemDef QualityDroneWeaponsRandomElite;

            public static ItemDef DamageHealthThreshold;
        }

        public static class EquipmentQualityGroups
        {
            internal static ReadOnlyCollection<EquipmentQualityGroup> AllGroups = Empty<EquipmentQualityGroup>.ReadOnlyCollection;

            public static EquipmentQualityGroup BossHunter;

            public static EquipmentQualityGroup BossHunterConsumed;

            public static EquipmentQualityGroup Recycle;

            public static EquipmentQualityGroup VendingMachine;

            public static EquipmentQualityGroup CommandMissile;

            public static EquipmentQualityGroup MultiShopCard;

            public static EquipmentQualityGroup DeathProjectile;

            public static EquipmentQualityGroup PassiveHealing;

            public static EquipmentQualityGroup GummyClone;

            public static EquipmentQualityGroup TeamWarCry;

            public static EquipmentQualityGroup GainArmor;

            public static EquipmentQualityGroup CritOnUse;

            public static EquipmentQualityGroup BFG;

            public static EquipmentQualityGroup Blackhole;

            public static EquipmentQualityGroup Scanner;

            public static EquipmentQualityGroup Lightning;

            public static EquipmentQualityGroup Saw;

            public static EquipmentQualityGroup LifestealOnHit;

            public static EquipmentQualityGroup DroneBackup;

            public static EquipmentQualityGroup GoldGat;

            public static EquipmentQualityGroup Jetpack;

            public static EquipmentQualityGroup Parry;

            public static EquipmentQualityGroup HealAndRevive;

            public static EquipmentQualityGroup HealAndReviveConsumed;

            public static EquipmentQualityGroup QuestVolatileBattery;

            public static EquipmentQualityGroup Fruit;

            public static EquipmentQualityGroup Gateway;

            public static EquipmentQualityGroup EliteEarthEquipment;

            public static EquipmentQualityGroup EliteFireEquipment;

            public static EquipmentQualityGroup EliteHauntedEquipment;

            public static EquipmentQualityGroup EliteIceEquipment;

            public static EquipmentQualityGroup EliteLightningEquipment;

            public static EquipmentQualityGroup EliteLunarEquipment;

            public static EquipmentQualityGroup ElitePoisonEquipment;

            public static EquipmentQualityGroup EliteVoidEquipment;

            public static EquipmentQualityGroup EliteAurelioniteEquipment;

            public static EquipmentQualityGroup EliteBeadEquipment;

            public static EquipmentQualityGroup EliteCollectiveEquipment;

            public static EquipmentQualityGroup EliteDeathEquipment;
        }

        public static class BuffQualityGroups
        {
            internal static ReadOnlyCollection<BuffQualityGroup> AllGroups = Empty<BuffQualityGroup>.ReadOnlyCollection;

            public static BuffQualityGroup Slow60;

            public static BuffQualityGroup KillMoveSpeed;

            public static BuffQualityGroup AttackSpeedOnCrit;

            public static BuffQualityGroup WhipBoost;

            public static BuffQualityGroup Energized;

            public static BuffQualityGroup KillEliteFrenzyBuff;

            public static BuffQualityGroup ArmorPlateBuildup;

            public static BuffQualityGroup ArmorPlateBuff;

            public static BuffQualityGroup BoostAllStatsBuff;

            public static BuffQualityGroup AttackSpeedPerNearbyAllyOrEnemyBuff;

            public static BuffQualityGroup FragileDamageBonusBuff;

            public static BuffQualityGroup GoldArmorBuff;

            public static BuffQualityGroup ToothPrimaryBuff;

            public static BuffQualityGroup ToothSecondaryBuff;

            public static BuffQualityGroup ShieldBoosterBuff;

            public static BuffQualityGroup MultikillWarCryBuff;

            public static BuffQualityGroup TeamWarCry;

            public static BuffQualityGroup FullCrit;

            public static BuffQualityGroup LifeSteal;

            public static BuffQualityGroup BugBlock;

            public static BuffQualityGroup Warbanner;

            public static BuffQualityGroup DelayedDamageDebuff;

            public static BuffQualityGroup CrowbarCharge;

            public static BuffQualityGroup TeleportOnLowHealthOrbCharge;

            public static BuffQualityGroup ArmorReductionOnHitCounter;

            public static BuffQualityGroup BearVoidFog;

            public static BuffQualityGroup KnurlReady;

            public static BuffQualityGroup KnurlCooldown;

            public static BuffQualityGroup ParentEggOverheat;

            public static BuffQualityGroup EliteEarth;

            public static BuffQualityGroup EliteEarthArmor;

            public static BuffQualityGroup EliteFire;

            public static BuffQualityGroup EliteHaunted;

            public static BuffQualityGroup EliteIce;

            public static BuffQualityGroup EliteLightning;

            public static BuffQualityGroup EliteLunar;

            public static BuffQualityGroup ElitePoison;

            public static BuffQualityGroup EliteVoid;

            public static BuffQualityGroup EliteAurelionite;

            public static BuffQualityGroup EliteBead;

            public static BuffQualityGroup EliteCollective;

            public static BuffQualityGroup EliteDeath;

            public static BuffQualityGroup EliteAurelioniteWardBuff;
        }

        public static class Buffs
        {
            public static BuffDef BossStun;

            public static BuffDef SprintArmorWeaken;

            public static BuffDef SprintArmorDashCooldown;

            public static BuffDef HealCritBoost;

            public static BuffDef MiniBossMarker;

            public static BuffDef GoldenGun;

            public static BuffDef PersonalShield;

            public static BuffDef FeatherExtraJumps;

            public static BuffDef SlugHealth;

            public static BuffDef FruitTempHealth;

            public static BuffDef MiniBossCooldown;

            public static BuffDef LifeStealSpeed;

            public static BuffDef ScorpionVenom;

            public static BuffDef Immobilized;

            public static BuffDef ConstructBubble;

            public static BuffDef ConstructBubbleCooldown;

            public static BuffDef ShinyPearlLuck;

            public static BuffDef ChemicalBurn;

            public static BuffDef DeathMarkSouls;

            public static BuffDef EliteLightningArmorDisabled;

            public static BuffDef DamageHealthThresholdConsumed;

            public static BuffDef EliteIceSlow;
        }

        public static class Prefabs
        {
            public static GameObject QualityPickupDisplay;

            public static GameObject VoidDeathOrbEffect;

            public static GameObject DuplicatedInteractableEffect;

            public static GameObject MultiShopCardTooltipContext;

            public static GameObject BugBlockProcEffect;

            public static GameObject BugOrbEffect;

            public static GameObject HitlistMarkersUI;

            public static GameObject ParryProjectileDisplayUI;

            public static GameObject QualityBearVoidFogExplosion;

            public static GameObject MinorConstructBubbleEffect;

            public static GameObject ChemicalBurnEffect;

            public static GameObject HealingPotionOrbEffect;
            
            public static GameObject EliteEarthArmor;

            public static GameObject EliteAurelioniteBuffEffect;

            public static GameObject QualityEliteLightningPulseWarningEffect;
        }

        public static class NetworkedPrefabs
        {
            public static GameObject BossArenaHealNovaSpawner;

            public static GameObject ChainLightningArcAttachment;

            public static GameObject ExtraLifeReviveAttachment;

            public static GameObject MiniBossBodyAttachment;

            public static GameObject MeatHookDelayedForce;

            public static GameObject SlowOnHitRootArea;

            public static GameObject HealPackDelayed;

            public static GameObject HealOrbPrimary;

            public static GameObject HealOrbSecondary;

            public static GameObject HealOrbUtility;

            public static GameObject HealOrbSpecial;

            public static GameObject QualityDuplicatorMinionInventory;

            public static GameObject DroneShootableAttachment;

            public static GameObject CleanseQualityAttachment;

            public static GameObject QualityCritOnUseAttachment;

            public static GameObject BugPickup;

            public static GameObject BugSwarmController;

            public static GameObject HealAndReviveSproutAttachment;

            public static GameObject QuestVolatileBatteryPickup;

            public static GameObject SprintArmorDashAttachment;

            public static GameObject GatewayQualityAttachment;

            public static GameObject RecyclableObjectAttachment;

            public static GameObject QualityScrapper;

            public static GameObject QualityVolatileBatteryAttachment;

            public static GameObject QualityMinorConstructOnKillAttachment;

            public static GameObject VagrantNovaItemQualityAttachment;

            public static GameObject MiniVagrantNovaBlast;

            public static GameObject ScytheMeleeSwing;

            public static GameObject EliteVoidQualityAttachment;

            public static GameObject EliteLightningWave;

            public static GameObject EliteLightningPulse;

            public static GameObject QualityEliteIceBubble;
        }

        public static class ProjectilePrefabs
        {
            public static GameObject IncreasePrimaryDamageQualityDotZone;

            public static GameObject TeleportOnLowHealthOrbProjectile;
        }

        public static class Materials
        {
            public static Material HealCritBoost;

            public static Material QualityScrapper;

            public static Material SprintWispQualityFire;

            public static Material TrimSheetQualityEquipmentDrone;

            public static Material ChemicalGooOverlay;

            public static Material SoulStrikeStarTrail;
        }

        public static class Textures
        {
            public static Texture2D GildedWarbannerFlagDiffuse;

            public static Texture2D GildedWarbannerMask;
        }

        public static class SpawnCards
        {
            public static ReadOnlyCollection<SpawnCard> AllSpawnCards { get; internal set; } = Empty<SpawnCard>.ReadOnlyCollection;

            [TargetAssetName("iscQualityEquipmentBarrel")]
            public static InteractableSpawnCard QualityEquipmentBarrel;

            [TargetAssetName("iscQualityChest2")]
            public static InteractableSpawnCard QualityChest2;

            [TargetAssetName("iscQualityChest1")]
            public static InteractableSpawnCard QualityChest1;

            [TargetAssetName("iscQualityDuplicator")]
            public static InteractableSpawnCard QualityDuplicator;

            [TargetAssetName("iscQualityDuplicatorLarge")]
            public static InteractableSpawnCard QualityDuplicatorLarge;

            [TargetAssetName("iscQualityDuplicatorMilitary")]
            public static InteractableSpawnCard QualityDuplicatorMilitary;

            [TargetAssetName("iscQualityDuplicatorWild")]
            public static InteractableSpawnCard QualityDuplicatorWild;

            [TargetAssetName("iscChest2Stealthed")]
            public static InteractableSpawnCard Chest2Stealthed;
        }

        public static class Sprites
        {
            [TargetAssetName("icon")]
            public static Sprite ModIcon;
        }

        public static class TMP_SpriteAssets
        {
            internal static ReadOnlyCollection<TMP_SpriteAsset> AllSpriteAssets = Empty<TMP_SpriteAsset>.ReadOnlyCollection;
        }

        public static class NetworkSoundEvents
        {
            public static NetworkSoundEventDef DuplicateInteractable;
        }

        public static class SkillDefs
        {
            public static SkillDef ParryProjectileSkill;
        }
    }
}
