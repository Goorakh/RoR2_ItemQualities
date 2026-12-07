using ItemQualities.Utilities.Extensions;
using RoR2;
using UnityEngine.Networking;

namespace ItemQualities.Items
{
    public sealed class KillEliteFrenzyQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.KillEliteFrenzy;

        protected override void OnDisable()
        {
            if (NetworkServer.active)
            {
                body.RemoveAllQualityBuffs(ItemQualitiesContent.BuffQualityGroups.KillEliteFrenzyBuff);
            }
        }

        public void FixedUpdate(float delta)
        {
            if (NetworkServer.active)
            {
                if (!body.HasBuff(RoR2Content.Buffs.NoCooldowns) &&
                    body.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.KillEliteFrenzyBuff).TotalQualityCount > 0)
                {
                    body.RemoveAllQualityBuffs(ItemQualitiesContent.BuffQualityGroups.KillEliteFrenzyBuff);
                }
            }
        }

        protected override void OnStacksChanged()
        {
            body.ConvertQualityBuffsToTier(ItemQualitiesContent.BuffQualityGroups.KillEliteFrenzyBuff, stacks.HighestQuality);
        }
    }
}
