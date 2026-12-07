using RoR2;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class NovaOnLowHealthQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.NovaOnLowHealth;

        private GameObject _attachmentInstance;

        protected override void OnEnable()
        {
            _attachmentInstance = Instantiate(ItemQualitiesContent.NetworkedPrefabs.VagrantNovaItemQualityAttachment);
            _attachmentInstance.GetComponent<NetworkedBodyAttachment>().AttachToGameObjectAndSpawn(body.gameObject);
        }

        public void FixedUpdate(float delta)
        {
            if (!body.healthComponent.alive)
            {
                if (!ReferenceEquals(_attachmentInstance, null))
                {
                    Destroy(_attachmentInstance);
                    _attachmentInstance = null;
                }
            }
        }

        protected override void OnDisable()
        {
            if (!ReferenceEquals(_attachmentInstance, null))
            {
                Destroy(_attachmentInstance);
                _attachmentInstance = null;
            }
        }
    }
}
