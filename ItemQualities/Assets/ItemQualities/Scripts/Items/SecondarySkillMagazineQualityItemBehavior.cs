using ItemQualities.Utilities;
using RoR2;
using RoR2.Skills;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class SecondarySkillMagazineQualityItemBehavior : QualityItemBodyBehavior
    {
        private static int[] _onActivateBlacklistSkillIndices = Array.Empty<int>();

        private static int[] _otherSkillIndicesToRestock = Array.Empty<int>();

        private static EffectIndex _restockEffectIndex = EffectIndex.Invalid;

        [SystemInitializer(typeof(EffectCatalog), typeof(SkillCatalog))]
        private static void Init()
        {
            _restockEffectIndex = EffectCatalog.FindEffectIndex("AmmoPackPickupEffect");
            if (_restockEffectIndex == EffectIndex.Invalid)
            {
                Log.Error("Failed to find restock effect index");
            }

            List<int> onActivateBlacklistSkillIndices = new List<int>();
            foreach (SkillDef skillDef in SkillCatalog.allSkillDefs)
            {
                if (skillDef.stockToConsume == 0)
                {
                    onActivateBlacklistSkillIndices.Add(skillDef.skillIndex);
                    Log.Debug($"Blacklist {SkillCatalog.GetSkillName(skillDef.skillIndex)}: Doesn't consume stock");
                }
            }

            HashSet<int> otherSkillIndicesToRestock = new HashSet<int>();
            tryAddSkillByName("SnipeHeavy", otherSkillIndicesToRestock);

            static void tryAddSkillByName(string name, HashSet<int> skillIndices)
            {
                int skillIndex = SkillCatalog.FindSkillIndexByName(name);
                if (skillIndex != -1)
                {
                    skillIndices.Add(skillIndex);
                }
            }

            if (onActivateBlacklistSkillIndices.Count > 0)
            {
                _onActivateBlacklistSkillIndices = onActivateBlacklistSkillIndices.ToArray();
                Array.Sort(_onActivateBlacklistSkillIndices);
            }

            if (otherSkillIndicesToRestock.Count > 0)
            {
                _otherSkillIndicesToRestock = otherSkillIndicesToRestock.ToArray();
                Array.Sort(_otherSkillIndicesToRestock);
            }
        }

        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Authority)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.SecondarySkillMagazine;

        protected override void OnEnable()
        {
            body.onSkillActivatedAuthority += onSkillActivatedAuthority;
            SkillHooks.OnSkillUsedIndirectAuthority += onSkillUsedIndirectAuthority;
        }

        protected override void OnDisable()
        {
            body.onSkillActivatedAuthority -= onSkillActivatedAuthority;
            SkillHooks.OnSkillUsedIndirectAuthority -= onSkillUsedIndirectAuthority;
        }

        private void onSkillActivatedAuthority(GenericSkill skill)
        {
            if (Array.BinarySearch(_onActivateBlacklistSkillIndices, skill.skillDef.skillIndex) >= 0)
                return;

            if (body.skillLocator && ReferenceEquals(skill, body.skillLocator.secondary))
            {
                rollRestockSkill(skill);
            }
        }

        private void onSkillUsedIndirectAuthority(GenericSkill skill)
        {
            if (!body.skillLocator)
                return;

            if (ReferenceEquals(skill, body.skillLocator.secondary))
            {
                rollRestockSkill(skill);
            }
        }

        private void rollRestockSkill(GenericSkill skill)
        {
            ref readonly ItemQualityCounts secondarySkillMagazine = ref stacks;

            float freeRestockChanceNormalized = 1f - (Mathf.Pow(1f - 0.15f, secondarySkillMagazine.UncommonCount) *
                                                      Mathf.Pow(1f - 0.25f, secondarySkillMagazine.RareCount) *
                                                      Mathf.Pow(1f - 0.40f, secondarySkillMagazine.EpicCount) *
                                                      Mathf.Pow(1f - 0.60f, secondarySkillMagazine.LegendaryCount));

            if (RollUtil.CheckRoll(freeRestockChanceNormalized * 100f, body.master, false))
            {
                restockSkill(skill);

                if (_restockEffectIndex != EffectIndex.Invalid)
                {
                    EffectManager.SpawnEffect(_restockEffectIndex, new EffectData
                    {
                        origin = body.corePosition
                    }, true);
                }

                int skillSlotCount = body.skillLocator.skillSlotCount;
                for (int i = 0; i < skillSlotCount; i++)
                {
                    GenericSkill otherSkill = body.skillLocator.GetSkillAtIndex(i);
                    if (otherSkill && !ReferenceEquals(otherSkill, skill) &&
                        Array.BinarySearch(_otherSkillIndicesToRestock, otherSkill.skillDef.skillIndex) >= 0)
                    {
                        restockSkill(otherSkill);
                    }
                }
            }
        }

        private void restockSkill(GenericSkill skill)
        {
            skill.AddStocksSimulated(1);
        }
    }
}
