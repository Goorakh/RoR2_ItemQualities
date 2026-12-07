using RoR2;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace ItemQualities.Items
{
    public sealed class MushroomVoidQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.MushroomVoid;

        public const float HealOrbSpawnInterval = 1f;

        private float _healOrbSpawnTimer;

        protected override void OnEnable()
        {
            _healOrbSpawnTimer = 0f;
        }

        public void FixedUpdate(float delta)
        {
            if (body.isSprinting)
            {
                _healOrbSpawnTimer += delta;
                if (_healOrbSpawnTimer >= HealOrbSpawnInterval)
                {
                    _healOrbSpawnTimer -= HealOrbSpawnInterval;
                    body.StartCoroutine(spawnHealOrb());
                }
            }
            else
            {
                _healOrbSpawnTimer = 0f;
            }
        }

        private IEnumerator spawnHealOrb()
        {
            Vector3 spawnPosition = body.corePosition;

            const float SpawnDelay = 0.2f;
            yield return new WaitForSeconds(SpawnDelay);

            ItemQualityCounts mushroomVoid = stacks;
            if (mushroomVoid.TotalQualityCount <= 0)
                yield break;

            int healPackSizeBase = (1 * mushroomVoid.UncommonCount) +
                                   (2 * mushroomVoid.RareCount) +
                                   (3 * mushroomVoid.EpicCount) +
                                   (4 * mushroomVoid.LegendaryCount);

            float healPackSize = Mathf.Pow(healPackSizeBase, 0.25f);

            float flatHealing = body.maxHealth * ((0.01f * mushroomVoid.UncommonCount) +
                                                   (0.03f * mushroomVoid.RareCount) +
                                                   (0.05f * mushroomVoid.EpicCount) +
                                                   (0.10f * mushroomVoid.LegendaryCount));
            float fractionalHealing = 0f;

            GameObject healPackObj = Instantiate(ItemQualitiesContent.NetworkedPrefabs.HealPackDelayed, spawnPosition, Quaternion.identity);

            healPackObj.transform.localScale = new Vector3(healPackSize, healPackSize, healPackSize);

            if (healPackObj.TryGetComponent(out TeamFilter teamFilter))
            {
                teamFilter.teamIndex = body.teamComponent.teamIndex;
            }

            HealthPickup healthPickup = healPackObj.GetComponentInChildren<HealthPickup>(true);
            if (healthPickup)
            {
                healthPickup.flatHealing = flatHealing;
                healthPickup.fractionalHealing = fractionalHealing;
            }

            if (healPackObj.TryGetComponent(out DelayedHealPackController delayedHealPackController))
            {
                float gravitateSize = 6f;

                GravitatePickup gravitatePickup = healPackObj.GetComponentInChildren<GravitatePickup>(true);
                if (gravitatePickup && gravitatePickup.TryGetComponent(out SphereCollider gravitatePickupTrigger))
                {
                    gravitateSize = gravitatePickupTrigger.radius * gravitatePickupTrigger.transform.lossyScale.x;
                }

                float estimatedTimeToLeavePickupRadius;
                if (body.moveSpeed > 0)
                {
                    estimatedTimeToLeavePickupRadius = gravitateSize / body.moveSpeed;
                }
                else
                {
                    estimatedTimeToLeavePickupRadius = 1f;
                }

                estimatedTimeToLeavePickupRadius -= SpawnDelay;

                delayedHealPackController.Delay = Mathf.Clamp(estimatedTimeToLeavePickupRadius + 0.2f, 0.5f, 3f);
            }

            NetworkServer.Spawn(healPackObj);
        }
    }
}
