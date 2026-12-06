using HG;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using RoR2;
using RoR2.Projectile;
using RoR2BepInExPack.GameAssetPathsBetter;
using System.Collections.Generic;
using UnityEngine;

namespace ItemQualities.Elites
{
    internal static class Lightning
    {
        [SystemInitializer]
        private static void Init()
        {
            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_Base_EliteLightning.LightningStake_prefab).OnSuccess(lightningStakePrefab =>
            {
                lightningStakePrefab.AddComponent<LightningStakeQualityController>();
            });
        }

        private sealed class LightningStakeQualityController : MonoBehaviour
        {
            private ProjectileController _projectileController;
            private ProjectileExplosion _projectileExplosion;

            private float _armorDisableDuration;

            private void Awake()
            {
                _projectileController = GetComponent<ProjectileController>();
                _projectileExplosion = GetComponent<ProjectileExplosion>();
            }

            private void Start()
            {
                if (_projectileExplosion &&
                    _projectileController &&
                    _projectileController.owner &&
                    _projectileController.owner.TryGetComponent(out CharacterBody ownerBody))
                {
                    EquipmentState currentEquipment = ownerBody.inventory.GetEquipment(ownerBody.inventory.activeEquipmentLocation);
                    EquipmentIndex currentEquipmentIndex = currentEquipment.equipmentIndex;
                    EquipmentQualityGroupIndex currentEquipmentGroupIndex = QualityCatalog.FindEquipmentQualityGroupIndex(currentEquipmentIndex);
                    QualityTier currentEquipmentQualityTier = QualityCatalog.GetQualityTier(currentEquipmentIndex);
                    if (currentEquipmentGroupIndex == ItemQualitiesContent.EquipmentQualityGroups.EliteLightningEquipment.GroupIndex && currentEquipmentQualityTier != QualityTier.None)
                    {
                        switch (currentEquipmentQualityTier)
                        {
                            case QualityTier.Uncommon:
                                _armorDisableDuration = 5f;
                                break;
                            case QualityTier.Rare:
                                _armorDisableDuration = 10f;
                                break;
                            case QualityTier.Epic:
                                _armorDisableDuration = 20f;
                                break;
                            case QualityTier.Legendary:
                                _armorDisableDuration = 30f;
                                break;
                        }

                        _projectileExplosion.OnModifyBlastAttack += preBlastAttackFire;
                    }
                }
            }

            private void preBlastAttackFire(BlastAttack blastAttack)
            {
                BlastAttack.Result blastAttackResult = blastAttack.FireNoDamage();

                using var _ = ListPool<HealthComponent>.RentCollection(out List<HealthComponent> processedHealthComponents);

                for (int i = 0; i < blastAttackResult.hitCount; i++)
                {
                    ref readonly BlastAttack.HitPoint hitPoint = ref blastAttackResult.hitPoints[i];
                    HurtBox hurtBox = hitPoint.hurtBox;

                    if (hurtBox &&
                        hurtBox.healthComponent &&
                        hurtBox.healthComponent.body &&
                        hurtBox.healthComponent.alive &&
                        !processedHealthComponents.Contains(hurtBox.healthComponent))
                    {
                        hurtBox.healthComponent.body.AddTimedBuff(ItemQualitiesContent.Buffs.EliteLightningArmorDisabled, _armorDisableDuration);
                        processedHealthComponents.Add(hurtBox.healthComponent);
                    }
                }
            }
        }
    }
}
