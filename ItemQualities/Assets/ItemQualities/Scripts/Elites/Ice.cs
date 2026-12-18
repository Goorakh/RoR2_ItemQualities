using HG;
using ItemQualities.Buffs;
using R2API;
using RoR2;
using RoR2.CharacterAI;
using RoR2.Navigation;
using System.Collections.Generic;
using UnityEngine;
using static ItemQualities.ItemQualitiesContent;

namespace ItemQualities.Elites
{
    public sealed class AffixIceQualityBehavior : QualityBuffBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [BuffGroupAssociation(QualityBuffBehaviorUsageFlags.Server)]
        private static BuffQualityGroup GetBuffGroup() => ItemQualitiesContent.BuffQualityGroups.EliteIce;

        private float _bubbleinterval;

        [SystemInitializer]
        static void Init()
        {
            RecalculateStatsAPI.GetStatCoefficients += GetStatCoefficients;
        }

        private static void GetStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            if (sender.HasBuff(ItemQualitiesContent.Buffs.EliteIceSlow))
            {
                args.attackSpeedMultAdd /= 1.5f;
                args.allSkills.cooldownMultiplier *= 1.5f;
            }
        }

        protected override void OnEnable()
        {
            calculateBubbleInterval();
            timer = 5;
        }

        protected override void OnStacksChanged()
        {
            calculateBubbleInterval();
        }

        private void calculateBubbleInterval()
        {
            _bubbleinterval = stacks.HighestQuality switch {
                QualityTier.Uncommon => 20,
                QualityTier.Rare => 18,
                QualityTier.Epic => 16,
                QualityTier.Legendary => 14,
                _ => 0
            };
        }

        float timer = 0;
        public void FixedUpdate(float delta)
        {
            timer -= delta;
            
            if (timer <= 0) 
            {
                CharacterBody target = null;
                if (body.master && body.master.TryGetComponent(out BaseAI baseAI) && baseAI.currentEnemy != null)
                {
                    target = baseAI.currentEnemy.characterBody;
                }

                if ((target != null || TryGetRandomTarget(body.corePosition, out target)) &&
                TryGetFreeSpawnPosition(target.corePosition, out var targetPos))
                {
                    timer += _bubbleinterval;
                    GameObject QualityEliteIceBubble = Instantiate(NetworkedPrefabs.QualityEliteIceBubble, targetPos, Quaternion.identity);
                    QualityEliteIceBubble.GetComponent<TeamFilter>().teamIndex = body.teamComponent.teamIndex;
                    BuffWard buffWard = QualityEliteIceBubble.GetComponent<BuffWard>();
                    buffWard.expireDuration = 60;
                    buffWard.radius = stacks.HighestQuality switch
                    {
                        QualityTier.Uncommon => 30,
                        QualityTier.Rare => 60,
                        QualityTier.Epic => 90,
                        QualityTier.Legendary => 120,
                        _ => 0
                    };
                }
                else
                {
                    timer += 1;
                }
            }
        }

        private bool TryGetRandomTarget(Vector3 position, out CharacterBody targetBody)
        {
            SphereSearch sphereSearch = new SphereSearch();
            List<HurtBox> list = CollectionPool<HurtBox, List<HurtBox>>.RentCollection();
            sphereSearch.mask = LayerIndex.entityPrecise.mask;
            sphereSearch.origin = body.gameObject.transform.position;
            sphereSearch.radius = 100;
            sphereSearch.queryTriggerInteraction = QueryTriggerInteraction.UseGlobal;
            sphereSearch.RefreshCandidates();
            sphereSearch.FilterCandidatesByHurtBoxTeam(TeamMask.GetEnemyTeams(body.teamComponent.teamIndex));
            sphereSearch.OrderCandidatesByDistance();
            sphereSearch.FilterCandidatesByDistinctHurtBoxEntities();
            sphereSearch.GetHurtBoxes(list);
            sphereSearch.ClearCandidates();
            for (int i = 0; i < list.Count; i++)
            {
                HurtBox hurtBox = list[i];
                CharacterBody characterBody2 = hurtBox.healthComponent?.body;
                if (!(hurtBox == null) && !(hurtBox.healthComponent == null) && !(characterBody2 == null) && hurtBox.healthComponent.alive && !(characterBody2 == body))
                {
                    targetBody = characterBody2;
                    CollectionPool<HurtBox, List<HurtBox>>.ReturnCollection(list);
                    return true;
                }
            }
            CollectionPool<HurtBox, List<HurtBox>>.ReturnCollection(list);
            targetBody = null;
            return false;
        }

        private bool TryGetFreeSpawnPosition(Vector3 targetPos, out Vector3 ResultPosition)
        {
            NodeGraph nodeGraph = SceneInfo.instance.GetNodeGraph(MapNodeGroup.GraphType.Ground);
            List<NodeGraph.NodeIndex> list = nodeGraph.FindNodesInRange(targetPos, 5, 25, HullMask.None);
            Xoroshiro128Plus rng = RoR2Application.rng;
            if (list.Count == 0)
            {
                ResultPosition = targetPos;
                return false;
            }
            while (list.Count > 0)
            {
                int index2 = rng.RangeInt(0, list.Count);
                NodeGraph.NodeIndex nodeIndex = list[index2];
                if (nodeGraph.GetNodePosition(nodeIndex, out var position) && 
                !HGPhysics.DoesOverlapSphere(position + (Vector3.up * 2.25f), 2, (int)LayerIndex.world.mask | (int)LayerIndex.CommonMasks.characterBodiesOrDefault | (int)LayerIndex.CommonMasks.fakeActorLayers))
                {
                    ResultPosition = position;
                    return true;
                }
                list.RemoveAt(index2);
            }
            ResultPosition = targetPos;
            return false;
        }
    }
}

