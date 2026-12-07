using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace ItemQualities.Items
{
    public sealed class BonusGoldPackOnKillQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.BonusGoldPackOnKill;

        private uint _lastGoldAmount;

        private float _buffRefreshTimer;

        protected override void OnEnable()
        {
            _buffRefreshTimer = 0f;

            refreshBuff();
            _lastGoldAmount = body.master ? body.master.money : 0;
        }

        protected override void OnDisable()
        {
            if (NetworkServer.active)
            {
                for (int i = body.GetBuffCount(ItemQualitiesContent.Buffs.GoldenGun); i > 0; i--)
                {
                    body.RemoveBuff(ItemQualitiesContent.Buffs.GoldenGun);
                }
            }
        }

        public void FixedUpdate(float delta)
        {
            _buffRefreshTimer -= delta;
            if (_buffRefreshTimer <= 0f)
            {
                _buffRefreshTimer = 0.2f;

                uint goldAmount = body.master ? body.master.money : 0;
                if (goldAmount != _lastGoldAmount)
                {
                    _lastGoldAmount = goldAmount;
                    refreshBuff();
                }
            }
        }

        protected override void OnStacksChanged()
        {
            refreshBuff();
        }

        private void refreshBuff()
        {
            ref readonly ItemQualityCounts bonusGoldPackOnKill = ref stacks;

            int maxBuffCount = (20 * bonusGoldPackOnKill.UncommonCount) +
                               (40 * bonusGoldPackOnKill.RareCount) +
                               (60 * bonusGoldPackOnKill.EpicCount) +
                               (100 * bonusGoldPackOnKill.LegendaryCount);

            float targetBuffCountMultiplier;
            switch (bonusGoldPackOnKill.HighestQuality)
            {
                case QualityTier.None:
                    targetBuffCountMultiplier = 0f;
                    break;
                case QualityTier.Uncommon:
                    targetBuffCountMultiplier = 1f;
                    break;
                case QualityTier.Rare:
                    targetBuffCountMultiplier = 1.5f;
                    break;
                case QualityTier.Epic:
                    targetBuffCountMultiplier = 2f;
                    break;
                case QualityTier.Legendary:
                    targetBuffCountMultiplier = 3f;
                    break;
                default:
                    targetBuffCountMultiplier = 0f;
                    Log.Error($"Quality tier {bonusGoldPackOnKill.HighestQuality} is not implemented");
                    break;
            }

            uint money = body.master ? body.master.money : 0;
            int moneyAmountPerBuff = Run.instance.GetDifficultyScaledCost(25, Stage.instance.entryDifficultyCoefficient);

            int desiredBuffCount = (int)(targetBuffCountMultiplier * (money / (float)moneyAmountPerBuff));
            int targetBuffCount = Mathf.Min(maxBuffCount, desiredBuffCount);

            int currentBuffCount = body.GetBuffCount(ItemQualitiesContent.Buffs.GoldenGun);

            if (targetBuffCount != currentBuffCount)
            {
                if (targetBuffCount > currentBuffCount)
                {
                    for (int i = currentBuffCount; i < targetBuffCount; i++)
                    {
                        body.AddBuff(ItemQualitiesContent.Buffs.GoldenGun);
                    }
                }
                else // targetBuffCount < currentBuffCount
                {
                    for (int i = currentBuffCount; i > targetBuffCount; i--)
                    {
                        body.RemoveBuff(ItemQualitiesContent.Buffs.GoldenGun);
                    }
                }
            }
        }
    }
}
