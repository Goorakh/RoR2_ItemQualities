using R2API;
using RoR2;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ItemQualities.Buffs
{
    internal static class ArmorDisabled
    {
        [SystemInitializer]
        private static void Init()
        {
            RecalculateStatsAPI.GetStatCoefficients += getStatCoefficients;

            On.RoR2.HealthComponent.TakeDamageProcess += HealthComponent_TakeDamageProcess;
        }

        private static void getStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            if (sender.HasBuff(ItemQualitiesContent.Buffs.EliteLightningArmorDisabled))
            {
                args.armorTotalMult = 0f; // No armor
            }
        }

        private static void HealthComponent_TakeDamageProcess(On.RoR2.HealthComponent.orig_TakeDamageProcess orig, HealthComponent self, DamageInfo damageInfo)
        {
            if (self && self.body && self.body.HasBuff(ItemQualitiesContent.Buffs.EliteLightningArmorDisabled))
            {
                damageInfo.damageType |= DamageType.BypassBlock;

                // Don't disable i-frames
                if (!self.body.HasBuff(RoR2Content.Buffs.HiddenInvincibility))
                {
                    damageInfo.damageType |= DamageType.BypassArmor;
                }
            }

            orig(self, damageInfo);
        }
    }

    internal sealed class ArmorDisabledBuffBehavior : BaseBuffBodyBehavior
    {
        [BuffAssociation(BuffBehaviorUsageFlags.Server)]
        private static BuffDef GetBuff() => ItemQualitiesContent.Buffs.EliteLightningArmorDisabled;

        private static ItemIndex[] _disableItemIndices = Array.Empty<ItemIndex>();

        [SystemInitializer(typeof(QualityCatalog))]
        private static void Init()
        {
            HashSet<ItemIndex> disableItemIndices = new HashSet<ItemIndex>();

            static void addItemOrGroup(HashSet<ItemIndex> dest, ItemDef itemDef)
            {
                ItemIndex itemIndex = itemDef ? itemDef.itemIndex : ItemIndex.None;
                if (itemIndex == ItemIndex.None)
                {
                    return;
                }

                ItemQualityGroupIndex itemGroupIndex = QualityCatalog.FindItemQualityGroupIndex(itemIndex);
                if (itemGroupIndex != ItemQualityGroupIndex.Invalid)
                {
                    ItemQualityGroup itemGroup = QualityCatalog.GetItemQualityGroup(itemGroupIndex);
                    for (QualityTier qualityTier = QualityTier.None; qualityTier < QualityTier.Count; qualityTier++)
                    {
                        ItemIndex qualityItemIndex = itemGroup.GetItemIndex(qualityTier);
                        if (qualityItemIndex != ItemIndex.None)
                        {
                            dest.Add(qualityItemIndex);
                        }
                    }
                }
                else
                {
                    dest.Add(itemIndex);
                }
            }

            addItemOrGroup(disableItemIndices, DLC1Content.Items.OutOfCombatArmor);
            addItemOrGroup(disableItemIndices, DLC2Content.Items.DelayedDamage);
            addItemOrGroup(disableItemIndices, DLC1Content.Items.BearVoid);

            _disableItemIndices = disableItemIndices.ToArray();
            Array.Sort(_disableItemIndices);
        }

        protected override void OnEnable()
        {
            if (body.inventory)
            {
                // Disable all items that are purely armor or damage reduction related. Their functionality is already disabled while you have this buff, this is just for conveyance.
                foreach (ItemIndex itemIndex in _disableItemIndices)
                {
                    body.inventory.AddItemDisabler(itemIndex);
                }
            }
        }

        protected override void OnDisable()
        {
            if (body.inventory)
            {
                foreach (ItemIndex itemIndex in _disableItemIndices)
                {
                    body.inventory.RemoveItemDisabler(itemIndex);
                }
            }
        }
    }
}
