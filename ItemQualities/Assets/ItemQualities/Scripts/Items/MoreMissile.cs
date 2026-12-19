using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using Mono.Cecil;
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

namespace ItemQualities.Items
{
    internal static class MoreMissile
    {
        [SystemInitializer]
        private static void Init()
        {
            IL.RoR2.MissileUtils.FireMissile_FireProjectileInfo += MissileUtils_FireMissile;
            IL.RoR2.GlobalEventManager.ProcessHitEnemy += GlobalEventManager_ProcessHitEnemy;
        }

        public static int RollAdditionalMissileCount(CharacterBody attackerBody, bool sureProc)
        {
            if (!attackerBody || !attackerBody.inventory)
                return 0;

            ItemQualityCounts moreMissile = attackerBody.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.MoreMissile);
            if (moreMissile.TotalQualityCount <= 0)
                return 0;

            float moreMissileChance = (50f * moreMissile.UncommonCount) +
                                      (100f * moreMissile.RareCount) +
                                      (150f * moreMissile.EpicCount) +
                                      (250f * moreMissile.LegendaryCount);

            return RollUtil.GetOverflowRoll(moreMissileChance, attackerBody.master, sureProc);
        }

        private static void MissileUtils_FireMissile(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.Before,
                               x => x.MatchCallOrCallvirt<ProjectileManager>(nameof(ProjectileManager.FireProjectile))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.EmitDelegate<Func<FireProjectileInfo, FireProjectileInfo>>(tryFireExtraMissiles);

            // The two extra missiles that ICBM already spawns will still be fired, and we fill in the gap between them with our additional missiles
            // If the additional missile count is odd (such that the entire gap between the bonus missiles will be an even number when adding the base missile projectile), we offset the base missile rotation to fit, and return it to the original FireProjectile call
            static FireProjectileInfo tryFireExtraMissiles(FireProjectileInfo missileProjectileInfo)
            {
                CharacterBody attackerBody = missileProjectileInfo.owner ? missileProjectileInfo.owner.GetComponent<CharacterBody>() : null;
                Inventory attackerInventory = attackerBody ? attackerBody.inventory : null;

                int additionalMissileCount = RollAdditionalMissileCount(attackerBody, missileProjectileInfo.procChainMask.HasProc(ProcType.SureProc));
                if (additionalMissileCount > 0)
                {
                    Vector3 initialDirection = missileProjectileInfo.rotation * Vector3.forward;

                    Vector3 missileRotationAxis = attackerBody.inputBank ? attackerBody.inputBank.aimDirection : attackerBody.transform.forward;

                    // The number of missiles that will be spawned in between the two vanilla ICBM missiles, including the original projectile that is being duplicated
                    int middleMissileCount = additionalMissileCount + 1;

                    // The total number of missiles that will be spawned
                    int totalMissileCount = middleMissileCount + 2;
                    for (int i = 0; i < middleMissileCount; i++)
                    {
                        float missileAngle = Util.Remap(i + 1, 0, totalMissileCount - 1, -45f, 45f);
                        missileProjectileInfo.rotation = Util.QuaternionSafeLookRotation(Quaternion.AngleAxis(missileAngle, missileRotationAxis) * initialDirection);

                        // Last missile is the one vanilla code will spawn, so just set the rotation and pass it on
                        if (i < additionalMissileCount)
                        {
                            ProjectileManager.instance.FireProjectile(missileProjectileInfo);
                        }
                    }
                }

                return missileProjectileInfo;
            }
        }

        private static void GlobalEventManager_ProcessHitEnemy(ILContext il)
        {
            if (!il.Method.TryFindParameter<DamageInfo>(out ParameterDefinition damageInfoParameter))
            {
                Log.PatchError(il, "Failed to find DamageInfo parameter");
                return;
            }

            ILCursor c = new ILCursor(il);

            if (!c.TryFindNext(out ILCursor[] foundCursors,
                               x => x.MatchLdsfld(typeof(DLC1Content.Items), nameof(DLC1Content.Items.MissileVoid)),
                               x => x.MatchLdsfld(typeof(DLC1Content.Items), nameof(DLC1Content.Items.MoreMissile)),
                               x => x.MatchLdcI4(3)))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            c.Goto(foundCursors[2].Next, MoveType.After); // ldc.i4 3

            c.Emit(OpCodes.Ldarg, damageInfoParameter);
            c.EmitDelegate<Func<int, DamageInfo, int>>(getMoreMissileCount);

            static int getMoreMissileCount(int missileCount, DamageInfo damageInfo)
            {
                if (damageInfo?.attacker && damageInfo.attacker.TryGetComponent(out CharacterBody attackerBody))
                {
                    missileCount += RollAdditionalMissileCount(attackerBody, damageInfo.procChainMask.HasProc(ProcType.SureProc));
                }

                return missileCount;
            }
        }
    }

    public sealed class MoreMissileQualityItemBehavior : QualityItemBodyBehavior
    {
        private static GameObject _missileProjectilePrefab;

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            AsyncOperationHandle<GameObject> missileProjectileLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_Base_Drones.MicroMissileProjectile_prefab);
            missileProjectileLoad.OnSuccess(missileProjectilePrefab =>
            {
                _missileProjectilePrefab = missileProjectilePrefab.InstantiateClone("QualityMoreMissileProjectile");

                if (_missileProjectilePrefab.ExpectComponent(out ProjectileController projectileController))
                {
                    projectileController.procCoefficient = 0f;
                }

                if (_missileProjectilePrefab.ExpectComponent(out MissileController missileController))
                {
                    missileController.maxVelocity = 25f;
                }

                args.ContentPack.projectilePrefabs.Add(_missileProjectilePrefab);
            });

            return missileProjectileLoad.AsProgressCoroutine(args.ProgressReceiver);
        }

        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Authority)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.MoreMissile;

        protected override void OnEnable()
        {
            BodyHooks.onBodySkillCooldownAuthority += onBodySkillCooldownAuthority;
        }

        protected override void OnDisable()
        {
            BodyHooks.onBodySkillCooldownAuthority -= onBodySkillCooldownAuthority;
        }

        private void onBodySkillCooldownAuthority(CharacterBody body, GenericSkill skill, int restocks)
        {
            if (!ReferenceEquals(body, base.body))
            {
                return;
            }

            if (skill.baseRechargeInterval >= 5f && skill.rechargeStock > 0)
            {
                float damageCoefficient = stacks.HighestQuality switch
                {
                    QualityTier.Uncommon => 0.5f,
                    QualityTier.Rare => 1.0f,
                    QualityTier.Epic => 1.5f,
                    QualityTier.Legendary => 2.0f,
                    _ => 0f
                };

                float damage = body.damage * damageCoefficient;

                MissileUtils.FireMissile(body.corePosition, body, new ProcChainMask(), null, damage, body.RollCrit(), _missileProjectilePrefab, DamageColorIndex.Item, false);
            }
        }
    }
}
