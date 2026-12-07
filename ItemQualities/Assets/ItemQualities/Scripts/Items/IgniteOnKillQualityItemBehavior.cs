using HG;
using HG.Coroutines;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using R2API;
using RoR2;
using RoR2BepInExPack.GameAssetPathsBetter;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ItemQualities.Items
{
    public sealed class IgniteOnKillQualityItemBehavior : QualityItemBodyBehavior, IBodyBehaviorFixedUpdate
    {
        private static GameObject _fireAuraPrefab;

        private static readonly SphereSearch _igniteOnKillSphereSearch = new SphereSearch();

        [ContentInitializer]
        private static IEnumerator LoadContent(ContentInitializerArgs args)
        {
            AsyncOperationHandle<GameObject> icicleAuraLoad = AddressableUtil.LoadTempAssetAsync<GameObject>(RoR2_Base_Icicle.IcicleAura_prefab);

            ParallelProgressCoroutine prefabsLoadCoroutine = new ParallelProgressCoroutine(args.ProgressReceiver);
            prefabsLoadCoroutine.Add(icicleAuraLoad);

            yield return prefabsLoadCoroutine;

            if (icicleAuraLoad.Status != AsyncOperationStatus.Succeeded || !icicleAuraLoad.Result)
            {
                Log.Error($"Failed to load icicle Aura prefab: {icicleAuraLoad.OperationException}");
                yield break;
            }

            _fireAuraPrefab = icicleAuraLoad.Result.InstantiateClone("FireAura");

            IcicleAuraController icicleAura = _fireAuraPrefab.GetComponent<IcicleAuraController>();
            icicleAura.icicleMaxPerStack = 0;
            icicleAura.icicleBaseRadius = 1f;
            icicleAura.icicleRadiusPerIcicle = 2.5f;
            Destroy(icicleAura.buffWard);

            Transform particles = _fireAuraPrefab.transform.Find("Particles");
            if (particles)
            {
                Dictionary<Material, Material> materialCache = new Dictionary<Material, Material>();

                setColor("Chunks");
                setColor("Ring, Core");
                setColor("Ring, Outer");
                setColor("Ring, Procced");
                setColor("SpinningSharpChunks");
                setColor("Area");

                Log.Debug($"Created {materialCache.Count} colored material(s)");

                void setColor(string childName)
                {
                    Transform child = particles.Find(childName);
                    if (child && child.TryGetComponent(out ParticleSystemRenderer particleSystemRenderer))
                    {
                        Material material = particleSystemRenderer.sharedMaterial;
                        if (material)
                        {
                            if (!materialCache.TryGetValue(material, out Material redMaterial))
                            {
                                redMaterial = new Material(material);
                                redMaterial.name = $"{material.name}_Red";

                                redMaterial.SetColor(ShaderProperties._TintColor, new Color(1f, 0.1f, 0f));
                                redMaterial.SetColor(ShaderProperties._Color, new Color(1f, 0.1f, 0f));

                                materialCache.Add(material, redMaterial);
                            }

                            particleSystemRenderer.sharedMaterial = redMaterial;
                        }
                    }
                }
            }
            else
            {
                Log.Error($"Failed to find Particles in icicle Aura prefab");
            }

            args.ContentPack.networkedObjectPrefabs.Add(_fireAuraPrefab);
        }

        [ItemGroupAssociation(QualityItemBehaviorUsageFlags.Server)]
        private static ItemQualityGroup GetItemGroup() => ItemQualitiesContent.ItemQualityGroups.IgniteOnKill;

        private IcicleAuraController _icicleAura;
        private GameObject _fireAuraObj;

        protected override void OnEnable()
        {
            GlobalEventManager.onDeathProcServer += onCharacterDeathGlobal;

            _fireAuraObj = Instantiate(_fireAuraPrefab, body.corePosition, Quaternion.identity);

            _icicleAura = _fireAuraObj.GetComponent<IcicleAuraController>();
            _icicleAura.Networkowner = body.gameObject;

            NetworkServer.Spawn(_fireAuraObj);

            recalculateAuraStats();
        }

        protected override void OnDisable()
        {
            GlobalEventManager.onDeathProcServer -= onCharacterDeathGlobal;

            Destroy(_fireAuraObj);
            _fireAuraObj = null;
            _icicleAura = null;
        }

        private static readonly DamageTypeCombo fireDamageTypeMask = new DamageTypeCombo(DamageType.IgniteOnHit | DamageType.PercentIgniteOnHit, DamageTypeExtended.FireNoIgnite, DamageSource.NoneSpecified);

        private void onCharacterDeathGlobal(DamageReport damageReport)
        {
            if (damageReport == null || !ReferenceEquals(damageReport.attackerBody, body) || !_icicleAura)
                return;

            DotController victimDotController = DotController.FindDotController(damageReport.victimBody.gameObject);

            // Gas also ignites the enemy you killed, so needs to check for greater 1 instead
            if (damageReport.victimBody.GetBuffCount(RoR2Content.Buffs.OnFire) > 1 ||
                damageReport.victimBody.GetBuffCount(DLC1Content.Buffs.StrongerBurn) > 1 ||
                (victimDotController && victimDotController.HasDotActive(DotController.DotIndex.Helfire)) ||
                // Blazing elites are technically burning...
                damageReport.victimBody.HasBuff(RoR2Content.Buffs.AffixRed) ||
                // If the enemy isn't burning, but the killing blow was a fire-based attack, also count that
                (damageReport.damageInfo.damageType & fireDamageTypeMask) != 0)
            {
                _icicleAura.OnOwnerKillOther();
            }
        }

        private void recalculateAuraStats()
        {
            ref readonly ItemQualityCounts igniteOnKill = ref stacks;

            _icicleAura.icicleDamageCoefficientPerTick = (1 * igniteOnKill.UncommonCount) +
                                                         (2 * igniteOnKill.RareCount) +
                                                         (3 * igniteOnKill.EpicCount) +
                                                         (5 * igniteOnKill.LegendaryCount);

            switch (igniteOnKill.HighestQuality)
            {
                case QualityTier.Uncommon:
                    _icicleAura.baseIcicleMax = 4;
                    _icicleAura.icicleDuration = 3;
                    break;
                case QualityTier.Rare:
                    _icicleAura.baseIcicleMax = 8;
                    _icicleAura.icicleDuration = 5;
                    break;
                case QualityTier.Epic:
                    _icicleAura.baseIcicleMax = 12;
                    _icicleAura.icicleDuration = 7;
                    break;
                case QualityTier.Legendary:
                    _icicleAura.baseIcicleMax = 20;
                    _icicleAura.icicleDuration = 10;
                    break;
            }
        }

        protected override void OnStacksChanged()
        {
            recalculateAuraStats();
        }

        public void FixedUpdate(float delta)
        {
            if (!_icicleAura)
                return;

            if (_icicleAura.finalIcicleCount <= 0)
                return;

            if (_icicleAura.attackStopwatch >= _icicleAura.baseIcicleAttackInterval ||
                _icicleAura.attackStopwatch == 0)
            {
                using var _ = ListPool<HurtBox>.RentCollection(out List<HurtBox> hurtBoxes);

                _igniteOnKillSphereSearch.origin = body.corePosition;
                _igniteOnKillSphereSearch.mask = LayerIndex.entityPrecise.mask;
                _igniteOnKillSphereSearch.radius = _icicleAura.actualRadius;
                _igniteOnKillSphereSearch.RefreshCandidates();
                _igniteOnKillSphereSearch.FilterCandidatesByHurtBoxTeam(TeamMask.GetUnprotectedTeams(body.teamComponent.teamIndex));
                _igniteOnKillSphereSearch.FilterCandidatesByDistinctHurtBoxEntities();
                _igniteOnKillSphereSearch.GetHurtBoxes(hurtBoxes);
                _igniteOnKillSphereSearch.ClearCandidates();

                foreach (HurtBox hurtBox in hurtBoxes)
                {
                    if (hurtBox.healthComponent && !ReferenceEquals(hurtBox.healthComponent.body, body))
                    {
                        InflictDotInfo dotInfo = new InflictDotInfo
                        {
                            victimObject = hurtBox.healthComponent.gameObject,
                            attackerObject = body.gameObject,
                            totalDamage = body.damage * 1f,
                            dotIndex = DotController.DotIndex.Burn,
                            hitHurtBox = hurtBox,
                            damageMultiplier = 1f
                        };

                        if (body.inventory)
                        {
                            StrengthenBurnUtils.CheckDotForUpgrade(body.inventory, ref dotInfo);
                        }

                        DotController.InflictDot(ref dotInfo);
                    }
                }
            }
        }
    }
}
