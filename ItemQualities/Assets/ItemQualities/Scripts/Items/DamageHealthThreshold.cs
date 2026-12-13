using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using System;
using UnityEngine;

namespace ItemQualities.Items
{
    internal static class DamageHealthThreshold
    {
        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.HealthComponent.TakeDamageProcess += HealthComponent_TakeDamageProcess;
        }

        private static void HealthComponent_TakeDamageProcess(ILContext il)
        {
            ILCursor c = new ILCursor(il);
            c.Index = -1;

            if (!c.TryGotoPrev(MoveType.After,
                               x => x.MatchLdfld<DamageMacroData>(nameof(DamageMacroData.damageCalculation))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<float, HealthComponent, float>>(tryLimitDamageAmount);
            static float tryLimitDamageAmount(float damage, HealthComponent victim)
            {
                int thresholdCount = victim.body.inventory ? victim.body.inventory.GetItemCountEffective(ItemQualitiesContent.Items.DamageHealthThreshold) : 0;
                int consumedThresholds = victim.body.GetBuffCount(ItemQualitiesContent.Buffs.DamageHealthThresholdConsumed);
                if (thresholdCount > 0)
                {
                    float healthFractionThresholdInterval = 1f / (thresholdCount + 1);

                    int remainingThresholdCount = Mathf.Min((int)(victim.combinedHealthFraction / healthFractionThresholdInterval), thresholdCount - consumedThresholds);
                    if (remainingThresholdCount > 0)
                    {
                        float nextThresholdCombinedHealthFraction = healthFractionThresholdInterval * remainingThresholdCount;
                        float damageFractionUntilNextThreshold = victim.combinedHealthFraction - nextThresholdCombinedHealthFraction;
                        float damageUntilNextThreshold = damageFractionUntilNextThreshold * victim.fullCombinedHealth;
                        if (damage > damageUntilNextThreshold)
                        {
                            damage = damageUntilNextThreshold;

                            victim.body.AddBuff(ItemQualitiesContent.Buffs.DamageHealthThresholdConsumed);

                            // Prevent instant follow-up damage such as band procs from effectively bypassing the health threshold
                            victim.body.AddTimedBuff(RoR2Content.Buffs.HiddenInvincibility, 0.2f);

                            victim.adaptiveArmorValue = Mathf.Min(victim.adaptiveArmorValue + 200f, 400f);
                        }
                    }
                }

                return damage;
            }
        }
    }
}
