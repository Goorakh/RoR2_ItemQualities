using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using RoR2;
using RoR2.ContentManagement;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

using Path = System.IO.Path;

namespace ItemQualities
{
    [CreateAssetMenu(menuName = "ItemQualities/QualityGroups/EquipmentQualityGroup")]
    public sealed class EquipmentQualityGroup : ScriptableObject, IAsyncContentLoadCallback
    {
        [HideInInspector]
        [NonSerialized]
        public EquipmentQualityGroupIndex GroupIndex = EquipmentQualityGroupIndex.Invalid;

        [SerializeField]
        internal AssetReferenceT<EquipmentDef> BaseEquipmentReference = new AssetReferenceT<EquipmentDef>(string.Empty);

        [SerializeField]
        internal EquipmentDef BaseEquipment;

        [SerializeField]
        private EquipmentDef _uncommonEquipment;

        [SerializeField]
        private EquipmentDef _rareEquipment;

        [SerializeField]
        private EquipmentDef _epicEquipment;

        [SerializeField]
        private EquipmentDef _legendaryEquipment;

        [HideInInspector]
        [NonSerialized]
        public EquipmentIndex BaseEquipmentIndex = EquipmentIndex.None;

        public EquipmentIndex UncommonEquipmentIndex => _uncommonEquipment ? _uncommonEquipment.equipmentIndex : EquipmentIndex.None;

        public EquipmentIndex RareEquipmentIndex => _rareEquipment ? _rareEquipment.equipmentIndex : EquipmentIndex.None;

        public EquipmentIndex EpicEquipmentIndex => _epicEquipment ? _epicEquipment.equipmentIndex : EquipmentIndex.None;

        public EquipmentIndex LegendaryEquipmentIndex => _legendaryEquipment ? _legendaryEquipment.equipmentIndex : EquipmentIndex.None;

        private bool checkCanModify()
        {
            if (QualityCatalog.Availability.available)
            {
                Log.Error("Cannot modify EquipmentQualityGroup equipments after QualityCatalog is initialized");
                return false;
            }

            return true;
        }

        public EquipmentIndex GetEquipmentIndex(QualityTier qualityTier)
        {
            switch (qualityTier)
            {
                case QualityTier.None:
                    return BaseEquipmentIndex;
                case QualityTier.Uncommon:
                    return UncommonEquipmentIndex;
                case QualityTier.Rare:
                    return RareEquipmentIndex;
                case QualityTier.Epic:
                    return EpicEquipmentIndex;
                case QualityTier.Legendary:
                    return LegendaryEquipmentIndex;
                default:
                    throw new NotImplementedException($"Quality tier '{qualityTier}' is not implemented");
            }
        }

        public EquipmentDef GetEquipmentDef(QualityTier qualityTier)
        {
            switch (qualityTier)
            {
                case QualityTier.None:
                    return BaseEquipment ? BaseEquipment : EquipmentCatalog.GetEquipmentDef(BaseEquipmentIndex);
                case QualityTier.Uncommon:
                    return _uncommonEquipment;
                case QualityTier.Rare:
                    return _rareEquipment;
                case QualityTier.Epic:
                    return _epicEquipment;
                case QualityTier.Legendary:
                    return _legendaryEquipment;
                default:
                    throw new NotImplementedException($"Quality tier '{qualityTier}' is not implemented");
            }
        }

        public void SetEquipmentDef(EquipmentDef equipmentDef, QualityTier qualityTier)
        {
            if (!checkCanModify())
                return;

            switch (qualityTier)
            {
                case QualityTier.None:
                    Log.Warning($"Cannot change base equipment (group: '{name}')");
                    break;
                case QualityTier.Uncommon:
                    _uncommonEquipment = equipmentDef;
                    break;
                case QualityTier.Rare:
                    _rareEquipment = equipmentDef;
                    break;
                case QualityTier.Epic:
                    _epicEquipment = equipmentDef;
                    break;
                case QualityTier.Legendary:
                    _legendaryEquipment = equipmentDef;
                    break;
                default:
                    throw new NotImplementedException($"Quality tier '{qualityTier}' is not implemented");
            }
        }

        private void OnValidate()
        {
            if (!BaseEquipment && (BaseEquipmentReference == null || !BaseEquipmentReference.RuntimeKeyIsValid()))
            {
                Debug.LogError($"Invalid equipment reference in group '{name}'");
            }
        }

