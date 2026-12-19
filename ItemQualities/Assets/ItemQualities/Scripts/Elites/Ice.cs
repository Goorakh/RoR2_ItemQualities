using HG;
using ItemQualities.Buffs;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using R2API;
using RoR2;
using RoR2.CharacterAI;
using RoR2.Navigation;
using RoR2BepInExPack.GameAssetPathsBetter;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace ItemQualities.Elites
{
    internal static class Ice
    {
        [SystemInitializer]
        private static void Init()
        {
            RecalculateStatsAPI.GetStatCoefficients += GetStatCoefficients;
            On.RoR2.Skills.SkillDef.GetRechargeRate += SkillDef_GetRechargeRate;

            AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_Base_Icicle.IcicleAura_prefab).OnSuccess(icicleAura =>
            {
                if (icicleAura.transform.ExpectChild("Particles", out Transform particles))
                {
                    GameObject iceBubbleParticles = particles.gameObject.InstantiateClone("QualityEliteIceParticles", false);
                    iceBubbleParticles.transform.localScale = Vector3.one * 1.6f;

                    Transform ringProcced = iceBubbleParticles.transform.Find("Ring, Procced");
                    if (ringProcced)
                    {
                        GameObject.Destroy(ringProcced.gameObject);
                    }

                    Transform area = iceBubbleParticles.transform.Find("Area");
                    if (area)
                    {
                        GameObject.Destroy(area.gameObject);
                    }

                    foreach (ParticleSystem particleSystem in iceBubbleParticles.GetComponentsInChildren<ParticleSystem>())
                    {
                        ParticleSystem.MainModule main = particleSystem.main;
                        main.loop = true;
                        main.playOnAwake = true;
                    }

                    if (ItemQualitiesContent.NetworkedPrefabs.QualityEliteIceBubble.transform.ExpectChild("Scalar", out Transform particleParent))
                    {
                        InstantiatePrefabBehavior instantiatePrefabBehavior = particleParent.gameObject.AddComponent<InstantiatePrefabBehavior>();
                        instantiatePrefabBehavior.prefab = iceBubbleParticles;
                        instantiatePrefabBehavior.targetTransform = particleParent;
                        instantiatePrefabBehavior.copyTargetRotation = true;
                        instantiatePrefabBehavior.parentToTarget = true;
                        instantiatePrefabBehavior.instantiateOnStart = true;
                    }
                }
            });
        }

        //you cannot increase cooldowns through recalculatestats api
        //hooking RecalculateFinalRechargeInterval and adding it to run on stat recalc seems to only half work, cooldowns start jumping around weirdly
        private static float SkillDef_GetRechargeRate(On.RoR2.Skills.SkillDef.orig_GetRechargeRate orig, RoR2.Skills.SkillDef self, GenericSkill skillSlot)
        {
            float rechargeRate = orig(self, skillSlot);

            if (skillSlot.characterBody && skillSlot.characterBody.HasBuff(ItemQualitiesContent.Buffs.EliteIceSlow))
            {
                rechargeRate /= 1.5f;
            }

            return rechargeRate;
        }

        private static void GetStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            if (sender.HasBuff(ItemQualitiesContent.Buffs.EliteIceSlow))
            {
                args.attackSpeedTotalMult /= 1.5f;
            }
        }
    }

    internal sealed class EliteIceSlowBehavior : BaseBuffBodyBehavior
    {
        [BuffAssociation(BuffBehaviorUsageFlags.All)]
        private static BuffDef GetBuff() => ItemQualitiesContent.Buffs.EliteIceSlow;

        private TemporaryOverlayInstance overlayInstance;

        protected override void OnEnable()
        {
            if (body.modelLocator && body.modelLocator.TryGetModelComponent(out CharacterModel characterModel))
            {
                overlayInstance = TemporaryOverlayManager.AddOverlay(body.gameObject);
                overlayInstance.originalMaterial = CharacterModel.slow80Material;

                overlayInstance.AddToCharacterModel(characterModel);
            }
        }

        protected override void OnDisable()
        {
            if (overlayInstance != null)
            {
                overlayInstance.Destroy();
                overlayInstance = null;
            }
        }
    }

    public sealed class AffixIceQualityBehavior : QualityBuffBodyBehavior, IBodyBehaviorFixedUpdate
    {
        [BuffGroupAssociation(QualityBuffBehaviorUsageFlags.Server)]
        private static BuffQualityGroup GetBuffGroup() => ItemQualitiesContent.BuffQualityGroups.EliteIce;

        private static readonly SphereSearch targetSearch = new SphereSearch();

        private float _bubbleinterval;

        private float _bubbleTimer;

        protected override void OnEnable()
        {
            calculateBubbleInterval();
            _bubbleTimer = 3;
        }

        protected override void OnStacksChanged()
        {
            calculateBubbleInterval();
        }

        private void calculateBubbleInterval()
        {
            _bubbleinterval = stacks.HighestQuality switch
            {
                QualityTier.Uncommon => 20,
                QualityTier.Rare => 18,
                QualityTier.Epic => 16,
                QualityTier.Legendary => 14,
                _ => 0
            };
        }

        public void FixedUpdate(float delta)
        {
            _bubbleTimer -= delta;
            
            if (_bubbleTimer <= 0) 
            {
                CharacterBody target = null;
                if (body.master && body.master.TryGetComponent(out BaseAI baseAI) && baseAI.currentEnemy != null)
                {
                    target = baseAI.currentEnemy.characterBody;
                }

                if ((target != null || TryGetRandomTarget(body.corePosition, out target)) &&
                    TryGetFreeSpawnPosition(target.corePosition + (Vector3.Normalize(target.corePosition - body.corePosition) * 20), out var targetPos))
                {
                    _bubbleTimer += _bubbleinterval;
                    GameObject QualityEliteIceBubble = Instantiate(ItemQualitiesContent.NetworkedPrefabs.QualityEliteIceBubble, targetPos, Quaternion.identity);
                    QualityEliteIceBubble.GetComponent<TeamFilter>().teamIndex = body.teamComponent.teamIndex;
                    BuffWard buffWard = QualityEliteIceBubble.GetComponent<BuffWard>();
                    buffWard.Networkradius = stacks.HighestQuality switch
                    {
                        QualityTier.Uncommon => 30,
                        QualityTier.Rare => 40,
                        QualityTier.Epic => 50,
                        QualityTier.Legendary => 60,
                        _ => 0
                    };
                    NetworkServer.Spawn(QualityEliteIceBubble);
                }
                else
                {
                    _bubbleTimer += 1;
                }
            }
        }

        private bool TryGetRandomTarget(Vector3 position, out CharacterBody targetBody)
        {
            using var _0 = ListPool<HurtBox>.RentCollection(out List<HurtBox> candidateHurtBoxes);

            targetSearch.mask = LayerIndex.entityPrecise.mask;
            targetSearch.origin = position;
            targetSearch.radius = 100;
            targetSearch.queryTriggerInteraction = QueryTriggerInteraction.UseGlobal;
            targetSearch.RefreshCandidates();
            targetSearch.FilterCandidatesByHurtBoxTeam(TeamMask.GetEnemyTeams(body.teamComponent.teamIndex));
            targetSearch.OrderCandidatesByDistance();
            targetSearch.FilterCandidatesByDistinctHurtBoxEntities();
            targetSearch.GetHurtBoxes(candidateHurtBoxes);
            targetSearch.ClearCandidates();

            for (int i = 0; i < candidateHurtBoxes.Count; i++)
            {
                HurtBox candidateHurtBox = candidateHurtBoxes[i];
                if (!candidateHurtBox || !candidateHurtBox.healthComponent || !candidateHurtBox.healthComponent.alive)
                {
                    continue;
                }

                CharacterBody candidateBody = candidateHurtBox.healthComponent.body;
                if (!candidateBody || ReferenceEquals(candidateBody, body))
                {
                    continue;
                }

                targetBody = candidateBody;
                return true;
            }

            targetBody = null;
            return false;
        }

        private bool TryGetFreeSpawnPosition(Vector3 targetPos, out Vector3 resultPosition)
        {
            NodeGraph nodeGraph = SceneInfo.instance.GetNodeGraph(MapNodeGroup.GraphType.Ground);
            if (!nodeGraph)
            {
                resultPosition = default;
                return false;
            }

            using var _0 = ListPool<NodeGraph.NodeIndex>.RentCollection(out List<NodeGraph.NodeIndex> candidateNodes);
            nodeGraph.FindNodesInRange(targetPos, 0, 10, HullMask.None, candidateNodes);

            while (candidateNodes.Count > 0)
            {
                NodeGraph.NodeIndex candidateNodeIndex = ListUtils.Take(candidateNodes, RoR2Application.rng.RangeInt(0, candidateNodes.Count));

                if (nodeGraph.GetNodePosition(candidateNodeIndex, out var position) &&
                    !DirectorCore.instance.CheckNodeOccupied(nodeGraph, candidateNodeIndex) &&
                    !HGPhysics.DoesOverlapSphere(position + (Vector3.up * 2.25f), 2, LayerIndex.world.mask | LayerIndex.CommonMasks.characterBodiesOrDefault | LayerIndex.CommonMasks.fakeActorLayers))
                {
                    resultPosition = position;
                    return true;
                }
            }

            resultPosition = targetPos;
            return false;
        }
    }
}

