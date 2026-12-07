using ItemQualities.Utilities.Extensions;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace ItemQualities.Items
{
    public sealed class FragileDamageBonusQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        private static EffectIndex _watchBreakEffectIndex = EffectIndex.Invalid;

        [SystemInitializer(typeof(EffectCatalog))]
        private static void Init()
        {
            _watchBreakEffectIndex = EffectCatalog.FindEffectIndex("DelicateWatchProcEffect");
            if (_watchBreakEffectIndex == EffectIndex.Invalid)
            {
                Log.Error("Failed to find watch break effect index");
            }
        }

        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.FragileDamageBonus;

        private bool _buffCountsDirty;

        private int _maxHits;

        protected override void OnEnable()
        {
            _buffCountsDirty = false;
            _maxHits = 0;

            if (!ReferenceEquals(masterExtraStats, null))
            {
                masterExtraStats.OnStageDamageInstancesTakenCountChangedServer += onStageDamageInstancesTakenCountChangedServer;
            }

            recalculateMaxHits();

            refreshBuffCounts();
        }

        protected override void OnDisable()
        {
            if (!ReferenceEquals(masterExtraStats, null))
            {
                masterExtraStats.OnStageDamageInstancesTakenCountChangedServer -= onStageDamageInstancesTakenCountChangedServer;
            }

            if (NetworkServer.active)
            {
                body.RemoveAllQualityBuffs(ItemQualitiesContent.BuffQualityGroups.FragileDamageBonusBuff);
            }
        }

        public void FixedUpdate(float delta)
        {
            if (_buffCountsDirty)
            {
                _buffCountsDirty = false;
                refreshBuffCounts();
            }
        }

        private void onStageDamageInstancesTakenCountChangedServer(CharacterMasterExtraStatsTracker _)
        {
            _buffCountsDirty = true;
        }

        protected override void OnStacksChanged()
        {
            ensureBuffQualities();

            recalculateMaxHits();

            refreshBuffCounts();
        }

        private void recalculateMaxHits()
        {
            switch (stacks.HighestQuality)
            {
                case QualityTier.Uncommon:
                    _maxHits = 12;
                    break;
                case QualityTier.Rare:
                    _maxHits = 15;
                    break;
                case QualityTier.Epic:
                    _maxHits = 20;
                    break;
                case QualityTier.Legendary:
                    _maxHits = 25;
                    break;
                default:
                    _maxHits = 0;
                    break;
            }
        }

        private void ensureBuffQualities()
        {
            body.ConvertQualityBuffsToTier(ItemQualitiesContent.BuffQualityGroups.FragileDamageBonusBuff, stacks.HighestQuality);
        }

        private void refreshBuffCounts()
        {
            int hitsTaken = masterExtraStats ? masterExtraStats.StageDamageInstancesTakenCount : 0;

            int currentBuffCount = body.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.FragileDamageBonusBuff).TotalQualityCount;
            int targetBuffCount = Mathf.Max(0, _maxHits - hitsTaken);

            int buffCountDiff = targetBuffCount - currentBuffCount;
            if (buffCountDiff != 0)
            {
                ensureBuffQualities();

                BuffIndex buffIndex = ItemQualitiesContent.BuffQualityGroups.FragileDamageBonusBuff.GetBuffIndex(stacks.HighestQuality);

                if (buffCountDiff > 0)
                {
                    for (int i = 0; i < buffCountDiff; i++)
                    {
                        body.AddBuff(buffIndex);
                    }
                }
                else
                {
                    for (int i = 0; i < -buffCountDiff; i++)
                    {
                        body.RemoveBuff(buffIndex);
                    }
                }

                if (targetBuffCount == 0)
                {
                    if (_watchBreakEffectIndex != EffectIndex.Invalid)
                    {
                        EffectData effectData = new EffectData
                        {
                            origin = body.corePosition
                        };

                        effectData.SetNetworkedObjectReference(body.gameObject);

                        EffectManager.SpawnEffect(_watchBreakEffectIndex, effectData, true);
                    }
                }
            }
        }
    }
}
