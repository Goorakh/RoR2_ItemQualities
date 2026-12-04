using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using RoR2;
using RoR2.ContentManagement;
using System;
using System.Collections;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

using Path = System.IO.Path;

namespace ItemQualities
{
    [CreateAssetMenu(menuName = "ItemQualities/QualityGroups/BuffQualityGroup")]
    public sealed class BuffQualityGroup : ScriptableObject, IAsyncContentLoadCallback
    {
        [HideInInspector]
        [NonSerialized]
        public BuffQualityGroupIndex GroupIndex = BuffQualityGroupIndex.Invalid;

        [SerializeField]
        internal AssetReferenceT<BuffDef> BaseBuffReference = new AssetReferenceT<BuffDef>(string.Empty);

        [SerializeField]
        internal BuffDef BaseBuff;

        [SerializeField]
        private BuffDef _uncommonBuff;

        [SerializeField]
        private BuffDef _rareBuff;

        [SerializeField]
        private BuffDef _epicBuff;

        [SerializeField]
        private BuffDef _legendaryBuff;

        [Tooltip("If set, all quality buffs in this group will be treated as an instance of the base buff by the game.")]
        public bool InheritBaseBuffBehavior = true;

        [HideInInspector]
        [NonSerialized]
        public BuffIndex BaseBuffIndex = BuffIndex.None;

        public BuffIndex UncommonBuffIndex => _uncommonBuff ? _uncommonBuff.buffIndex : BuffIndex.None;

        public BuffIndex RareBuffIndex => _rareBuff ? _rareBuff.buffIndex : BuffIndex.None;

        public BuffIndex EpicBuffIndex => _epicBuff ? _epicBuff.buffIndex : BuffIndex.None;

        public BuffIndex LegendaryBuffIndex => _legendaryBuff ? _legendaryBuff.buffIndex : BuffIndex.None;

        private bool checkCanModify()
        {
            if (QualityCatalog.Availability.available)
            {
                Log.Error("Cannot modify BuffQualityGroup buffs after QualityCatalog is initialized");
                return false;
            }

            return true;
        }

        public BuffIndex GetBuffIndex(QualityTier qualityTier)
        {
            switch (qualityTier)
            {
                case QualityTier.None:
                    return BaseBuffIndex;
                case QualityTier.Uncommon:
                    return UncommonBuffIndex;
                case QualityTier.Rare:
                    return RareBuffIndex;
                case QualityTier.Epic:
                    return EpicBuffIndex;
                case QualityTier.Legendary:
                    return LegendaryBuffIndex;
                default:
                    throw new NotImplementedException($"Quality tier '{qualityTier}' is not implemented");
            }
        }

        public BuffDef GetBuffDef(QualityTier qualityTier)
        {
            switch (qualityTier)
            {
                case QualityTier.None:
                    return BuffCatalog.GetBuffDef(BaseBuffIndex);
                case QualityTier.Uncommon:
                    return _uncommonBuff;
                case QualityTier.Rare:
                    return _rareBuff;
                case QualityTier.Epic:
                    return _epicBuff;
                case QualityTier.Legendary:
                    return _legendaryBuff;
                default:
                    throw new NotImplementedException($"Quality tier '{qualityTier}' is not implemented");
            }
        }

        public void SetBuffDef(BuffDef buffDef, QualityTier qualityTier)
        {
            if (!checkCanModify())
                return;

            switch (qualityTier)
            {
                case QualityTier.None:
                    Log.Warning($"Cannot change base buff (group: '{name}')");
                    break;
                case QualityTier.Uncommon:
                    _uncommonBuff = buffDef;
                    break;
                case QualityTier.Rare:
                    _rareBuff = buffDef;
                    break;
                case QualityTier.Epic:
                    _epicBuff = buffDef;
                    break;
                case QualityTier.Legendary:
                    _legendaryBuff = buffDef;
                    break;
                default:
                    throw new NotImplementedException($"Quality tier '{qualityTier}' is not implemented");
            }
        }

