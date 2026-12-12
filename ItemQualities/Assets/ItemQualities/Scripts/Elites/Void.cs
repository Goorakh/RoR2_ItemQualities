using ItemQualities.Buffs;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;
using RoR2BepInExPack.GameAssetPathsBetter;
using System;
using UnityEngine;

namespace ItemQualities.Elites
{
    internal static class Void
    {
        [SystemInitializer]
        private static void Init()
        {
            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_DLC1_VoidChest.VoidChest_prefab).OnSuccess(voidChest =>
            {
                VoidChestQualityController voidChestQualityController = voidChest.AddComponent<VoidChestQualityController>();

                if (voidChest.ExpectComponent(out PurchaseInteraction purchaseInteraction))
                {
                    purchaseInteraction.onDetailedPurchaseServer.AddPersistentListener(voidChestQualityController.OnPurchaseServer);
                }
            });

            IL.RoR2.GlobalEventManager.OnCharacterDeath += GlobalEventManager_OnCharacterDeath;
            IL.EntityStates.VoidInfestor.Infest.FixedUpdate += Infest_FixedUpdate;
        }

        private static void setInfestorQuality(CharacterMaster infestorMaster, QualityTier qualityTier)
        {
            if (infestorMaster.inventory)
            {
                infestorMaster.inventory.GiveItemPermanent(ItemQualitiesContent.ItemQualityGroups.QualityTier.GetItemIndex(qualityTier));

                infestorMaster.inventory.GiveItemPermanent(RoR2Content.Items.BoostHp, qualityTier switch
                {
                    QualityTier.Uncommon => 60,
                    QualityTier.Rare => 80,
                    QualityTier.Epic => 100,
                    QualityTier.Legendary => 120,
                    _ => 0
                });

                infestorMaster.inventory.GiveItemPermanent(RoR2Content.Items.HealthDecay, qualityTier switch
                {
                    QualityTier.Uncommon => 20,
                    QualityTier.Rare => 30,
                    QualityTier.Epic => 50,
                    QualityTier.Legendary => 60,
                    _ => 0
                });
            }
        }

