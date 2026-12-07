using RoR2;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class SprintArmorQualityItemBehavior : QualityItemBodyBehavior
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.SprintArmor;

        private GameObject _sprintArmorDashAttachment;

        protected override void OnEnable()
        {
            _sprintArmorDashAttachment = Instantiate(ItemQualitiesContent.NetworkedPrefabs.SprintArmorDashAttachment);
            NetworkedBodyAttachment sprintArmorDashAttachment = _sprintArmorDashAttachment.GetComponent<NetworkedBodyAttachment>();
            sprintArmorDashAttachment.AttachToGameObjectAndSpawn(body.gameObject);
        }

        protected override void OnDisable()
        {
            Destroy(_sprintArmorDashAttachment);
            _sprintArmorDashAttachment = null;

            body.ClearTimedBuffs(ItemQualitiesContent.Buffs.SprintArmorDashCooldown);
        }
    }
}
