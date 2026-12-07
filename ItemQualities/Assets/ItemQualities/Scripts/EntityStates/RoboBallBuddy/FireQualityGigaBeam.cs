using HG;
using ItemQualities;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using R2API;
using RoR2;
using RoR2.Audio;
using RoR2BepInExPack.GameAssetPathsBetter;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace EntityStates.RoboBallBuddy
{
    public sealed class FireQualityGigaBeam : EntityStates.EngiTurret.EngiTurretWeapon.FireBeam, ISkillState
    {
        private static GameObject _impactEffectPrefab;

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            AsyncOperationHandle<GameObject> impactEffectLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_DLC3_SolusWing.OverheatBeamImpactEffect_prefab);
            impactEffectLoad.OnSuccess(impactEffectPrefab =>
            {
                _impactEffectPrefab = impactEffectPrefab.InstantiateClone("QualityGigaBeamImpact", false);
                _impactEffectPrefab.transform.localScale = Vector3.one * 4f;

                EffectComponent effectComponent = _impactEffectPrefab.GetComponent<EffectComponent>();

                // In order for SetObjectOutputVolume to work, the sound must be played on the object itself, EffectComponent and most builtin components use PointSoundManager, which creates a separate object that plays the sound
                _impactEffectPrefab.AddComponent<SimplePlaySoundOnEnable>().soundEventName = effectComponent.soundName;
                effectComponent.soundName = string.Empty;

                _impactEffectPrefab.AddComponent<SetObjectOutputVolume>().volume = 0.3f;

                args.ContentPack.effectDefs.Add(new EffectDef(_impactEffectPrefab));
            });

            return impactEffectLoad.AsProgressCoroutine(args.ProgressReceiver);
        }

        public static float muzzleDirectionBlendFactor;

        public static float minimumBeamDistanceCoefficient;

        public static LoopSoundDef beamLoopSound;

        public GenericSkill activatorSkillSlot { get; set; }

        private float _duration;
        private float _beamRadius;

        private LoopSoundManager.SoundLoopPtr _beamLoopSoundPtr;

        private Transform _laserMuzzle;

        public override InterruptPriority GetMinimumInterruptPriority()
        {
            return InterruptPriority.PrioritySkill;
        }

        public override void OnEnter()
        {
            hitEffectPrefab = _impactEffectPrefab;

            base.OnEnter();

            ItemQualityCounts roboBallBuddyItem = ItemQualityCounts.zero;
            if (characterBody && characterBody.inventory)
            {
                roboBallBuddyItem = characterBody.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.RoboBallBuddyItem);
            }

            _beamRadius = roboBallBuddyItem.HighestQuality switch
            {
                QualityTier.Uncommon => 1f,
                QualityTier.Rare => 3f,
                QualityTier.Epic => 8f,
                QualityTier.Legendary => 14f,
                _ => 1f,
            };

            _duration = (roboBallBuddyItem.UncommonCount * 4f) +
                        (roboBallBuddyItem.RareCount * 8f) +
                        (roboBallBuddyItem.EpicCount * 12f) +
                        (roboBallBuddyItem.LegendaryCount * 16f);

            damageCoefficient = (roboBallBuddyItem.UncommonCount * 3f) +
                                (roboBallBuddyItem.RareCount * 6f) +
                                (roboBallBuddyItem.EpicCount * 9f) +
                                (roboBallBuddyItem.LegendaryCount * 12f);

            if (beamLoopSound)
            {
                _beamLoopSoundPtr = LoopSoundManager.PlaySoundLoopLocal(gameObject, beamLoopSound);
            }

            if (isAuthority)
            {
                if (activatorSkillSlot)
                {
                    activatorSkillSlot.SetBlockedCooldownSkillState(true);
                }
            }

            if (laserVfxInstance)
            {
                laserVfxInstance.transform.localScale = Vector3.one * _beamRadius;
            }

            _laserMuzzle = FindModelChild(muzzleString);

            // Fire the initial bullet immediately instead of waiting for the initial tick of damage
            FireBullet(GetLaserRay(), muzzleString, Time.fixedTime);
        }

        public override void OnExit()
        {
            base.OnExit();

            if (isAuthority)
            {
                if (activatorSkillSlot)
                {
                    activatorSkillSlot.SetBlockedCooldownSkillState(false);
                }
            }

            if (_beamLoopSoundPtr.isValid)
            {
                LoopSoundManager.StopSoundLoopLocal(_beamLoopSoundPtr);
                _beamLoopSoundPtr = default;
            }
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();

            StartAimMode();
        }

        public override Ray GetLaserRay()
        {
            Ray ray = base.GetLaserRay();

            if (_laserMuzzle)
            {
                Ray muzzleRay = new Ray(_laserMuzzle.position, _laserMuzzle.forward);

                ray.origin = Vector3.Lerp(ray.origin, muzzleRay.origin, muzzleDirectionBlendFactor);
                ray.direction = Vector3.Slerp(ray.direction, muzzleRay.direction, muzzleDirectionBlendFactor);
            }

            return ray;
        }

        public override bool ShouldFireLaser()
        {
            return fixedAge < _duration;
        }

        public override void ModifyBullet(BulletAttack bulletAttack)
        {
            base.ModifyBullet(bulletAttack);

            List<HealthComponent> hitEntities = new List<HealthComponent>();

            bulletAttack.radius = _beamRadius;
            bulletAttack.damageType.damageSource = DamageSource.Secondary;

            BulletAttack.HitCallback origHitCallback = bulletAttack.hitCallback;
            bulletAttack.hitCallback = beamHitCallback;

            bool beamHitCallback(BulletAttack bulletAttack, ref BulletAttack.BulletHit hitInfo)
            {
                // Ensure the beam goes at least X distance without stopping so it's always visible and doesn't get stuck on terrain too much when it's larger
                bool canStop = hitInfo.distance >= bulletAttack.radius * minimumBeamDistanceCoefficient;
                bulletAttack.stopperMask = canStop ? LayerIndex.CommonMasks.bullet : 0;

                HealthComponent hitEntity = hitInfo.hitHurtBox ? hitInfo.hitHurtBox.healthComponent : null;
                if (hitEntity)
                {
                    ListUtils.AddIfUnique(hitEntities, hitEntity);
                }

                bool shouldContinue = origHitCallback(bulletAttack, ref hitInfo);

                if (!shouldContinue)
                {
                    // Fire an explosion spanning the beam's radius, avoids the bullet getting caught on terrain and stopping weirdly
                    BlastAttack blastAttack = new BlastAttack
                    {
                        attacker = bulletAttack.owner,
                        attackOriginPreference = AttackOriginPreference.Attacker,
                        baseDamage = bulletAttack.damage,
                        bonusForce = bulletAttack.force * bulletAttack.aimVector,
                        crit = bulletAttack.isCrit,
                        damageColorIndex = bulletAttack.damageColorIndex,
                        damageType = bulletAttack.damageType,
                        falloffModel = BlastAttack.FalloffModel.None,
                        losType = BlastAttack.LoSType.None,
                        physForceFlags = bulletAttack.physForceFlags,
                        position = hitInfo.point,
                        procChainMask = bulletAttack.procChainMask,
                        procCoefficient = bulletAttack.procCoefficient,
                        radius = bulletAttack.radius,
                        teamIndex = characterBody.teamComponent.teamIndex,
                        attackerFiltering = AttackerFiltering.CustomFilter,
                        filterCallback = filter =>
                        {
                            // Don't double hit anything that already was hit by the bullet
                            return !hitEntities.Contains(filter.healthComponent);
                        }
                    };

                    blastAttack.Fire();
                }

                return shouldContinue;
            }
        }
    }
}
