using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using RoR2;
using RoR2BepInExPack.GameAssetPathsBetter;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ItemQualities
{
    public sealed class IncreaseHealingItemDisplayUpdater : MonoBehaviour
    {
        private static int _glowMaterialIndex;

        [SerializeField]
        private MeshRenderer _meshRenderer;

        private CharacterBodyExtraStatsTracker _bodyStats;

        private MaterialPropertyBlock _materialPropertyBlock;

        private float _lastDisplayedIndicatorAlpha = 0f;

        [SystemInitializer]
        private static IEnumerator Init()
        {
            AsyncOperationHandle<Material> matImmuneHandle = AddressableUtil.LoadAssetAsync<Material>(RoR2_Base_Common.matImmune_mat);

            yield return matImmuneHandle;

            if (!matImmuneHandle.AssertLoaded("matImmune"))
                yield break;

            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_IncreaseHealing.DisplayAntler_prefab).OnSuccess(antlerDisplayPrefab =>
            {
                IncreaseHealingItemDisplayUpdater displayUpdater = antlerDisplayPrefab.AddComponent<IncreaseHealingItemDisplayUpdater>();
                if (antlerDisplayPrefab.transform.ExpectChildComponent("AntlerMeshDual", out MeshRenderer meshRenderer))
                {
                    displayUpdater._meshRenderer = meshRenderer;

                    List<Material> materials = new List<Material>();
                    
                    meshRenderer.GetSharedMaterials(materials);
                    
                    Material glowMaterial = new Material(matImmuneHandle.Result);
                    glowMaterial.SetFloat(ShaderProperties._AlphaBoost, 0f);
                    glowMaterial.SetFloat(ShaderProperties._OffsetAmount, 0.5f);

                    materials.Add(glowMaterial);
                    _glowMaterialIndex = materials.Count - 1;

                    meshRenderer.SetSharedMaterials(materials);
                }
            });
        }

        private void Start()
        {
            CharacterModel characterModel = GetComponentInParent<CharacterModel>();
            if (characterModel)
            {
                CharacterBody body = characterModel.body;
                if (body)
                {
                    _bodyStats = body.GetComponentCached<CharacterBodyExtraStatsTracker>();
                }
            }

            _materialPropertyBlock = new MaterialPropertyBlock();
        }

        private void FixedUpdate()
        {
            if (!_meshRenderer || !_bodyStats)
                return;

            float targetIndicatorAlpha = _bodyStats.IncreaseHealingPreImmunityIndicator ? 1 : 0;
            if (Mathf.Abs(_lastDisplayedIndicatorAlpha - targetIndicatorAlpha) > Mathf.Epsilon)
            {
                _meshRenderer.GetPropertyBlock(_materialPropertyBlock, _glowMaterialIndex);
                _materialPropertyBlock.SetFloat(ShaderProperties._AlphaBoost, targetIndicatorAlpha);
                _meshRenderer.SetPropertyBlock(_materialPropertyBlock, _glowMaterialIndex);

                _lastDisplayedIndicatorAlpha = targetIndicatorAlpha;
            }
        }
    }
}
