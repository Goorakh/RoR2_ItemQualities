using HG;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using R2API;
using RoR2;
using RoR2.Projectile;
using RoR2BepInExPack.GameAssetPathsBetter;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ItemQualities.Equipments
{
    internal static class VendingMachine
    {
        private static readonly GameObject[] _qualityVendingMachineProjectilePrefabs = new GameObject[(int)QualityTier.Count];

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            AsyncOperationHandle<GameObject> vendingMachineProjectileLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_DLC1_VendingMachine.VendingMachineProjectile_prefab);
            vendingMachineProjectileLoad.OnSuccess(vendingMachineProjectilePrefab =>
            {
                for (QualityTier qualityTier = 0; qualityTier < QualityTier.Count; qualityTier++)
                {
                    GameObject qualityVendingMachineProjectilePrefab = vendingMachineProjectilePrefab.InstantiateClone(vendingMachineProjectilePrefab.name + qualityTier);

                    if (qualityVendingMachineProjectilePrefab.TryGetComponent(out ProjectileInstantiateDeployable projectileInstantiateDeployable))
                    {
                        projectileInstantiateDeployable.prefab = projectileInstantiateDeployable.prefab.InstantiateClone(projectileInstantiateDeployable.prefab.name + qualityTier);

                        if (projectileInstantiateDeployable.prefab.TryGetComponent(out VendingMachineBehavior vendingMachineBehavior))
                        {
                            vendingMachineBehavior.maxPurchases += qualityTier switch
                            {
                                QualityTier.Uncommon => 4,
                                QualityTier.Rare => 8,
                                QualityTier.Epic => 12,
                                QualityTier.Legendary => 16,
                                _ => throw new NotImplementedException($"Quality tier {qualityTier} is not implemented")
                            };
                        }

                        InteractOnTimer interactOnTimer = projectileInstantiateDeployable.prefab.EnsureComponent<InteractOnTimer>();
                        interactOnTimer.InteractInterval = qualityTier switch
                        {
                            QualityTier.Uncommon => 15f,
                            QualityTier.Rare => 8f,
                            QualityTier.Epic => 4f,
                            QualityTier.Legendary => 1f,
                            _ => throw new NotImplementedException($"Quality tier {qualityTier} is not implemented")
                        };

                        args.ContentPack.networkedObjectPrefabs.Add(projectileInstantiateDeployable.prefab);
                    }
                    else
                    {
                        Log.Error($"{qualityVendingMachineProjectilePrefab.name} is missing ProjectileInstantiateDeployable component");
                    }

                    args.ContentPack.projectilePrefabs.Add(qualityVendingMachineProjectilePrefab);

                    _qualityVendingMachineProjectilePrefabs[(int)qualityTier] = qualityVendingMachineProjectilePrefab;
                }
            });

            return vendingMachineProjectileLoad.AsProgressCoroutine(args.ProgressReceiver);
        }

        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.EquipmentSlot.FireVendingMachine += EquipmentSlot_FireVendingMachine;
            On.RoR2.Items.RandomDebuffOnInteractBehaviour.RollChanceForDebuff += RandomDebuffOnInteractBehaviour_RollChanceForDebuff;
        }

        private static void RandomDebuffOnInteractBehaviour_RollChanceForDebuff(On.RoR2.Items.RandomDebuffOnInteractBehaviour.orig_RollChanceForDebuff orig, RoR2.Items.RandomDebuffOnInteractBehaviour self, Interactor interactor, IInteractable interactable, GameObject interactableObject)
        {
            if (interactableObject && interactableObject.TryGetComponent(out InteractOnTimer interactOnTimer) && interactOnTimer.IsPerformingAutomaticInteraction)
            {
                return;
            }

            orig(self, interactor, interactable, interactableObject);
        }

        private static void EquipmentSlot_FireVendingMachine(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchLdstr("Prefabs/Projectiles/VendingMachineProjectile"),
                               x => x.MatchCallOrCallvirt(typeof(LegacyResourcesAPI), nameof(LegacyResourcesAPI.Load))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<GameObject, EquipmentSlot, GameObject>>(getProjectilePrefab);

            static GameObject getProjectilePrefab(GameObject projectilePrefab, EquipmentSlot equipmentSlot)
            {
                QualityTier qualityTier = equipmentSlot.GetCurrentEquipmentActionQualityTier();

                GameObject qualityProjectilePrefab = ArrayUtils.GetSafe(_qualityVendingMachineProjectilePrefabs, (int)qualityTier);
                if (qualityProjectilePrefab)
                {
                    projectilePrefab = qualityProjectilePrefab;
                }

                return projectilePrefab;
            }
        }
    }
}
