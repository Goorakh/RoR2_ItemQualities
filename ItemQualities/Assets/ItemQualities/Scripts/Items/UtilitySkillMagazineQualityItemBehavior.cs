using RoR2;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class UtilitySkillMagazineQualityItemBehavior : QualityItemBodyBehavior
    {
        private static EffectIndex _restockEffectIndex = EffectIndex.Invalid;

        [SystemInitializer(typeof(EffectCatalog))]
        private static void Init()
        {
            _restockEffectIndex = EffectCatalog.FindEffectIndex("AmmoPackPickupEffect");
            if (_restockEffectIndex == EffectIndex.Invalid)
            {
                Log.Error("Failed to find restock effect index");
            }
        }

        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Authority)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.UtilitySkillMagazine;

        private Run.FixedTimeStamp _lastUtilitySkillRechargeTime;

        protected override void OnEnable()
        {
            GenericSkillHooks.OnSkillRechargeAuthority += onSkillRechargeAuthority;
            body.onSkillActivatedAuthority += onSkillActivatedAuthority;

            _lastUtilitySkillRechargeTime = Run.FixedTimeStamp.negativeInfinity;
        }

        protected override void OnDisable()
        {
            GenericSkillHooks.OnSkillRechargeAuthority -= onSkillRechargeAuthority;
            body.onSkillActivatedAuthority -= onSkillActivatedAuthority;
        }

        private void onSkillRechargeAuthority(GenericSkill skill)
        {
            if (body.skillLocator && skill && ReferenceEquals(skill, body.skillLocator.utility))
            {
                _lastUtilitySkillRechargeTime = Run.FixedTimeStamp.now;
            }
        }

        private void onSkillActivatedAuthority(GenericSkill skill)
        {
            if (body.inputBank.skill3.justPressed && body.skillLocator && skill && ReferenceEquals(skill, body.skillLocator.utility))
            {
                ref readonly ItemQualityCounts utilitySkillMagazine = ref stacks;

                float cooldownRefundWindow = 0.1f;
                float cooldownReductionWindow = cooldownRefundWindow + 0.2f;

                if (_lastUtilitySkillRechargeTime.timeSince <= cooldownRefundWindow)
                {
                    skill.AddOneStock();

                    if (_restockEffectIndex != EffectIndex.Invalid)
                    {
                        EffectManager.SpawnEffect(_restockEffectIndex, new EffectData
                        {
                            origin = body.corePosition
                        }, true);
                    }
                }
                else if (_lastUtilitySkillRechargeTime.timeSince <= cooldownReductionWindow)
                {
                    float remainingCooldownMultiplier = Mathf.Pow(1f - 0.1f, utilitySkillMagazine.UncommonCount) *
                                                        Mathf.Pow(1f - 0.2f, utilitySkillMagazine.RareCount) *
                                                        Mathf.Pow(1f - 0.3f, utilitySkillMagazine.EpicCount) *
                                                        Mathf.Pow(1f - 0.5f, utilitySkillMagazine.LegendaryCount);

                    skill.rechargeStopwatch += skill.cooldownRemaining * (1f - remainingCooldownMultiplier);
                }
            }
        }
    }
}
