using HG;
using ItemQualities.Items;
using ItemQualities.Utilities.Extensions;
using R2API;
using RoR2;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ItemQualities
{
    public static class BodyQualityManager
    {
        private static readonly float[] _qualityTierScaleMultipliers = new float[(int)QualityTier.Count];

        [SystemInitializer(typeof(BodyCatalog))]
        private static void Init()
        {
            for (int i = 0; i < (int)QualityTier.Count; i++)
            {
                _qualityTierScaleMultipliers[i] = 1.35f + Mathf.Log(i + 1, 4f);
            }

            RecalculateStatsAPI.GetStatCoefficients += getStatCoefficients;

            On.RoR2.Util.GetBestBodyName += Util_GetBestBodyName;
            On.RoR2.CameraTargetParams.CalcParams += CameraTargetParams_CalcParams;

            MasterSummon.onServerMasterSummonGlobal += onServerMasterSummonGlobal;

            foreach (GameObject bodyPrefab in BodyCatalog.allBodyPrefabs)
            {
                bodyPrefab.EnsureComponent<QualityBodyScaleController>();
            }
        }

        private static void getStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            QualityTier qualityTier = GetBodyHeldQualityTier(sender);
            if (qualityTier != QualityTier.None)
            {
                args.desiredScaleTotalMult *= GetBodyScale(qualityTier);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetBodyScale(QualityTier qualityTier)
        {
            return ArrayUtils.GetSafe(_qualityTierScaleMultipliers, (int)qualityTier, 1f);
        }

        /// <summary>
        /// The "permanent" quality tier of this body, use this for things that have a large impact, such as scaling the body or affecting summons
        /// </summary>
        /// <param name="body"></param>
        /// <returns></returns>
        public static QualityTier GetBodyHeldQualityTier(CharacterBody body)
        {
            QualityTier bodyQualityTier = QualityTier.None;

            if (body.inventory)
            {
                QualityTier itemQualityTier = body.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.QualityTier).HighestQuality;
                if (itemQualityTier > bodyQualityTier)
                {
                    bodyQualityTier = itemQualityTier;
                }

                EquipmentState currentEquipment = body.inventory.GetEquipment(body.inventory.activeEquipmentLocation);
                EquipmentIndex currentEquipmentIndex = currentEquipment.equipmentIndex;
                EliteDef currentEliteDef = EliteCatalog.GetEliteDefFromEquipmentIndex(currentEquipmentIndex);
                if (currentEliteDef != null)
                {
                    QualityTier heldEliteAspectQualityTier = QualityCatalog.GetQualityTier(currentEquipmentIndex);
                    if (heldEliteAspectQualityTier > bodyQualityTier)
                    {
                        bodyQualityTier = heldEliteAspectQualityTier;
                    }
                }
            }

            return bodyQualityTier;
        }

        /// <summary>
        /// Includes temporary quality modifiers from buffs, use for things which do not have a large impact on the body, such as display name or recoloring
        /// </summary>
        /// <param name="body"></param>
        /// <returns></returns>
        public static QualityTier GetBodyEffectiveQualityTier(CharacterBody body)
        {
            QualityTier bodyQualityTier = GetBodyHeldQualityTier(body);

            if (body.isElite)
            {
                QualityTier eliteQualityTier = QualityTier.None;

                foreach (BuffIndex buffIndex in BuffCatalog.eliteBuffIndices)
                {
                    if (body.HasBuff(buffIndex))
                    {
                        QualityTier eliteBuffQualityTier = QualityCatalog.GetQualityTier(buffIndex);
                        if (eliteBuffQualityTier > eliteQualityTier)
                        {
                            eliteQualityTier = eliteBuffQualityTier;
                        }
                    }
                }

                if (eliteQualityTier > bodyQualityTier)
                {
                    bodyQualityTier = eliteQualityTier;
                }
            }

            return bodyQualityTier;
        }

        private static void onServerMasterSummonGlobal(MasterSummon.MasterSummonReport summonReport)
        {
            if (!summonReport.summonMasterInstance || !summonReport.summonMasterInstance.inventory)
                return;

            GameObject summonerBodyObject = summonReport.masterSummon?.summonerBodyObject;
            CharacterBody summonerBody = summonerBodyObject ? summonerBodyObject.GetComponent<CharacterBody>() : null;
            if (!summonerBody)
                return;

            QualityTier summonerQualityTier = GetBodyHeldQualityTier(summonerBody);
            QualityTier summonQualityTier = GetBodyHeldQualityTier(summonReport.summonBodyInstance);
            if (summonerQualityTier > summonQualityTier)
            {
                summonReport.summonMasterInstance.inventory.GiveItemPermanent(ItemQualitiesContent.ItemQualityGroups.QualityTier.GetItemIndex(summonerQualityTier));
            }
        }

        private static void CameraTargetParams_CalcParams(On.RoR2.CameraTargetParams.orig_CalcParams orig, CameraTargetParams self, out CharacterCameraParamsData dest)
        {
            orig(self, out dest);

            if (self.TryGetComponent(out CharacterBody body))
            {
                float bodyScale = GetBodyScale(GetBodyHeldQualityTier(body));
                dest.idealLocalCameraPos.value *= bodyScale;
                dest.pivotVerticalOffset.value *= bodyScale;
            }
        }

        private static string Util_GetBestBodyName(On.RoR2.Util.orig_GetBestBodyName orig, GameObject bodyObject)
        {
            string bodyName = orig(bodyObject);

            if (bodyObject && bodyObject.TryGetComponent(out CharacterBody body))
            {
                QualityTier bodyQualityTier = GetBodyEffectiveQualityTier(body);
                if (bodyQualityTier > QualityTier.None)
                {
                    QualityTierDef qualityTierDef = QualityCatalog.GetQualityTierDef(bodyQualityTier);
                    if (!string.IsNullOrWhiteSpace(qualityTierDef.modifierToken))
                    {
                        bodyName = Language.GetStringFormatted(qualityTierDef.modifierToken, bodyName);
                    }
                }
            }

            return bodyName;
        }

        private sealed class QualityBodyScaleController : MonoBehaviour
        {
            private CharacterBody _body;
            private Collider _collider;
            private CameraTargetParams _cameraTargetParams;
            private Interactor _interactor;

            private Transform[] _modelScaleTransforms = Array.Empty<Transform>();

            private Transform[] _modelOffsetTransforms = Array.Empty<Transform>();

            private PrintController _modelPrintController;

            private DynamicRoll _dynamicRoll;

            private float _previousDesiredScale = 1f;

            private void Start()
            {
                _body = GetComponent<CharacterBody>();
                _collider = GetComponent<Collider>();
                _cameraTargetParams = GetComponent<CameraTargetParams>();
                _interactor = GetComponent<Interactor>();

                using var _0 = ListPool<Transform>.RentCollection(out List<Transform> modelScaleTransformsList);
                using var _1 = ListPool<Transform>.RentCollection(out List<Transform> modelOffsetTransformsList);

                ModelLocator modelLocator = _body.modelLocator;
                Transform modelTransform = _body.modelLocator ? _body.modelLocator.modelTransform : null;
                if (modelLocator)
                {
                    // In order to maintain model offsets when scaling a body, the local position of a model may need to be adjusted. Since if a model is placed at (0, 0.1, 0) at 1.0 scale, it should be placed at (0, 0.2, 0) when at 2.0 scale.
                    Transform modelOffsetTransform = null;

                    // The model is parented to something that isn't the body itself. This is likely the transform used to offset a model. This is preferable to .modelParentTransform in cases where the model is not detached from the body.
                    if (modelTransform && modelTransform.parent && !ReferenceEquals(modelTransform.parent, _body.transform))
                    {
                        modelOffsetTransform = modelTransform.parent;
                    }
                    // The model locator knows of a parent transform which may or may not be detached from the body. This is used by the game to give detached models an offset.
                    else if (modelLocator.modelParentTransform)
                    {
                        modelOffsetTransform = modelLocator.modelParentTransform;
                    }
                    // The model is not detached, and has no parent transform, use the model's position itself to offset.
                    else if (modelTransform && modelTransform.IsChildOf(modelLocator.transform))
                    {
                        modelOffsetTransform = modelTransform;
                    }

                    // Finally, the transform we find can in some cases be a root object (such as the body itself, note that the body may actually be parented to something else in some cases, so we must check for the body transform explicitly), and offsetting the local position wouldn't make sense
                    if (modelOffsetTransform && !ReferenceEquals(modelOffsetTransform, _body.transform) && modelOffsetTransform.parent)
                    {
                        modelOffsetTransformsList.Add(modelOffsetTransform);
                    }

                    _modelPrintController = modelLocator.GetModelComponent<PrintController>();

                    if (modelTransform)
                    {
                        _dynamicRoll = modelTransform.GetComponentInChildren<DynamicRoll>();

                        foreach (ParticleSystem particleSystem in modelTransform.GetComponentsInChildren<ParticleSystem>())
                        {
                            if (particleSystem.main.scalingMode == ParticleSystemScalingMode.Local)
                            {
                                modelScaleTransformsList.Add(particleSystem.transform);
                            }
                        }
                    }
                }
                
                // Offset the aimOriginTransform unless it is already part of the model hierarchy
                if (_body.aimOriginTransform &&
                    !ReferenceEquals(_body.aimOriginTransform, _body.transform) &&
                    (ReferenceEquals(modelTransform, null) || !_body.aimOriginTransform.IsChildOf(modelTransform)))
                {
                    modelOffsetTransformsList.Add(_body.aimOriginTransform);
                }

                // Offset the camera pivot unless it is already part of the model hierarchy
                if (_cameraTargetParams &&
                    _cameraTargetParams.cameraPivotTransform &&
                    !ReferenceEquals(_cameraTargetParams.cameraPivotTransform, _body.transform) &&
                    (ReferenceEquals(modelTransform, null) || !_cameraTargetParams.cameraPivotTransform.IsChildOf(modelTransform)))
                {
                    modelOffsetTransformsList.Add(_cameraTargetParams.cameraPivotTransform);
                }

                if (modelOffsetTransformsList.Count > 0)
                {
                    _modelOffsetTransforms = modelOffsetTransformsList.ToArray();
                }

                if (modelScaleTransformsList.Count > 0)
                {
                    _modelScaleTransforms = modelScaleTransformsList.ToArray();
                }

                _body.onRecalculateStats += onRecalculateStats;
                updateDesiredScale();
            }

            private void onRecalculateStats(CharacterBody body)
            {
                updateDesiredScale();
            }

            private void updateDesiredScale()
            {
                setDesiredScale(GetBodyScale(GetBodyHeldQualityTier(_body)));
            }

            private void setDesiredScale(float newDesiredScale)
            {
                if (Mathf.Abs(_previousDesiredScale - newDesiredScale) <= 0.01f)
                    return;

                float scaleMult = newDesiredScale / _previousDesiredScale;

                _previousDesiredScale = newDesiredScale;

                // Some bodies have a ModelLocator component that is disabled, and thus their desired scale from the body is never acted on.
                // So just apply the scaling ourselves if this is the case.
                if (_body.modelLocator && !_body.modelLocator.enabled)
                {
                    _body.modelLocator.modelTransform.localScale *= scaleMult;
                }

                foreach (Transform scaleTransform in _modelScaleTransforms)
                {
                    if (scaleTransform)
                    {
                        scaleTransform.localScale *= scaleMult;
                    }
                }

                foreach (Transform offsetTransform in _modelOffsetTransforms)
                {
                    if (offsetTransform)
                    {
                        // Some parts of the model, usually anchor points/muzzles, may not receive the scale through the ModelLocator, and thus become misaligned when a body is scaled.
                        // Compensate for the scaling by offsetting their positions instead
                        offsetTransform.localPosition *= scaleMult;
                    }
                }

                if (_body.characterMotor)
                {
                    _body.characterMotor.Motor.SetCapsuleDimensions(_body.characterMotor.capsuleRadius * scaleMult, _body.characterMotor.capsuleHeight * scaleMult, _body.characterMotor.capsuleYOffset * scaleMult);
                }
                else
                {
                    switch (_collider)
                    {
                        case CapsuleCollider capsuleCollider:
                            capsuleCollider.height *= scaleMult;
                            capsuleCollider.radius *= scaleMult;
                            capsuleCollider.center *= scaleMult;
                            break;
                        case SphereCollider sphereCollider:
                            sphereCollider.radius *= scaleMult;
                            sphereCollider.center *= scaleMult;
                            break;
                        case BoxCollider boxCollider:
                            boxCollider.size *= scaleMult;
                            boxCollider.center *= scaleMult;
                            break;
                    }
                }

                if (_interactor)
                {
                    _interactor.maxInteractionDistance *= scaleMult;
                }

                if (_modelPrintController)
                {
                    // A print height of 0 is the model's origin point, we need to keep the print at the same local space when the model has been scaled
                    _modelPrintController.startingPrintHeight *= scaleMult;
                }

                if (_dynamicRoll)
                {
                    _dynamicRoll.radius *= scaleMult;
                }
            }
        }
    }
}
