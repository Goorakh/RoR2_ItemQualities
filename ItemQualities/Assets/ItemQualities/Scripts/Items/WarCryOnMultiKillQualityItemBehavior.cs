using ItemQualities.Utilities.Extensions;
using RoR2;

namespace ItemQualities.Items
{
    public sealed class WarCryOnMultiKillQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.WarCryOnMultiKill;

        private bool _hadWarCryBuff;

        private bool hasWarCryBuff => body.HasBuff(RoR2Content.Buffs.WarCryBuff) || body.HasBuff(RoR2Content.Buffs.TeamWarCry);

        protected override void OnEnable()
        {
            bodyExtraStats.OnKilledOther += onKilledOther;

            setWarCryBuffCount(hasWarCryBuff ? bodyExtraStats.EliteKillCount : 0);
            _hadWarCryBuff = hasWarCryBuff;
        }

        protected override void OnDisable()
        {
            bodyExtraStats.OnKilledOther -= onKilledOther;

            setWarCryBuffCount(0);
        }

        public void FixedUpdate(float delta)
        {
            bool hasBuff = hasWarCryBuff;
            if (hasBuff != _hadWarCryBuff)
            {
                setWarCryBuffCount(hasBuff ? bodyExtraStats.EliteKillCount : 0);
                _hadWarCryBuff = hasBuff;
            }
        }

        private void onKilledOther(DamageReport damageReport)
        {
            if (damageReport.victimIsElite)
            {
                if (hasWarCryBuff)
                {
                    setWarCryBuffCount(bodyExtraStats.EliteKillCount);
                }
            }
        }

        protected override void OnStacksChanged()
        {
            setWarCryBuffCount(hasWarCryBuff ? bodyExtraStats.EliteKillCount : 0);
        }

        private void setWarCryBuffCount(int count)
        {
            int currentBuffCount = body.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.MultikillWarCryBuff).TotalQualityCount;
            if (currentBuffCount != count)
            {
                BuffIndex qualityBuffIndex = ItemQualitiesContent.BuffQualityGroups.MultikillWarCryBuff.GetBuffIndex(stacks.HighestQuality);

                if (currentBuffCount < count)
                {
                    for (int i = currentBuffCount; i < count; i++)
                    {
                        body.AddBuff(qualityBuffIndex);
                    }
                }
                else
                {
                    for (int i = currentBuffCount; i > count; i--)
                    {
                        body.RemoveBuff(qualityBuffIndex);
                    }
                }

                body.ConvertQualityBuffsToTier(ItemQualitiesContent.BuffQualityGroups.MultikillWarCryBuff, stacks.HighestQuality);
            }
        }
    }
}
