using RoR2;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class QualityTierItemBodyBehavior : QualityItemBodyBehavior
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server | QualityItemBehaviorUsageFlags.Client)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.QualityTier;

        private Collider _collider;
        private CameraTargetParams _cameraTargetParams;
        private Interactor _interactor;

        private Transform _modelOffsetTransform;

        private ItemQualityCounts _previousStack;

        private void OnEnable()
        {
            _collider = GetComponent<Collider>();
            _cameraTargetParams = GetComponent<CameraTargetParams>();
            _interactor = GetComponent<Interactor>();

            ModelLocator modelLocator = Body.modelLocator;
            if (modelLocator)
            {
                Transform modelScaleTransform = modelLocator.modelTransform;

                Transform modelOffsetTransform = null;
                if (modelLocator.modelTransform && modelLocator.modelTransform.parent && modelLocator.modelTransform.parent != Body.transform)
                {
                    modelOffsetTransform = modelLocator.modelTransform.parent;
                }
                else if (modelLocator.modelParentTransform)
                {
                    modelOffsetTransform = modelLocator.modelParentTransform;
                }
                else if (modelScaleTransform && modelScaleTransform.IsChildOf(modelLocator.transform))
                {
                    modelOffsetTransform = modelScaleTransform;
                }

                if (modelOffsetTransform && modelOffsetTransform != Body.transform && modelOffsetTransform.parent)
                {
                    _modelOffsetTransform = modelOffsetTransform;
                }
            }
        }

        private void OnDisable()
        {
            setStack(ItemQualityCounts.zero);
        }

        protected override void OnStacksChanged()
        {
            base.OnStacksChanged();

            setStack(Stacks);
        }

        private void setStack(in ItemQualityCounts newStack)
        {
            if (_previousStack == newStack)
                return;

            float previousScale = QualityTierItem.GetBodyScale(_previousStack.HighestQuality);
            float newScale = QualityTierItem.GetBodyScale(newStack.HighestQuality);

            float scaleMult = newScale / previousScale;

            _previousStack = newStack;

            if (Mathf.Abs(1f - scaleMult) < Mathf.Epsilon)
                return;

            if (_modelOffsetTransform)
            {
                _modelOffsetTransform.localPosition *= scaleMult;
            }

            if (Body.characterMotor)
            {
                Body.characterMotor.Motor.SetCapsuleDimensions(Body.characterMotor.capsuleRadius * scaleMult, Body.characterMotor.capsuleHeight * scaleMult, Body.characterMotor.capsuleYOffset * scaleMult);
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

            if (Body.aimOriginTransform && Body.aimOriginTransform != Body.transform)
            {
                Body.aimOriginTransform.localPosition *= scaleMult;
            }

            if (_cameraTargetParams && _cameraTargetParams.cameraPivotTransform && _cameraTargetParams.cameraPivotTransform != Body.transform)
            {
                _cameraTargetParams.cameraPivotTransform.localPosition *= scaleMult;
            }

            if (_interactor)
            {
                _interactor.maxInteractionDistance *= scaleMult;
            }
        }
    }
}
