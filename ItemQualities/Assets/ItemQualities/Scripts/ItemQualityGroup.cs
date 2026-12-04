using HG;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using RoR2;
using RoR2.ContentManagement;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.Serialization;

using Path = System.IO.Path;

namespace ItemQualities
{
    [CreateAssetMenu(menuName = "ItemQualities/QualityGroups/ItemQualityGroup")]
    public sealed class ItemQualityGroup : ScriptableObject, IAsyncContentLoadCallback
    {
        [HideInInspector]
        [NonSerialized]
        public ItemQualityGroupIndex GroupIndex = ItemQualityGroupIndex.Invalid;

        [FormerlySerializedAs("BaseItem")]
        [SerializeField]
        internal AssetReferenceT<ItemDef> BaseItemReference = new AssetReferenceT<ItemDef>(string.Empty);

        [SerializeField]
        internal ItemDef BaseItem;

        [FormerlySerializedAs("UncommonVariant")]
        [SerializeField]
        private ItemDef _uncommonItem;

        [FormerlySerializedAs("RareVariant")]
        [SerializeField]
        private ItemDef _rareItem;

        [FormerlySerializedAs("EpicVariant")]
        [SerializeField]
        private ItemDef _epicItem;

        [FormerlySerializedAs("LegendaryVariant")]
        [SerializeField]
        private ItemDef _legendaryItem;

        [HideInInspector]
        [NonSerialized]
        public ItemIndex BaseItemIndex = ItemIndex.None;

        public ItemIndex UncommonItemIndex => _uncommonItem ? _uncommonItem.itemIndex : ItemIndex.None;

        public ItemIndex RareItemIndex => _rareItem ? _rareItem.itemIndex : ItemIndex.None;

        public ItemIndex EpicItemIndex => _epicItem ? _epicItem.itemIndex : ItemIndex.None;

        public ItemIndex LegendaryItemIndex => _legendaryItem ? _legendaryItem.itemIndex : ItemIndex.None;

        private bool checkCanModify()
        {
            if (QualityCatalog.Availability.available)
            {
                Log.Error("Cannot modify ItemQualityGroup items after QualityCatalog is initialized");
                return false;
            }

            return true;
        }

        public ItemDef GetItemDef(QualityTier qualityTier)
        {
            switch (qualityTier)
            {
                case QualityTier.None:
                    return BaseItem ? BaseItem : ItemCatalog.GetItemDef(BaseItemIndex);
                case QualityTier.Uncommon:
                    return _uncommonItem;
                case QualityTier.Rare:
                    return _rareItem;
                case QualityTier.Epic:
                    return _epicItem;
                case QualityTier.Legendary:
                    return _legendaryItem;
                default:
                    throw new NotImplementedException($"Quality tier '{qualityTier}' is not implemented");
            }
        }

        public void SetItemDef(ItemDef itemDef, QualityTier qualityTier)
        {
            if (!checkCanModify())
                return;

            switch (qualityTier)
            {
                case QualityTier.None:
                    Log.Warning($"Cannot change base item (group: '{name}')");
                    break;
                case QualityTier.Uncommon:
                    _uncommonItem = itemDef;
                    break;
                case QualityTier.Rare:
                    _rareItem = itemDef;
                    break;
                case QualityTier.Epic:
                    _epicItem = itemDef;
                    break;
                case QualityTier.Legendary:
                    _legendaryItem = itemDef;
                    break;
                default:
                    throw new NotImplementedException($"Quality tier '{qualityTier}' is not implemented");
            }
        }

        public ItemIndex GetItemIndex(QualityTier qualityTier)
        {
            switch (qualityTier)
            {
                case QualityTier.None:
                    return BaseItemIndex;
                case QualityTier.Uncommon:
                    return UncommonItemIndex;
                case QualityTier.Rare:
                    return RareItemIndex;
                case QualityTier.Epic:
                    return EpicItemIndex;
                case QualityTier.Legendary:
                    return LegendaryItemIndex;
                default:
                    throw new NotImplementedException($"Quality tier '{qualityTier}' is not implemented");
            }
        }

