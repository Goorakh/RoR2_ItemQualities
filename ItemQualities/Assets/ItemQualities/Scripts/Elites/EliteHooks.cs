using ItemQualities.Utilities.Extensions;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using R2API;
using RoR2;
using System;

namespace ItemQualities.Elites
{
    internal static class EliteHooks
    {
        [SystemInitializer]
        internal static void Init()
        {
            RecalculateStatsAPI.GetStatCoefficients += getStatCoefficients;

            SpawnCard.onSpawnedServerGlobal += onSpawnedServerGlobal;

            IL.RoR2.Util.GetBestBodyName += Util_GetBestBodyName;
            IL.RoR2.GlobalEventManager.OnCharacterDeath += GlobalEventManager_OnCharacterDeath;

            On.RoR2.EliteCatalog.GetEliteDefFromEquipmentIndex += EliteCatalog_GetEliteDefFromEquipmentIndex;
        }

        private static void getStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            if (!sender.inventory)
            {
                return;
            }

            EquipmentState currentEquipment = sender.inventory.GetEquipment(sender.inventory.activeEquipmentLocation);
            EquipmentIndex currentEquipmentIndex = currentEquipment.equipmentIndex;
            EliteDef currentEliteDef = EliteCatalog.GetEliteDefFromEquipmentIndex(currentEquipmentIndex);
            if (currentEliteDef != null)
            {
                QualityTier heldEliteAspectQualityTier = QualityCatalog.GetQualityTier(currentEquipmentIndex);
                if (heldEliteAspectQualityTier != QualityTier.None)
                {
                    args.moveSpeedMultAdd += 0.2f;
                }
            }
        }

        private static void onSpawnedServerGlobal(SpawnCard.SpawnResult spawnResult)
        {
            if (!spawnResult.success)
            {
                return;
            }

            if (spawnResult.spawnedInstance.TryGetComponent(out CharacterMaster master))
            {
                // Wait for master to be setup to possibly receive elite equip
                RoR2Application.onNextUpdate += () =>
                {
                    if (!master || !master.inventory)
                    {
                        return;
                    }

                    // A minion should keep inherited quality from owner, if inventory is copied
                    if (master.minionOwnership.ownerMaster)
                    {
                        return;
                    }

                    float eliteQualityChance = Configs.General.EliteQualityChance.Value / 100f;

                    Xoroshiro128Plus rng = spawnResult.spawnRequest != null ? spawnResult.spawnRequest.rng : Run.instance.stageRng;

                    PickupRollInfo equipmentRollInfo = new PickupRollInfo(master);

                    byte slotCount = master.inventory.equipmentSlotCount;
                    byte setCount = master.inventory.equipmentSetCount;
                    for (uint slot = 0; slot < slotCount; slot++)
                    {
                        for (uint set = 0; set < setCount; set++)
                        {
                            EquipmentLocation equipmentLocation = new EquipmentLocation { slot = slot, set = set };
                            EquipmentState currentEquipment = master.inventory.GetEquipment(equipmentLocation);
                            EquipmentIndex currentEquipmentIndex = currentEquipment.equipmentIndex;
                            QualityTier currentEquipmentQualityTier = QualityCatalog.GetQualityTier(currentEquipmentIndex);
                            if (currentEquipmentIndex != EquipmentIndex.None && currentEquipmentQualityTier == QualityTier.None)
                            {
                                EliteDef currentEliteDef = EliteCatalog.GetEliteDefFromEquipmentIndex(currentEquipmentIndex);
                                if (currentEliteDef != null)
                                {
                                    PickupIndex qualityEquipmentPickupIndex = DropTableQualityHandler.RollQuality(PickupCatalog.FindPickupIndex(currentEquipmentIndex), rng, eliteQualityChance, equipmentRollInfo);
                                    PickupDef qualityEquipmentPickup = PickupCatalog.GetPickupDef(qualityEquipmentPickupIndex);

                                    EquipmentIndex qualityEquipmentIndex = qualityEquipmentPickup != null ? qualityEquipmentPickup.equipmentIndex : EquipmentIndex.None;
                                    if (qualityEquipmentIndex != EquipmentIndex.None && qualityEquipmentIndex != currentEquipmentIndex)
                                    {
                                        QualityTier newEquipmentQualityTier = QualityCatalog.GetQualityTier(qualityEquipmentIndex);

                                        master.inventory.SetEquipmentIndex(qualityEquipmentIndex, equipmentLocation);

                                        int boostHpCount = 0;
                                        int healthThresholdCount = 0;
                                        switch (newEquipmentQualityTier)
                                        {
                                            case QualityTier.Uncommon:
                                                boostHpCount = 30;
                                                healthThresholdCount = 3;
                                                break;
                                            case QualityTier.Rare:
                                                boostHpCount = 40;
                                                healthThresholdCount = 5;
                                                break;
                                            case QualityTier.Epic:
                                                boostHpCount = 50;
                                                healthThresholdCount = 8;
                                                break;
                                            case QualityTier.Legendary:
                                                boostHpCount = 60;
                                                healthThresholdCount = 10;
                                                break;
                                        }

                                        master.inventory.GiveItemPermanent(RoR2Content.Items.BoostDamage, 5);
                                        master.inventory.GiveItemPermanent(RoR2Content.Items.BoostHp, boostHpCount);

                                        master.inventory.GiveItemPermanent(ItemQualitiesContent.Items.DamageHealthThreshold, healthThresholdCount);
                                    }
                                }
                            }
                        }
                    }
                };
            }
        }

