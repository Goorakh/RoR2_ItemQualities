using ItemQualities.Utilities.Extensions;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace ItemQualities.Items
{
    public sealed class SprintOutOfCombatQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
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
        }

        protected override void OnDisable()
        {
            if (NetworkServer.active)
            {
                setProvidingBuff(false);
            }
        }

        public void FixedUpdate(float delta)
        {
            if (NetworkServer.active)
            {
                setProvidingBuff((TeleporterInteraction.instance && TeleporterInteraction.instance.isCharged) || (MoonBatteryMissionController.instance && MoonBatteryMissionController.instance.numChargedBatteries >= MoonBatteryMissionController.instance.numRequiredBatteries));
            }
        }

        protected override void OnStacksChanged()
        {
            body.ConvertQualityBuffsToTier(ItemQualitiesContent.BuffQualityGroups.WhipBoost, stacks.HighestQuality);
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
                    Vector3 bodyForward = body.transform.forward;
                    if (body.characterDirection)
                    {
                        if (body.characterDirection.moveVector.sqrMagnitude > Mathf.Epsilon)
                        {
                            bodyForward = body.characterDirection.moveVector.normalized;
                        }
                        else
                        {
                            bodyForward = body.characterDirection.forward;
                        }
                    }

                    EffectData effectData = new EffectData
                    {
                        origin = body.corePosition,
                        rotation = Util.QuaternionSafeLookRotation(bodyForward)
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