        [Obsolete("Use " + nameof(InventoryExtensions) + "." + nameof(InventoryExtensions.GetItemCountsEffective) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ItemQualityCounts GetItemCountsEffective(Inventory inventory)
        {
            return inventory ? inventory.GetItemCountsEffective(this) : ItemQualityCounts.zero;
        }

        [Obsolete("Use " + nameof(InventoryExtensions) + "." + nameof(InventoryExtensions.GetItemCountsPermanent) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ItemQualityCounts GetItemCountsPermanent(Inventory inventory)
        {
            return inventory ? inventory.GetItemCountsPermanent(this) : ItemQualityCounts.zero;
        }

        [Obsolete("Use " + nameof(InventoryExtensions) + "." + nameof(InventoryExtensions.GetItemCountsTemp) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ItemQualityCounts GetItemCountsTemp(Inventory inventory)
        {
            return inventory ? inventory.GetItemCountsTemp(this) : ItemQualityCounts.zero;
        }

        [Obsolete("Use " + nameof(InventoryExtensions) + "." + nameof(InventoryExtensions.GetItemCountsChanneled) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ItemQualityCounts GetItemCountsChanneled(Inventory inventory)
        {
            return inventory ? inventory.GetItemCountsChanneled(this) : ItemQualityCounts.zero;
        }

        [Obsolete("Use " + nameof(ItemQualityUtils) + "." + nameof(ItemQualityUtils.GetTeamItemCounts) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ItemQualityCounts GetTeamItemCounts(TeamIndex teamIndex, bool requireAlive, bool requireConnected = true)
        {
            return ItemQualityUtils.GetTeamItemCounts(this, teamIndex, requireAlive, requireConnected);
        }

        IEnumerator IAsyncContentLoadCallback.OnContentLoad<TProgress>(TProgress progressReceiver)
        {
            if (BaseItem)
            {
                populateItems(BaseItem);
            }
            else if (BaseItemReference != null && BaseItemReference.RuntimeKeyIsValid())
            {
                AsyncOperationHandle<ItemDef> baseItemLoad = AssetAsyncReferenceManager<ItemDef>.LoadAsset(BaseItemReference);
                yield return baseItemLoad.AsProgressCoroutine(progressReceiver);

                if (baseItemLoad.IsValid() && baseItemLoad.Status == AsyncOperationStatus.Succeeded)
                {
                    ItemDef baseItem = baseItemLoad.Result;
                    populateItems(baseItem);
                }
                else
                {
                    Log.Error($"Failed to load base item for quality group '{name}': {(baseItemLoad.IsValid() ? baseItemLoad.OperationException : "Invalid handle")}");
                }

                AssetAsyncReferenceManager<ItemDef>.UnloadAsset(BaseItemReference);
            }

            progressReceiver.Report(1f);

            void populateItems(ItemDef baseItem)
            {
                void populateItemAsset(ItemDef item, QualityTier qualityTier)
                {
                    if (!item)
                    {
                        Log.Warning($"Missing variant '{qualityTier}' in item group '{name}'");
                        return;
                    }

#pragma warning disable CS0618 // Type or member is obsolete
                    item.deprecatedTier = baseItem.deprecatedTier;
#pragma warning restore CS0618 // Type or member is obsolete
                    item._itemTierDef = baseItem._itemTierDef;

                    if (string.IsNullOrEmpty(item.nameToken))
                        item.nameToken = $"ITEM_{baseItem.name.ToUpper()}_{qualityTier.ToString().ToUpper()}_NAME";

                    if (string.IsNullOrEmpty(item.pickupToken))
                        item.pickupToken = baseItem.pickupToken;

                    if (string.IsNullOrEmpty(item.descriptionToken))
                        item.descriptionToken = baseItem.descriptionToken;

                    if (string.IsNullOrEmpty(item.loreToken))
                        item.loreToken = baseItem.loreToken;

                    if (!item.unlockableDef)
                        item.unlockableDef = baseItem.unlockableDef;

#pragma warning disable CS0618 // Type or member is obsolete
                    if (!item.pickupModelPrefab)
                        item.pickupModelPrefab = baseItem.pickupModelPrefab;
#pragma warning restore CS0618 // Type or member is obsolete

                    if (item.pickupModelReference == null || !item.pickupModelReference.RuntimeKeyIsValid())
                        item.pickupModelReference = baseItem.pickupModelReference;

                    if (!item.pickupIconSprite && (item.pickupIconSpriteReference == null || !item.pickupIconSpriteReference.RuntimeKeyIsValid()))
                    {
                        item.pickupIconSpriteReference = baseItem.pickupIconSpriteReference;
                    }

                    item.isConsumed = baseItem.isConsumed;
                    item.hidden = baseItem.hidden;
                    item.canRemove = baseItem.canRemove;

                    using (SetPool<ItemTag>.RentCollection(out HashSet<ItemTag> tags))
                    {
                        tags.UnionWith(item.tags);
                        tags.UnionWith(baseItem.tags);
                        tags.Add(ItemTag.WorldUnique);
                        item.tags = tags.ToArray();
                    }

                    item.requiredExpansion = baseItem.requiredExpansion;
                }

                populateItemAsset(_uncommonItem, QualityTier.Uncommon);
                populateItemAsset(_rareItem, QualityTier.Rare);
                populateItemAsset(_epicItem, QualityTier.Epic);
                populateItemAsset(_legendaryItem, QualityTier.Legendary);
            }
        }

        internal IEnumerator GenerateRuntimeAssetsAsync<TProgress>(ExtendedContentPack contentPack, TProgress progressReceiver = default)
            where TProgress : IProgress<float>
        {
            if (BaseItem)
            {
                yield return generateRuntimeAssets(BaseItem, progressReceiver);
            }
            else if (BaseItemReference != null && BaseItemReference.RuntimeKeyIsValid())
            {
                PartitionedProgress<TProgress> totalProgress = progressReceiver != null ? new PartitionedProgress<TProgress>(progressReceiver) : null;
                ProgressPartition loadItemProgress = totalProgress?.AddPartition();
                ProgressPartition loadItemSpriteProgress = totalProgress?.AddPartition();

                AsyncOperationHandle<ItemDef> baseItemLoad = AddressableUtil.LoadTempAssetAsync(BaseItemReference);
                yield return loadItemProgress != null ? baseItemLoad.AsProgressCoroutine(loadItemProgress) : baseItemLoad;

                if (baseItemLoad.IsValid() && baseItemLoad.Status == AsyncOperationStatus.Succeeded)
                {
                    yield return generateRuntimeAssets(baseItemLoad.Result, loadItemSpriteProgress);
                }
                else
                {
                    Log.Error($"Failed to load base item for quality group '{name}': {(baseItemLoad.IsValid() ? baseItemLoad.OperationException : "Invalid handle")}");
                }
            }

            IEnumerator generateRuntimeAssets<TGenerateProgress>(ItemDef baseItem, TGenerateProgress progressReceiver)
                where TGenerateProgress : IProgress<float>
            {
                string baseItemName = baseItem.name;

                Sprite baseIconSprite;
                {
                    CoroutineResult<Sprite> result = CoroutineResultPool<Sprite>.instance.Request();
                    try
                    {
                        yield return AddressableUtil.LoadTempAssetOrDirectReferenceAsync(baseItem.pickupIconSpriteReference, baseItem.pickupIconSprite, progressReceiver, result);

                        baseIconSprite = result.Value;
                    }
                    finally
                    {
                        CoroutineResultPool<Sprite>.instance.Return(result);
                    }
                }

                Texture2D baseIconTexture = baseIconSprite.texture;

                ItemDef createItem(QualityTier qualityTier)
                {
                    QualityTierDef qualityTierDef = contentPack.qualityTierDefs.FirstOrDefault(qd => qd.qualityTier == qualityTier);
                    if (!qualityTierDef)
                    {
                        Log.Error($"Failed to find quality tier def {qualityTier}");
                    }

                    ItemDef itemDef = ScriptableObject.CreateInstance<ItemDef>();
                    itemDef.name = baseItemName + qualityTier;
                    itemDef.descriptionToken = $"ITEM_{baseItemName.ToUpper()}_{qualityTier.ToString().ToUpper()}_DESC";
                    itemDef.pickupToken = $"ITEM_{baseItemName.ToUpper()}_{qualityTier.ToString().ToUpper()}_PICKUP";
                    itemDef.isConsumed = baseItem.isConsumed;
                    itemDef.hidden = baseItem.hidden;
                    itemDef.canRemove = baseItem.canRemove;

                    using (SetPool<ItemTag>.RentCollection(out HashSet<ItemTag> itemTags))
                    {
                        itemTags.UnionWith(baseItem.tags);
                        itemTags.Add(ItemTag.WorldUnique);
                        itemDef.tags = itemTags.ToArray();
                    }

                    if (baseIconTexture && qualityTierDef)
                    {
                        Texture2D qualityIconTexture = QualityCatalog.CreateQualityIconTexture(baseIconTexture, qualityTierDef, baseItem.isConsumed);
                        qualityIconTexture.name = $"tex{itemDef.name}";

                        Sprite qualityIconSprite = Sprite.Create(qualityIconTexture, new Rect(0f, 0f, qualityIconTexture.width, qualityIconTexture.height), new Vector2(0.5f, 0.5f), qualityIconTexture.width / 5.12f);
                        qualityIconSprite.name = $"tex{itemDef.name}";

                        itemDef.pickupIconSprite = qualityIconSprite;
                    }
                    else
                    {
                        itemDef.pickupIconSprite = baseItem.pickupIconSprite;
                        itemDef.pickupIconSpriteReference = baseItem.pickupIconSpriteReference;
                    }

#pragma warning disable CS0618 // Type or member is obsolete
                    itemDef.deprecatedTier = baseItem.tier;
                    itemDef._itemTierDef = baseItem._itemTierDef;
#pragma warning restore CS0618 // Type or member is obsolete

                    contentPack.itemDefs.Add(itemDef);

                    return itemDef;
                }

                if (!_uncommonItem)
                {
                    _uncommonItem = createItem(QualityTier.Uncommon);
                }

                if (!_rareItem)
                {
                    _rareItem = createItem(QualityTier.Rare);
                }

                if (!_epicItem)
                {
                    _epicItem = createItem(QualityTier.Epic);
                }

                if (!_legendaryItem)
                {
                    _legendaryItem = createItem(QualityTier.Legendary);
                }
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Generate ItemDefs")]
        private void GenerateItems()
        {
            string baseItemName = name;
            if (baseItemName.StartsWith("ig"))
                baseItemName = baseItemName.Substring(2);

            string currentDirectory = Path.GetDirectoryName(AssetDatabase.GetAssetPath(this));

            ItemDef baseItemDef = BaseItemReference.LoadAssetAsync().WaitForCompletion();

            Sprite baseIconSprite = baseItemDef.pickupIconSpriteReference != null && baseItemDef.pickupIconSpriteReference.RuntimeKeyIsValid() ? baseItemDef.pickupIconSpriteReference.LoadAssetAsync().WaitForCompletion() : baseItemDef.pickupIconSprite;
            Texture2D baseIconTexture = baseIconSprite != null ? baseIconSprite.texture : null;

            ItemDef createItem(QualityTier qualityTier)
            {
                ItemDef itemDef = ScriptableObject.CreateInstance<ItemDef>();
                itemDef.name = baseItemName + qualityTier;
                itemDef.descriptionToken = $"ITEM_{baseItemName.ToUpper()}_{qualityTier.ToString().ToUpper()}_DESC";
                itemDef.pickupToken = $"ITEM_{baseItemName.ToUpper()}_{qualityTier.ToString().ToUpper()}_PICKUP";
                itemDef.tags = new ItemTag[] { ItemTag.WorldUnique };

                if (baseItemDef)
                {
                    itemDef.isConsumed = baseItemDef.isConsumed;
                    itemDef.hidden = baseItemDef.hidden;
                    itemDef.canRemove = baseItemDef.canRemove;

                    string qualityIconTextureAssetPath = Path.Combine(currentDirectory, "tex" + itemDef.name + ".png");
                    itemDef.pickupIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(qualityIconTextureAssetPath);
                    if (!itemDef.pickupIconSprite)
                    {
                        Texture2D qualityIconTexture = QualityCatalog.CreateQualityIconTexture(baseIconTexture, qualityTier, baseItemDef.isConsumed);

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

                        itemDef.pickupIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(qualityIconTextureAssetPath);
                    }

#pragma warning disable CS0618 // Type or member is obsolete
                    itemDef.deprecatedTier = baseItemDef.tier;
#pragma warning restore CS0618 // Type or member is obsolete
                }

                AssetDatabase.CreateAsset(itemDef, Path.Combine(currentDirectory, itemDef.name + ".asset"));

                return itemDef;
            }

            if (!_uncommonItem)
            {
                _uncommonItem = createItem(QualityTier.Uncommon);
            }

            if (!_rareItem)
            {
                _rareItem = createItem(QualityTier.Rare);
            }

            if (!_epicItem)
            {
                _epicItem = createItem(QualityTier.Epic);
            }

            if (!_legendaryItem)
            {
                _legendaryItem = createItem(QualityTier.Legendary);
            }
        }
#endif
    }
}
