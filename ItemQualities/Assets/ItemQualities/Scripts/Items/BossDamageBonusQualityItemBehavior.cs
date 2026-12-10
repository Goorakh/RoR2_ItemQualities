using HG;
using ItemQualities.ModCompatibility;
using ItemQualities.Utilities.Extensions;
using RoR2;
using UnityEngine;

namespace ItemQualities.Items
{
    public sealed class BossDamageBonusQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.BossDamageBonus;

        private float _updateMiniBossTimer = 0f;

        protected override void OnEnable()
        {
            _updateMiniBossTimer = 0f;
        }

        public void FixedUpdate(float delta)
        {
            _updateMiniBossTimer -= delta;

            if (_updateMiniBossTimer <= 0f)
            {
                CharacterBody minibossBody = findBestMiniBoss();
                if (minibossBody)
                {
                    ref readonly ItemQualityCounts bossDamageBonus = ref stacks;

                    float markDuration = 10 + (bossDamageBonus.UncommonCount * 5) +
                                              (bossDamageBonus.RareCount * 10) +
                                              (bossDamageBonus.EpicCount * 15) +
                                              (bossDamageBonus.LegendaryCount * 20);

                    minibossBody.AddTimedBuff(ItemQualitiesContent.Buffs.MiniBossMarker, markDuration);
                    minibossBody.AddTimedBuff(ItemQualitiesContent.Buffs.MiniBossCooldown, 90);

                    minibossBody.gameObject.EnsureComponent<MinibossController>();

                    Log.Debug($"New miniboss: {Util.GetBestBodyName(minibossBody.gameObject)}");

                    _updateMiniBossTimer = 40f;
                }
                else
                {
                    // Retry in 1 second if we failed to find any miniboss to avoid wasting the cooldown
                    _updateMiniBossTimer = 1f;
                }
            }
        }

        private CharacterBody findBestMiniBoss()
        {
            CharacterBody highestHealthBody = null;
            TeamMask teamMask = TeamMask.allButNeutral;
            teamMask.RemoveTeam(body.teamComponent.teamIndex);

            for (TeamIndex teamIndex = 0; (int)teamIndex < TeamsAPICompat.TeamsCount; teamIndex++)
            {
                if (teamMask.HasTeam(teamIndex))
                {
                    foreach (TeamComponent teamComponent in TeamComponent.GetTeamMembers(teamIndex))
                    {
                        CharacterBody targetBody = teamComponent.body;
                        if (!targetBody || !targetBody.healthComponent || !targetBody.healthComponent.alive)
                            continue;

                        if (targetBody.isBoss)
                            continue;

                        VisibilityLevel targetVisibility = targetBody.GetVisibilityLevel(body);
                        if (targetVisibility < VisibilityLevel.Revealed)
                            continue;

                        if (targetBody.HasBuff(ItemQualitiesContent.Buffs.MiniBossCooldown) || targetBody.HasBuff(ItemQualitiesContent.Buffs.MiniBossMarker))
                            continue;

                        // Exclude masterless stuff, this gets rid of damageable things that arent necessarily enemies, like projectiles or scorcher puddles
                        if ((targetBody.bodyFlags & CharacterBody.BodyFlags.Masterless) != 0 || !targetBody.master)
                            continue;

                        float sqrDistance = (body.corePosition - targetBody.corePosition).sqrMagnitude;
                        if (sqrDistance >= 250f * 250f)
                            continue;

                        if (!highestHealthBody || targetBody.healthComponent.fullCombinedHealth > highestHealthBody.healthComponent.fullCombinedHealth)
                        {
                            highestHealthBody = targetBody;
                        }
                    }
                }
            }

            return highestHealthBody;
        }

        private sealed class MinibossController : MonoBehaviour, IOnTakeDamageServerReceiver
        {
            private CharacterBody _body;
            private GameObject _miniBossBodyAttachmentObj;

            private void Awake()
            {
                _body = GetComponent<CharacterBody>();

                _miniBossBodyAttachmentObj = Instantiate(ItemQualitiesContent.NetworkedPrefabs.MiniBossBodyAttachment);

                NetworkedBodyAttachment miniBossAttachment = _miniBossBodyAttachmentObj.GetComponent<NetworkedBodyAttachment>();
                miniBossAttachment.AttachToGameObjectAndSpawn(gameObject);
            }

            private void OnEnable()
            {
                if (_body && _body.healthComponent)
                {
                    _body.healthComponent.AddOnTakeDamageServerReceiver(this);
                }
            }

            private void OnDisable()
            {
                if (_body && _body.healthComponent)
                {
                    _body.healthComponent.RemoveOnTakeDamageServerReceiver(this);
                }
            }

            private void OnDestroy()
            {
                if (_body)
                {
                    _body.ClearTimedBuffs(ItemQualitiesContent.Buffs.MiniBossMarker);
                }

                Destroy(_miniBossBodyAttachmentObj);
                _miniBossBodyAttachmentObj = null;
            }

            private void FixedUpdate()
            {
                if (!_body ||
                    !_body.healthComponent ||
                    !_body.healthComponent.alive ||
                    !_body.HasBuff(ItemQualitiesContent.Buffs.MiniBossMarker))
                {
                    Destroy(this);
                }
            }

            void IOnTakeDamageServerReceiver.OnTakeDamageServer(DamageReport damageReport)
            {
                // If the miniboss is almost killed by someone with qapr, allow the duration to extend slightly.
                // Missing the kill by less than a second after focusing it feels bad.
                if (damageReport.attackerMaster &&
                    damageReport.attackerMaster.inventory.GetItemCountsEffective(ItemQualitiesContent.ItemQualityGroups.BossDamageBonus).TotalQualityCount > 0 &&
                    _body.healthComponent.combinedHealthFraction < 0.1f)
                {
                    _body.ExtendTimedBuffIfPresent(ItemQualitiesContent.Buffs.MiniBossMarker, 1f, 3f);
                }
            }
        }
    }
}