        IEnumerator IAsyncContentLoadCallback.OnContentLoad<TProgress>(TProgress progressReceiver)
        {
            if (BaseEquipment)
            {
                populateEquipments(BaseEquipment);
            }
            else if (BaseEquipmentReference != null && BaseEquipmentReference.RuntimeKeyIsValid())
            {
                AsyncOperationHandle<EquipmentDef> baseEquipmentLoad = AssetAsyncReferenceManager<EquipmentDef>.LoadAsset(BaseEquipmentReference);
                yield return baseEquipmentLoad.AsProgressCoroutine(progressReceiver);

                if (baseEquipmentLoad.IsValid() && baseEquipmentLoad.Status == AsyncOperationStatus.Succeeded)
                {
                    populateEquipments(baseEquipmentLoad.Result);
                }
                else
                {
                    Log.Error($"Failed to load base equipment for quality group '{name}': {(baseEquipmentLoad.IsValid() ? baseEquipmentLoad.OperationException : "Invalid handle")}");
                }

                AssetAsyncReferenceManager<EquipmentDef>.UnloadAsset(BaseEquipmentReference);
            }
            else
            {
                Log.Error($"Invalid equipment reference in group '{name}'");
            }

            progressReceiver.Report(1f);

            void populateEquipments(EquipmentDef baseEquipment)
            {
                void populateEquipmentAsset(EquipmentDef equipment, QualityTier qualityTier)
                {
                    if (!equipment)
                    {
                        Log.Warning($"Missing variant '{qualityTier}' in equipment group '{name}'");
                        return;
                    }

                    if (string.IsNullOrEmpty(equipment.nameToken))
                        equipment.nameToken = $"EQUIPMENT_{baseEquipment.name.ToUpper()}_{qualityTier.ToString().ToUpper()}_NAME";

                    if (string.IsNullOrEmpty(equipment.pickupToken))
                        equipment.pickupToken = baseEquipment.pickupToken;

                    if (string.IsNullOrEmpty(equipment.descriptionToken))
                        equipment.descriptionToken = baseEquipment.descriptionToken;

                    if (string.IsNullOrEmpty(equipment.loreToken))
                        equipment.loreToken = baseEquipment.loreToken;

                    if (!equipment.unlockableDef)
                        equipment.unlockableDef = baseEquipment.unlockableDef;

#pragma warning disable CS0618 // Type or member is obsolete
                    if (!equipment.pickupModelPrefab)
                        equipment.pickupModelPrefab = baseEquipment.pickupModelPrefab;
#pragma warning restore CS0618 // Type or member is obsolete

                    if (equipment.pickupModelReference == null || !equipment.pickupModelReference.RuntimeKeyIsValid())
                        equipment.pickupModelReference = baseEquipment.pickupModelReference;

                    if (!equipment.pickupIconSprite && (equipment.pickupIconSpriteReference == null || !equipment.pickupIconSpriteReference.RuntimeKeyIsValid()))
                    {
                        equipment.pickupIconSpriteReference = baseEquipment.pickupIconSpriteReference;
                    }

                    if (equipment.colorIndex == ColorCatalog.ColorIndex.None)
                        equipment.colorIndex = baseEquipment.colorIndex;

                    if (!equipment.passiveBuffDef)
                        equipment.passiveBuffDef = baseEquipment.passiveBuffDef;

                    if (equipment.cooldown < 0)
                        equipment.cooldown = baseEquipment.cooldown;

                    equipment.isConsumed = baseEquipment.isConsumed;
                    equipment.isLunar = baseEquipment.isLunar;
                    equipment.isBoss = baseEquipment.isBoss;
                    equipment.foodRelated = baseEquipment.foodRelated;

                    equipment.canBeRandomlyTriggered &= baseEquipment.canBeRandomlyTriggered;
                    equipment.enigmaCompatible &= baseEquipment.enigmaCompatible;

                    equipment.appearsInSinglePlayer = baseEquipment.appearsInSinglePlayer;
                    equipment.appearsInMultiPlayer = baseEquipment.appearsInMultiPlayer;

                    equipment.requiredExpansion = baseEquipment.requiredExpansion;
                }

                populateEquipmentAsset(_uncommonEquipment, QualityTier.Uncommon);
                populateEquipmentAsset(_rareEquipment, QualityTier.Rare);
                populateEquipmentAsset(_epicEquipment, QualityTier.Epic);
                populateEquipmentAsset(_legendaryEquipment, QualityTier.Legendary);
            }
        }

