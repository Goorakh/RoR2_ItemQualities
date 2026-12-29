using RoR2;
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

        protected override void OnEnable()
        {
            _collider = GetComponent<Collider>();
            _cameraTargetParams = GetComponent<CameraTargetParams>();
            _interactor = GetComponent<Interactor>();

            ModelLocator modelLocator = body.modelLocator;
            if (modelLocator)
            {
                Transform modelScaleTransform = modelLocator.modelTransform;

                Transform modelOffsetTransform = null;
                if (modelLocator.modelTransform && modelLocator.modelTransform.parent && modelLocator.modelTransform.parent != body.transform)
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

                if (modelOffsetTransform && modelOffsetTransform != body.transform && modelOffsetTransform.parent)
                {
                    _modelOffsetTransform = modelOffsetTransform;
                }
            }
        }

        protected override void OnDisable()
        {
            setStack(ItemQualityCounts.zero);
        }

        protected override void OnStacksChanged()
        {
            base.OnStacksChanged();

            setStack(stacks);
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

            if (body.characterMotor)
            {
                body.characterMotor.Motor.SetCapsuleDimensions(body.characterMotor.capsuleRadius * scaleMult, body.characterMotor.capsuleHeight * scaleMult, body.characterMotor.capsuleYOffset * scaleMult);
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

            if (body.aimOriginTransform && body.aimOriginTransform != body.transform)
            {
                body.aimOriginTransform.localPosition *= scaleMult;
            }

            if (_cameraTargetParams && _cameraTargetParams.cameraPivotTransform && _cameraTargetParams.cameraPivotTransform != body.transform)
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