        private static void Util_GetBestBodyName(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            patchHasEliteBuffCheck(c);
        }

        private static void GlobalEventManager_OnCharacterDeath(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (c.TryGotoNext(MoveType.After,
                              x => x.MatchLdsfld(typeof(RoR2Content.Items), nameof(RoR2Content.Items.HeadHunter))))
            {
                patchHasEliteBuffCheck(c);
            }
            else
            {
                Log.PatchError(il, "Failed to find HeadHunter patch location");
            }
        }

        private static void patchHasEliteBuffCheck(ILCursor c)
        {
            /*
             *  // if (characterBody.HasBuff(buffIndex))
             *  IL_0061: ldloc.0
             *  IL_0062: ldloc.s   V_6
             *  IL_0064: callvirt  instance bool RoR2.CharacterBody::HasBuff(valuetype RoR2.BuffIndex)
             *  IL_0069: brfalse.s IL_008C
             */

            VariableDefinition bodyVar = null;
            VariableDefinition buffIndexVar = null;
            ILLabel doesNotHaveBuffLabel = null;
            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdloc<CharacterBody>(c.Context, out bodyVar),
                               x => x.MatchLdloc<BuffIndex>(c.Context, out buffIndexVar),
                               x => x.MatchCallOrCallvirt<CharacterBody>(nameof(CharacterBody.HasBuff)))
                || !c.TryGotoNext(MoveType.After,
                                  x => x.MatchBrfalse(out doesNotHaveBuffLabel)))
            {
                Log.PatchError(c.Context, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Ldloc, bodyVar);
            c.Emit(OpCodes.Ldloc, buffIndexVar);
            c.EmitDelegate<Func<CharacterBody, BuffIndex, bool>>(CharacterBodyExtensions.HasBuffRaw);
            c.Emit(OpCodes.Brfalse, doesNotHaveBuffLabel);
        }

        private static EliteDef EliteCatalog_GetEliteDefFromEquipmentIndex(On.RoR2.EliteCatalog.orig_GetEliteDefFromEquipmentIndex orig, EquipmentIndex equipmentIndex)
        {
            return orig(QualityCatalog.GetEquipmentIndexOfQuality(equipmentIndex, QualityTier.None));
        }
    }
}
