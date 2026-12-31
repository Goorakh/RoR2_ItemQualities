using ItemQualities.Utilities.Extensions;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace ItemQualities.Items
{
    public sealed class SprintOutOfCombatQualityItemBehavior : QualityItemBodyBehavior
    {
        private static EffectIndex _whipActivateEffectIndex = EffectIndex.Invalid;

        [SystemInitializer(typeof(EffectCatalog))]
        private static void Init()
        {
            _whipActivateEffectIndex = EffectCatalog.FindEffectIndex("SprintActivate");
            if (_whipActivateEffectIndex == EffectIndex.Invalid)
            {
                Log.Warning("Failed to find whip activate effect index");
            }
        }

        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.SprintOutOfCombat;

        private bool _providingBuff;

        protected override void OnEnable()
        {
            _providingBuff = false;

            BossGroup.onBossGroupStartServer += onBossGroupStartServer;
            BossGroup.onBossGroupDefeatedServer += onBossGroupDefeatedServer;

            updateBuffStatus();
        }

        protected override void OnDisable()
        {
            BossGroup.onBossGroupStartServer -= onBossGroupStartServer;
            BossGroup.onBossGroupDefeatedServer -= onBossGroupDefeatedServer;

            if (NetworkServer.active)
            {
                setProvidingBuff(false);
            }
        }

        private void onBossGroupStartServer(BossGroup bossGroup)
        {
            if (!_providingBuff)
            {
                updateBuffStatus();
            }
        }

        private void onBossGroupDefeatedServer(BossGroup bossGroup)
        {
            if (_providingBuff)
            {
                updateBuffStatus();
            }
        }

        private static bool isAnyBossGroupActive()
        {
            foreach (BossGroup bossGroup in InstanceTracker.GetInstancesList<BossGroup>())
            {
                if (bossGroup.shouldDisplayHealthBarOnHud && bossGroup.combatSquad && bossGroup.combatSquad.memberCount > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private void updateBuffStatus()
        {
            setProvidingBuff(isAnyBossGroupActive());
        }

        protected override void OnStacksChanged()
        {
            body.ConvertQualityBuffsToTier(ItemQualitiesContent.BuffQualityGroups.WhipBoost, stacks.HighestQuality);
        }

        private Vector3 getForwardDirection()
        {
            if (body.characterDirection)
            {
                if (body.characterDirection.moveVector.sqrMagnitude > Mathf.Epsilon)
                {
                    return body.characterDirection.moveVector.normalized;
                }

                return body.characterDirection.forward;
            }

            return body.transform.forward;
        }

        private void setProvidingBuff(bool providingBuff)
        {
            if (providingBuff == _providingBuff)
                return;

            _providingBuff = providingBuff;
            if (providingBuff)
            {
                QualityTier buffQualityTier = stacks.HighestQuality;
                QualityTierDef buffQualityTierDef = QualityCatalog.GetQualityTierDef(buffQualityTier);

                body.AddBuff(ItemQualitiesContent.BuffQualityGroups.WhipBoost.GetBuffIndex(buffQualityTier));

                if (_whipActivateEffectIndex != EffectIndex.Invalid)
                {
                    EffectData effectData = new EffectData
                    {
                        origin = body.corePosition,
                        rotation = Util.QuaternionSafeLookRotation(getForwardDirection())
                    };

                    if (buffQualityTierDef)
                    {
                        effectData.color = buffQualityTierDef.color;
                    }

                    EffectManager.SpawnEffect(_whipActivateEffectIndex, effectData, true);
                }
            }
            else
            {
                body.RemoveAllQualityBuffs(ItemQualitiesContent.BuffQualityGroups.WhipBoost);
            }
        }
    }
}