        private static void GlobalEventManager_OnCharacterDeath(ILContext il)
        {
            if (!il.Method.TryFindParameter<DamageReport>(out ParameterDefinition damageReportParameter))
            {
                Log.PatchError(il, "Failed to find DamageReport parameter");
                return;
            }

            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdsfld(typeof(DLC1Content.Buffs), nameof(DLC1Content.Buffs.EliteVoid))))
            {
                Log.PatchError(il, $"Failed to find EliteVoid death location");
                return;
            }

            VariableDefinition infestorMasterVar = null;
            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdloc<CharacterMaster>(il, out infestorMasterVar),
                               x => x.MatchCallOrCallvirt<CharacterMaster>(nameof(CharacterMaster.SpawnBodyHere))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg, damageReportParameter);
            c.Emit(OpCodes.Ldloc, infestorMasterVar);
            c.EmitDelegate<Action<DamageReport, CharacterMaster>>(setupInfestorQuality);

            static void setupInfestorQuality(DamageReport damageReport, CharacterMaster infestorMaster)
            {
                if (!damageReport.victimMaster || !damageReport.victimMaster.inventory)
                {
                    return;
                }

                if (!infestorMaster)
                {
                    return;
                }

                EquipmentState currentEquipment = damageReport.victimMaster.inventory.GetEquipment(damageReport.victimMaster.inventory.activeEquipmentLocation);
                EquipmentIndex currentEquipmentIndex = currentEquipment.equipmentIndex;
                EliteDef currentEliteDef = EliteCatalog.GetEliteDefFromEquipmentIndex(currentEquipmentIndex);
                if (currentEliteDef != null)
                {
                    QualityTier heldEliteAspectQualityTier = QualityCatalog.GetQualityTier(currentEquipmentIndex);
                    if (heldEliteAspectQualityTier != QualityTier.None)
                    {
                        setInfestorQuality(infestorMaster, heldEliteAspectQualityTier);
                    }
                }
            }
        }

        private static void Infest_FixedUpdate(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            int patchCount = 0;

            while (c.TryGotoNext(MoveType.After,
                                 x => x.MatchLdfld<EliteDef>(nameof(EliteDef.eliteEquipmentDef))))
            {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<EquipmentDef, EntityStates.VoidInfestor.Infest, EquipmentDef>>(getEliteEquipmentDef);

                static EquipmentDef getEliteEquipmentDef(EquipmentDef equipmentDef, EntityStates.VoidInfestor.Infest infestState)
                {
                    if (equipmentDef)
                    {
                        QualityTier infestorQualityTier = BodyQualityManager.GetBodyHeldQualityTier(infestState.characterBody);
                        if (infestorQualityTier != QualityTier.None)
                        {
                            EquipmentIndex equipmentIndex = equipmentDef.equipmentIndex;
                            EquipmentIndex qualityEquipmentIndex = QualityCatalog.GetEquipmentIndexOfQuality(equipmentIndex, infestorQualityTier);
                            if (qualityEquipmentIndex != equipmentIndex)
                            {
                                equipmentDef = EquipmentCatalog.GetEquipmentDef(qualityEquipmentIndex);
                                equipmentIndex = qualityEquipmentIndex;
                            }
                        }
                    }

                    return equipmentDef;
                }

                patchCount++;
            }

            if (patchCount == 0)
            {
                Log.PatchError(il, "Failed to find patch location");
            }
            else
            {
                Log.Debug($"Found {patchCount} patch location(s)");
            }
        }

        internal sealed class VoidChestQualityController : MonoBehaviour
        {
            private ChestBehavior _chestBehavior;
            private CombatSquad _infestorCombatSquad;

            private QualityTier _currentActivationQualityTier = QualityTier.None;

            private void Awake()
            {
                _chestBehavior = GetComponent<ChestBehavior>();
                _infestorCombatSquad = GetComponent<CombatSquad>();

                _infestorCombatSquad.onMemberAddedServer += onInfestorAddedServer;
            }

            private void onInfestorAddedServer(CharacterMaster master)
            {
                if (_currentActivationQualityTier != QualityTier.None && master)
                {
                    setInfestorQuality(master, _currentActivationQualityTier);
                }
            }

            public void OnPurchaseServer(CostTypeDef.PayCostContext context, CostTypeDef.PayCostResults results)
            {
                _currentActivationQualityTier = QualityCatalog.GetQualityTier(_chestBehavior.currentPickup.pickupIndex);
            }
        }
    }

    public sealed class AffixVoidQualityBehavior : QualityBuffBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [BuffGroupAssociation(QualityBuffBehaviorUsageFlags.Server)]
        private static BuffQualityGroup GetBuffGroup() => ItemQualitiesContent.BuffQualityGroups.EliteVoid;

        private GameObject attachmentInstance;
        private TeamFilter attachmentTeamFilter;
        private SphereZone attachmentSphereZone;

        protected override void OnEnable()
        {
            attachmentInstance = Instantiate(ItemQualitiesContent.NetworkedPrefabs.EliteVoidQualityAttachment);
            attachmentInstance.GetComponent<NetworkedBodyAttachment>().AttachToGameObjectAndSpawn(body.gameObject);

            attachmentSphereZone = attachmentInstance.GetComponent<SphereZone>();

            attachmentTeamFilter = attachmentInstance.GetComponent<TeamFilter>();
            attachmentTeamFilter.teamIndex = body.teamComponent.teamIndex;

            TeamComponent.onJoinTeamGlobal += onJoinTeamGlobal;
        }

        protected override void OnDisable()
        {
            Destroy(attachmentInstance);
            attachmentInstance = null;
            attachmentSphereZone = null;
            attachmentTeamFilter = null;

            TeamComponent.onJoinTeamGlobal -= onJoinTeamGlobal;
        }

        public void FixedUpdate(float delta)
        {
            syncStatsToAttachment();
        }

        private void onJoinTeamGlobal(TeamComponent teamComponent, TeamIndex newTeam)
        {
            if (ReferenceEquals(teamComponent, body.teamComponent))
            {
                attachmentTeamFilter.teamIndex = newTeam;
            }
        }

        private void syncStatsToAttachment()
        {
            float radius = 0f;
            switch (stacks.HighestQuality)
            {
                case QualityTier.Uncommon:
                    radius = 20f;
                    break;
                case QualityTier.Rare:
                    radius = 30f;
                    break;
                case QualityTier.Epic:
                    radius = 40f;
                    break;
                case QualityTier.Legendary:
                    radius = 50f;
                    break;
            }

            updateFogZoneRadius(body.radius + radius);
        }

        private void updateFogZoneRadius(float radius)
        {
            if (Mathf.Approximately(radius, attachmentSphereZone.radius))
            {
                return;
            }

            attachmentSphereZone.Networkradius = radius;
        }
    }
}
