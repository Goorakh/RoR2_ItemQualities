using RoR2;
using UnityEngine;

namespace ItemQualities.Buffs
{
    public sealed class BugBlockQualityBuffBehavior : QualityBuffBodyBehavior
    {
        [BuffGroupAssociation(QualityBuffBehaviorUsageFlags.Server)]
        private static BuffQualityGroup GetBuffGroup()
        {
            return ItemQualitiesContent.BuffQualityGroups.BugBlock;
        }

        private GameObject _swarmAttachmentObj;

        protected override void OnEnable()
        {
            _swarmAttachmentObj = Instantiate(ItemQualitiesContent.NetworkedPrefabs.BugSwarmController);
            _swarmAttachmentObj.GetComponent<NetworkedBodyAttachment>().AttachToGameObjectAndSpawn(body.gameObject);
        }

        protected override void OnDisable()
        {
            Destroy(_swarmAttachmentObj);
            _swarmAttachmentObj = null;
        }
    }
}
