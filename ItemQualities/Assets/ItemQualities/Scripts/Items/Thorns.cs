using HG;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using RoR2.Orbs;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ItemQualities.Items
{
    internal static class Thorns
    {
        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.HealthComponent.TakeDamageProcess += HealthComponent_TakeDamageProcess;
        }

        private static void HealthComponent_TakeDamageProcess(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            VariableDefinition damageReportVar = null;
            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchNewobj<DamageReport>(),
                               x => x.MatchStloc(typeof(DamageReport), il, out damageReportVar),
                               x => x.MatchLdfld<HealthComponent.ItemCounts>(nameof(HealthComponent.ItemCounts.thorns)),
                               x => x.MatchStfld<LightningOrb>(nameof(LightningOrb.damageValue))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[3].Next, MoveType.AfterLabel);

            c.Emit(OpCodes.Ldloc, damageReportVar);
            c.EmitDelegate<Func<float, DamageReport, float>>(getThornsDamage);

            static float getThornsDamage(float thornsDamage, DamageReport damageReport)
            {
                return thornsDamage + getBonusThornsDamage(damageReport.victimBody, Mathf.Max(damageReport.damageDealt, damageReport.damageInfo.damage));
            }
        }

        public static float getBonusThornsDamage(CharacterBody victimBody, float damageDealt)
        {
            Inventory victimInventory = victimBody ? victimBody.inventory : null;
            if (victimInventory)
            {
                ItemQualityCounts thorns = victimInventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.Thorns);
                if (thorns.TotalQualityCount > 0)
                {
                    float returnDamageCoefficient = (1f * thorns.UncommonCount) +
                                                    (2f * thorns.RareCount) +
                                                    (3f * thorns.EpicCount) +
                                                    (5f * thorns.LegendaryCount);

                    return returnDamageCoefficient * damageDealt;
                }
            }

            return 0f;
        }
    }

    internal sealed class ThornsQualityItemBehavior : QualityItemBodyBehavior, IOnDamageRejectedServerReceiver
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.Thorns;

        private const float rejectedDamageCoefficient = 0.4f;

        protected override void OnEnable()
        {
            if (!ReferenceEquals(body?.healthComponent, null))
            {
                body.healthComponent.AddOnDamageRejectedServerReceiver(this);
            }
        }

        protected override void OnDisable()
        {
            if (!ReferenceEquals(body?.healthComponent, null))
            {
                body.healthComponent.RemoveOnDamageRejectedServerReceiver(this);
            }
        }

        public void OnDamageRejectedServer(DamageInfo damageInfo)
        {
            int totalStacks = stacks.TotalCount;

            if (DamageUtil.WasBlocked(body, damageInfo))
            {
                int maxTargets = 5 + (2 * (totalStacks - 1));
                if (totalStacks > 0 && !damageInfo.procChainMask.HasProc(ProcType.Thorns))
                {
                    bool isDoppelganger = body.inventory.GetItemCountEffective(RoR2Content.Items.InvadingDoppelganger) > 0;
                    float radius = 25f + (10f * (totalStacks - 1));
                    bool isCrit = body.RollCrit();
                    float damage = ((1.6f * body.damage) + Thorns.getBonusThornsDamage(body, damageInfo.damage)) * rejectedDamageCoefficient;
                    TeamIndex attackerTeam = body.teamComponent.teamIndex;

                    using var _0 = ListPool<HurtBox>.RentCollection(out List<HurtBox> targets);

                    SphereSearch targetSearch = new SphereSearch
                    {
                        origin = damageInfo.position,
                        radius = radius,
                        mask = LayerIndex.entityPrecise.mask,
                        queryTriggerInteraction = QueryTriggerInteraction.UseGlobal
                    };

                    targetSearch.RefreshCandidates()
                                .FilterCandidatesByHurtBoxTeam(TeamMask.GetEnemyTeams(attackerTeam))
                                .OrderCandidatesByDistance()
                                .FilterCandidatesByDistinctHurtBoxEntities()
                                .GetHurtBoxes(targets);

                    int targetCount = Mathf.Min(maxTargets, targets.Count);

                    for (int i = 0; i < targetCount; i++)
                    {
                        LightningOrb lightningOrb = new LightningOrb();
                        lightningOrb.attacker = body.gameObject;
                        lightningOrb.bouncedObjects = null;
                        lightningOrb.bouncesRemaining = 0;
                        lightningOrb.damageCoefficientPerBounce = 1f;
                        lightningOrb.damageColorIndex = DamageColorIndex.Item;
                        lightningOrb.damageValue = damage;
                        lightningOrb.isCrit = isCrit;
                        lightningOrb.lightningType = LightningOrb.LightningType.RazorWire;
                        lightningOrb.origin = damageInfo.position;
                        lightningOrb.procChainMask = default(ProcChainMask);
                        lightningOrb.procChainMask.AddProc(ProcType.Thorns);
                        lightningOrb.procCoefficient = (isDoppelganger ? 0f : 0.5f);
                        lightningOrb.range = 0f;
                        lightningOrb.teamIndex = attackerTeam;
                        lightningOrb.target = targets[i];
                        OrbManager.instance.AddOrb(lightningOrb);
                    }
                }
            }
        }
    }
}
