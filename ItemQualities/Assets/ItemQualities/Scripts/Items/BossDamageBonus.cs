using ItemQualities.Utilities.Extensions;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using System;

namespace ItemQualities.Items
{
    internal static class BossDamageBonus
    {
        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.HealthComponent.TakeDamageProcess += HealthComponent_TakeDamageProcess;
            GlobalEventManager.onDeathProcServer += onCharacterDeathGlobal;
        }

        private static void onCharacterDeathGlobal(DamageReport report)
        {
            if (report.victimBody && report.victimBody.HasBuff(ItemQualitiesContent.Buffs.MiniBossMarker))
            {
                if (report.attackerBody)
                {
                    applyTicks(report.attackerMaster);
                }

                if (report.attackerOwnerMaster)
                {
                    applyTicks(report.attackerOwnerMaster);
                }
            }
        }

        private static void applyTicks(CharacterMaster attackerMaster)
        {
            ItemQualityCounts bossDamageBonus = attackerMaster.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.BossDamageBonus);

            int maxHitlistBonus = bossDamageBonus.HighestQuality switch
            {
                QualityTier.Uncommon => 15,
                QualityTier.Rare => 25,
                QualityTier.Epic => 35,
                QualityTier.Legendary => 45,
                _ => 0,
            };

            ItemQualityCounts bossDamageBonusStackCounts = bossDamageBonus;
            bossDamageBonusStackCounts[bossDamageBonusStackCounts.HighestQuality]--;

            maxHitlistBonus += (5 * bossDamageBonusStackCounts.UncommonCount) +
                               (10 * bossDamageBonusStackCounts.RareCount) +
                               (15 * bossDamageBonusStackCounts.EpicCount) +
                               (20 * bossDamageBonusStackCounts.LegendaryCount);

            if (!attackerMaster.TryGetComponentCached(out CharacterMasterExtraStatsTracker masterExtraStats))
                return;

            if (masterExtraStats.BossDamageBonusTicks < maxHitlistBonus)
            {
                masterExtraStats.BossDamageBonusTicks++;
            }
        }

        private static void HealthComponent_TakeDamageProcess(ILContext il)
        {
            if (!il.Method.TryFindParameter<DamageInfo>(out ParameterDefinition damageInfoParameter))
            {
                Log.PatchError(il, "Failed to find DamageInfo parameter");
                return;
            }

            ILCursor c = new ILCursor(il);

            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdsfld(typeof(RoR2Content.Items), nameof(RoR2Content.Items.BossDamageBonus)),
                               x => x.MatchLdcR4(0.2f),
                               x => x.MatchMul()))
            {
                Log.PatchError(il, "Failed to find damage patch location");
                return;
            }

            c.Goto(foundCursors[0].Next, MoveType.Before); // ldsfld RoR2Content.Items.BossDamageBonus
            if (!c.TryGotoPrev(MoveType.After,
                               x => x.MatchCallOrCallvirt<CharacterBody>("get_" + nameof(CharacterBody.isBoss))))
            {
                Log.PatchError(il, "Failed to find isBoss patch location");
                return;
            }

            VariableDefinition isMiniBossVar = il.AddVariable<bool>();

            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldarg, damageInfoParameter);
            c.EmitDelegate<Func<bool, HealthComponent, DamageInfo, bool>>(isMiniBoss);
            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Stloc, isMiniBossVar);
            c.Emit(OpCodes.Or);

            static bool isMiniBoss(bool isBoss, HealthComponent victim, DamageInfo damageInfo)
            {
                if (!victim || !victim.body)
                    return false;

                if (isBoss)
                    return true;

                CharacterBody attackerBody = damageInfo?.attacker ? damageInfo.attacker.GetComponent<CharacterBody>() : null;
                Inventory attackerInventory = attackerBody ? attackerBody.inventory : null;
                if (!attackerInventory)
                    return false;

                ItemQualityCounts bossDamageBonus = attackerInventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.BossDamageBonus);
                return bossDamageBonus.TotalQualityCount > 0 && victim.body.HasBuff(ItemQualitiesContent.Buffs.MiniBossMarker);
            }

            c.Goto(foundCursors[2].Next, MoveType.After); // mul

            c.Emit(OpCodes.Ldloc, isMiniBossVar);
            c.Emit(OpCodes.Ldarg, damageInfoParameter);
            c.EmitDelegate<Func<float, bool, DamageInfo, float>>(getBossDamageMultiplier);

            static float getBossDamageMultiplier(float damageMultiplier, bool isMiniBoss, DamageInfo damageInfo)
            {
                if (isMiniBoss)
                {
                    CharacterBody attackerBody = damageInfo?.attacker ? damageInfo.attacker.GetComponent<CharacterBody>() : null;
                    if (attackerBody && attackerBody.master && attackerBody.master.TryGetComponentCached(out CharacterMasterExtraStatsTracker masterExtraStats))
                    {
                        ItemQualityCounts bossDamageBonus = attackerBody.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.BossDamageBonus);

                        damageMultiplier += masterExtraStats.BossDamageBonusTicks * (
                                            (bossDamageBonus.UncommonCount * 0.01f) +
                                            (bossDamageBonus.EpicCount * 0.0125f) +
                                            (bossDamageBonus.RareCount * 0.015f) +
                                            (bossDamageBonus.LegendaryCount * 0.02f));
                    }
                }

                return damageMultiplier;
            }
        }
    }
}