        [Obsolete("Use " + nameof(CharacterBodyExtensions) + "." + nameof(CharacterBodyExtensions.GetBuffCounts) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public BuffQualityCounts GetBuffCounts(CharacterBody body)
        {
            return body ? body.GetBuffCounts(this) : BuffQualityCounts.zero;
        }

        [Obsolete("Use " + nameof(CharacterBodyExtensions) + "." + nameof(CharacterBodyExtensions.GetBuffCounts) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasBuff(CharacterBody body)
        {
            return HasBuff(body, out _);
        }

        [Obsolete("Use " + nameof(CharacterBodyExtensions) + "." + nameof(CharacterBodyExtensions.GetBuffCounts) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasBuff(CharacterBody body, out QualityTier buffQualityTier)
        {
            BuffQualityCounts buffCounts = GetBuffCounts(body);
            buffQualityTier = buffCounts.HighestQuality;
            return buffCounts.TotalCount > 0;
        }

        [Obsolete("Use " + nameof(CharacterBodyExtensions) + "." + nameof(CharacterBodyExtensions.GetBuffCounts) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasQualityBuff(CharacterBody body)
        {
            return HasQualityBuff(body, out _);
        }

        [Obsolete("Use " + nameof(CharacterBodyExtensions) + "." + nameof(CharacterBodyExtensions.GetBuffCounts) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasQualityBuff(CharacterBody body, out QualityTier buffQualityTier)
        {
            return HasBuff(body, out buffQualityTier) && buffQualityTier > QualityTier.None;
        }

        [Obsolete("Use " + nameof(CharacterBodyExtensions) + "." + nameof(CharacterBodyExtensions.RemoveAllBuffs) + "/" + nameof(CharacterBodyExtensions.RemoveAllQualityBuffs) + "/" + nameof(CharacterBodyExtensions.ConvertQualityBuffsToTier) + "/" + nameof(CharacterBodyExtensions.ConvertAllBuffsToQualityTier) + "() instead")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void EnsureBuffQualities(CharacterBody body, QualityTier buffQualityTier, bool includeBaseBuff = false)
        {
            if (!body)
                return;

            if (buffQualityTier == QualityTier.None)
            {
                if (includeBaseBuff)
                {
                    body.RemoveAllBuffs(this);
                }
                else
                {
                    body.RemoveAllQualityBuffs(this);
                }
            }
            else
            {
                if (includeBaseBuff)
                {
                    body.ConvertAllBuffsToQualityTier(this, buffQualityTier);
                }
                else
                {
                    body.ConvertQualityBuffsToTier(this, buffQualityTier);
                }
            }
        }

        IEnumerator IAsyncContentLoadCallback.OnContentLoad<TProgress>(TProgress progressReceiver)
        {
            if (BaseBuff)
            {
                populateBuffs(BaseBuff);
            }
            else if (BaseBuffReference != null && BaseBuffReference.RuntimeKeyIsValid())
            {
                AsyncOperationHandle<BuffDef> baseBuffLoad = AssetAsyncReferenceManager<BuffDef>.LoadAsset(BaseBuffReference);
                yield return baseBuffLoad.AsProgressCoroutine(progressReceiver);

                if (baseBuffLoad.IsValid() && baseBuffLoad.Status == AsyncOperationStatus.Succeeded)
                {
                    populateBuffs(baseBuffLoad.Result);
                }
                else
                {
                    Log.Error($"Failed to load base buff for quality group '{name}': {(baseBuffLoad.IsValid() ? baseBuffLoad.OperationException : "Invalid handle")}");
                }

                AssetAsyncReferenceManager<BuffDef>.UnloadAsset(BaseBuffReference);
            }

            progressReceiver.Report(1f);

            void populateBuffs(BuffDef baseBuff)
            {
                void populateBuffAsset(BuffDef buff, QualityTier qualityTier)
                {
                    if (!buff)
                    {
                        Log.Warning($"Missing variant '{qualityTier}' in buff group '{name}'");
                        return;
                    }

                    if (!buff.eliteDef)
                        buff.eliteDef = baseBuff.eliteDef;

                    if (!buff.startSfx)
                        buff.startSfx = baseBuff.startSfx;
                }

                populateBuffAsset(_uncommonBuff, QualityTier.Uncommon);
                populateBuffAsset(_rareBuff, QualityTier.Rare);
                populateBuffAsset(_epicBuff, QualityTier.Epic);
                populateBuffAsset(_legendaryBuff, QualityTier.Legendary);
            }
        }

        internal IEnumerator GenerateRuntimeAssetsAsync<TProgress>(ExtendedContentPack contentPack, TProgress progressReceiver = default)
            where TProgress : IProgress<float>
        {
            if (BaseBuff)
            {
                generateRuntimeAssets(BaseBuff);
            }
            else if (BaseBuffReference != null && BaseBuffReference.RuntimeKeyIsValid())
            {
                AsyncOperationHandle<BuffDef> baseBuffLoad = AssetAsyncReferenceManager<BuffDef>.LoadAsset(BaseBuffReference);
                yield return progressReceiver != null ? baseBuffLoad.AsProgressCoroutine(progressReceiver) : baseBuffLoad;

                if (baseBuffLoad.IsValid() && baseBuffLoad.Status == AsyncOperationStatus.Succeeded)
                {
                    generateRuntimeAssets(baseBuffLoad.Result);
                }
                else
                {
                    Log.Error($"Failed to load base buff for quality group '{name}': {(baseBuffLoad.IsValid() ? baseBuffLoad.OperationException : "Invalid handle")}");
                }

                AssetAsyncReferenceManager<BuffDef>.UnloadAsset(BaseBuffReference);
            }
            else
            {
                generateRuntimeAssets(null);
            }

            progressReceiver?.Report(1f);

            void generateRuntimeAssets(BuffDef baseBuff)
            {
                string baseBuffName;
                if (baseBuff)
                {
                    baseBuffName = baseBuff.name;
                }
                else
                {
                    baseBuffName = name;
                    if (baseBuffName.StartsWith("bg") && baseBuffName.Length > 2)
                        baseBuffName = baseBuffName.Substring(2);
                }

                Texture2D baseIconTexture = baseBuff && baseBuff.iconSprite ? baseBuff.iconSprite.texture : null;

                BuffDef createBuffDef(QualityTier qualityTier)
                {
                    QualityTierDef qualityTierDef = contentPack.qualityTierDefs.FirstOrDefault(qd => qd.qualityTier == qualityTier);
                    if (!qualityTierDef)
                    {
                        Log.Error($"Failed to find quality tier def {qualityTier}");
                    }

                    string buffName = baseBuffName + qualityTier;

                    BuffDef buffDef = ScriptableObject.CreateInstance<BuffDef>();
                    buffDef.name = $"bd{buffName}";
                    buffDef.buffColor = Color.white;

                    if (baseBuff)
                    {
                        buffDef.canStack = baseBuff.canStack;
                        buffDef.isDebuff = baseBuff.isDebuff;
                        buffDef.isDOT = baseBuff.isDOT;
                        buffDef.ignoreGrowthNectar = baseBuff.ignoreGrowthNectar;
                        buffDef.isCooldown = baseBuff.isCooldown;
                        buffDef.isHidden = baseBuff.isHidden;
                        buffDef.flags = baseBuff.flags;
                    }

                    if (baseIconTexture)
                    {
                        Texture2D qualityIconTexture = QualityCatalog.CreateQualityIconTexture(baseIconTexture, qualityTierDef, baseBuff ? baseBuff.buffColor : Color.white);
                        qualityIconTexture.name = $"tex{buffName}";

                        Sprite qualityIconSprite = Sprite.Create(qualityIconTexture, new Rect(0f, 0f, qualityIconTexture.width, qualityIconTexture.height), new Vector2(0.5f, 0.5f), qualityIconTexture.width / 10.24f);
                        qualityIconSprite.name = $"tex{buffName}";

                        buffDef.iconSprite = qualityIconSprite;
                    }
                    else if (baseBuff)
                    {
                        buffDef.iconSprite = baseBuff.iconSprite;
                    }

                    contentPack.buffDefs.Add(buffDef);

                    return buffDef;
                }

                if (!_uncommonBuff)
                {
                    _uncommonBuff = createBuffDef(QualityTier.Uncommon);
                }

                if (!_rareBuff)
                {
                    _rareBuff = createBuffDef(QualityTier.Rare);
                }

                if (!_epicBuff)
                {
                    _epicBuff = createBuffDef(QualityTier.Epic);
                }

                if (!_legendaryBuff)
                {
                    _legendaryBuff = createBuffDef(QualityTier.Legendary);
                }
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Generate BuffDefs")]
        private void GenerateBuffs()
        {
            string baseBuffName = name;
            if (baseBuffName.StartsWith("bg"))
                baseBuffName = baseBuffName.Substring(2);

            string currentDirectory = Path.GetDirectoryName(AssetDatabase.GetAssetPath(this));

            AsyncOperationHandle<BuffDef> baseBuffLoadHandle = default;
            BuffDef baseBuffDef = null;
            if (BaseBuffReference != null && BaseBuffReference.RuntimeKeyIsValid())
            {
                baseBuffLoadHandle = BaseBuffReference.LoadAssetAsync<BuffDef>();

                baseBuffDef = baseBuffLoadHandle.WaitForCompletion();
            }

            using ScopedAsyncOperationHandle<BuffDef> baseBuffLoadScope = new ScopedAsyncOperationHandle<BuffDef>(baseBuffLoadHandle);

            Texture2D baseIconTexture = baseBuffDef && baseBuffDef.iconSprite ? baseBuffDef.iconSprite.texture : null;

            BuffDef createBuffDef(QualityTier qualityTier)
            {
                string buffName = baseBuffName + qualityTier;

                BuffDef buffDef = ScriptableObject.CreateInstance<BuffDef>();
                buffDef.name = $"bd{buffName}";
                buffDef.buffColor = Color.white;

                if (baseBuffDef)
                {
                    buffDef.canStack = baseBuffDef.canStack;
                    buffDef.isDebuff = baseBuffDef.isDebuff;
                    buffDef.isDOT = baseBuffDef.isDOT;
                    buffDef.ignoreGrowthNectar = baseBuffDef.ignoreGrowthNectar;
                    buffDef.isCooldown = baseBuffDef.isCooldown;
                    buffDef.isHidden = baseBuffDef.isHidden;
                    buffDef.flags = baseBuffDef.flags;
                }

                string qualityIconTextureAssetPath = Path.Combine(currentDirectory, $"tex{buffName}.png");
                buffDef.iconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(qualityIconTextureAssetPath);
                if (!buffDef.iconSprite && baseIconTexture)
                {
                    Texture2D qualityIconTexture = QualityCatalog.CreateQualityIconTexture(baseIconTexture, qualityTier, baseBuffDef ? baseBuffDef.buffColor : Color.white);

                    File.WriteAllBytes(qualityIconTextureAssetPath, qualityIconTexture.EncodeToPNG());

                    AssetDatabase.ImportAsset(qualityIconTextureAssetPath);

                    TextureImporter textureImporter = (TextureImporter)AssetImporter.GetAtPath(qualityIconTextureAssetPath);
                    textureImporter.textureType = TextureImporterType.Sprite;
                    textureImporter.spritePixelsPerUnit = qualityIconTexture.width / 10.24f;
                    textureImporter.alphaIsTransparency = true;

                    TextureImporterSettings textureImporterSettings = new TextureImporterSettings();
                    textureImporter.ReadTextureSettings(textureImporterSettings);
                    textureImporterSettings.spriteGenerateFallbackPhysicsShape = false;
                    textureImporterSettings.mipmapEnabled = false;
                    textureImporter.SetTextureSettings(textureImporterSettings);

                    AssetDatabase.ImportAsset(qualityIconTextureAssetPath, ImportAssetOptions.ForceUpdate);

                    buffDef.iconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(qualityIconTextureAssetPath);
                }

                AssetDatabase.CreateAsset(buffDef, Path.Combine(currentDirectory, buffDef.name + ".asset"));

                return buffDef;
            }

            if (!_uncommonBuff)
            {
                _uncommonBuff = createBuffDef(QualityTier.Uncommon);
            }

            if (!_rareBuff)
            {
                _rareBuff = createBuffDef(QualityTier.Rare);
            }

            if (!_epicBuff)
            {
                _epicBuff = createBuffDef(QualityTier.Epic);
            }

            if (!_legendaryBuff)
            {
                _legendaryBuff = createBuffDef(QualityTier.Legendary);
            }
        }
#endif
    }
}