        internal IEnumerator GenerateRuntimeAssetsAsync<TProgress>(ExtendedContentPack contentPack, TProgress progressReceiver = default)
            where TProgress : IProgress<float>
        {
            if (BaseEquipment)
            {
                yield return generateRuntimeAssets(BaseEquipment, progressReceiver);
            }
            else if (BaseEquipmentReference != null && BaseEquipmentReference.RuntimeKeyIsValid())
            {
                PartitionedProgress<TProgress> totalProgress = progressReceiver != null ? new PartitionedProgress<TProgress>(progressReceiver) : null;
                ProgressPartition loadEquipmentProgress = totalProgress?.AddPartition();
                ProgressPartition loadEquipmentSpriteProgress = totalProgress?.AddPartition();

                AsyncOperationHandle<EquipmentDef> baseEquipmentLoad = AddressableUtil.LoadTempAssetAsync(BaseEquipmentReference);
                yield return loadEquipmentProgress != null ? baseEquipmentLoad.AsProgressCoroutine(loadEquipmentProgress) : baseEquipmentLoad;

                if (baseEquipmentLoad.IsValid() && baseEquipmentLoad.Status == AsyncOperationStatus.Succeeded)
                {
                    yield return generateRuntimeAssets(baseEquipmentLoad.Result, loadEquipmentSpriteProgress);
                }
                else
                {
                    Log.Error($"Failed to load base equipment for quality group '{name}': {(baseEquipmentLoad.IsValid() ? baseEquipmentLoad.OperationException : "Invalid handle")}");
                }
            }
            else
            {
                Log.Error($"Invalid equipment reference in group '{name}'");
            }

            progressReceiver?.Report(1f);

            IEnumerator generateRuntimeAssets<TGenerateProgress>(EquipmentDef baseEquipment, TGenerateProgress progressReceiver)
                where TGenerateProgress : IProgress<float>
            {
                string baseEquipmentName = baseEquipment.name;

                Sprite baseIconSprite;
                {
                    CoroutineResult<Sprite> result = CoroutineResultPool<Sprite>.instance.Request();
                    try
                    {
                        yield return AddressableUtil.LoadTempAssetOrDirectReferenceAsync(baseEquipment.pickupIconSpriteReference, baseEquipment.pickupIconSprite, progressReceiver, result);

                        baseIconSprite = result.Value;
                    }
                    finally
                    {
                        CoroutineResultPool<Sprite>.instance.Return(result);
                    }
                }

                Texture2D baseIconTexture = baseIconSprite.texture;

                EquipmentDef createEquipment(QualityTier qualityTier)
                {
                    QualityTierDef qualityTierDef = contentPack.qualityTierDefs.FirstOrDefault(qd => qd.qualityTier == qualityTier);
                    if (!qualityTierDef)
                    {
                        Log.Error($"Failed to find quality tier def {qualityTier}");
                    }

                    EquipmentDef equipmentDef = ScriptableObject.CreateInstance<EquipmentDef>();
                    equipmentDef.name = baseEquipmentName + qualityTier;
                    equipmentDef.descriptionToken = $"EQUIPMENT_{baseEquipmentName.ToUpper()}_{qualityTier.ToString().ToUpper()}_DESC";
                    equipmentDef.pickupToken = $"EQUIPMENT_{baseEquipmentName.ToUpper()}_{qualityTier.ToString().ToUpper()}_PICKUP";
                    equipmentDef.cooldown = -1f;
                    equipmentDef.colorIndex = ColorCatalog.ColorIndex.None;
                    equipmentDef.canDrop = false;
                    equipmentDef.dropOnDeathChance = 0f;

                    if (baseIconTexture && qualityTierDef)
                    {
                        Texture2D qualityIconTexture = QualityCatalog.CreateQualityIconTexture(baseIconTexture, qualityTierDef);
                        qualityIconTexture.name = $"tex{equipmentDef.name}";

                        Sprite qualityIconSprite = Sprite.Create(qualityIconTexture, new Rect(0f, 0f, qualityIconTexture.width, qualityIconTexture.height), new Vector2(0.5f, 0.5f), qualityIconTexture.width / 5.12f);
                        qualityIconSprite.name = $"tex{equipmentDef.name}";

                        equipmentDef.pickupIconSprite = qualityIconSprite;
                    }
                    else
                    {
                        equipmentDef.pickupIconSprite = baseEquipment.pickupIconSprite;
                        equipmentDef.pickupIconSpriteReference = baseEquipment.pickupIconSpriteReference;
                    }

                    contentPack.equipmentDefs.Add(equipmentDef);

                    return equipmentDef;
                }

                if (!_uncommonEquipment)
                {
                    _uncommonEquipment = createEquipment(QualityTier.Uncommon);
                }

                if (!_rareEquipment)
                {
                    _rareEquipment = createEquipment(QualityTier.Rare);
                }

                if (!_epicEquipment)
                {
                    _epicEquipment = createEquipment(QualityTier.Epic);
                }

                if (!_legendaryEquipment)
                {
                    _legendaryEquipment = createEquipment(QualityTier.Legendary);
                }
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Generate EquipmentDefs")]
        private void GenerateEquipments()
        {
            string baseEquipmentName = name;
            if (baseEquipmentName.StartsWith("eg"))
                baseEquipmentName = baseEquipmentName.Substring(2);

            string currentDirectory = Path.GetDirectoryName(AssetDatabase.GetAssetPath(this));

            EquipmentDef baseEquipmentDef = BaseEquipmentReference.LoadAssetAsync().WaitForCompletion();

            Sprite baseIconSprite = baseEquipmentDef.pickupIconSpriteReference != null && baseEquipmentDef.pickupIconSpriteReference.RuntimeKeyIsValid() ? baseEquipmentDef.pickupIconSpriteReference.LoadAssetAsync().WaitForCompletion() : baseEquipmentDef.pickupIconSprite;
            Texture2D baseIconTexture = baseIconSprite != null ? baseIconSprite.texture : null;

            EquipmentDef createEquipment(QualityTier qualityTier)
            {
                EquipmentDef equipmentDef = ScriptableObject.CreateInstance<EquipmentDef>();
                equipmentDef.name = baseEquipmentName + qualityTier;
                equipmentDef.descriptionToken = $"EQUIPMENT_{baseEquipmentName.ToUpper()}_{qualityTier.ToString().ToUpper()}_DESC";
                equipmentDef.pickupToken = $"EQUIPMENT_{baseEquipmentName.ToUpper()}_{qualityTier.ToString().ToUpper()}_PICKUP";
                equipmentDef.cooldown = -1f;
                equipmentDef.colorIndex = ColorCatalog.ColorIndex.None;
                equipmentDef.canDrop = false;
                equipmentDef.dropOnDeathChance = 0f;

                string qualityIconTextureAssetPath = Path.Combine(currentDirectory, "tex" + equipmentDef.name + ".png");
                equipmentDef.pickupIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(qualityIconTextureAssetPath);
                if (!equipmentDef.pickupIconSprite)
                {
                    Texture2D qualityIconTexture = QualityCatalog.CreateQualityIconTexture(baseIconTexture, qualityTier);

                    File.WriteAllBytes(qualityIconTextureAssetPath, qualityIconTexture.EncodeToPNG());

                    AssetDatabase.ImportAsset(qualityIconTextureAssetPath);

                    TextureImporter textureImporter = (TextureImporter)AssetImporter.GetAtPath(qualityIconTextureAssetPath);
                    textureImporter.textureType = TextureImporterType.Sprite;
                    textureImporter.spritePixelsPerUnit = qualityIconTexture.width / 5.12f;
                    textureImporter.alphaIsTransparency = true;

                    TextureImporterSettings textureImporterSettings = new TextureImporterSettings();
                    textureImporter.ReadTextureSettings(textureImporterSettings);
                    textureImporterSettings.spriteGenerateFallbackPhysicsShape = false;
                    textureImporterSettings.mipmapEnabled = false;
                    textureImporter.SetTextureSettings(textureImporterSettings);

                    AssetDatabase.ImportAsset(qualityIconTextureAssetPath, ImportAssetOptions.ForceUpdate);

                    equipmentDef.pickupIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(qualityIconTextureAssetPath);
                }

                AssetDatabase.CreateAsset(equipmentDef, Path.Combine(currentDirectory, equipmentDef.name + ".asset"));

                return equipmentDef;
            }

            if (!_uncommonEquipment)
            {
                _uncommonEquipment = createEquipment(QualityTier.Uncommon);
            }

            if (!_rareEquipment)
            {
                _rareEquipment = createEquipment(QualityTier.Rare);
            }

            if (!_epicEquipment)
            {
                _epicEquipment = createEquipment(QualityTier.Epic);
            }

            if (!_legendaryEquipment)
            {
                _legendaryEquipment = createEquipment(QualityTier.Legendary);
            }
        }
#endif
    }
}
