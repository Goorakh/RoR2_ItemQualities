using HG;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using R2API;
using RoR2;
using RoR2BepInExPack.GameAssetPathsBetter;
using System;
using UnityEngine;
using UnityEngine.Networking;

namespace ItemQualities.Elites
{
    internal static class Earth
    {
        [SystemInitializer]
        private static void Init()
        {
            AddressableUtil.LoadAssetAsync<GameObject>(RoR2_DLC1_EliteEarth.AffixEarthBodyAttachment_prefab).OnSuccess(eliteEarthAttachmentPrefab =>
            {
                eliteEarthAttachmentPrefab.AddComponent<EliteEarthAttachmentQualityController>();
            });

            RecalculateStatsAPI.GetStatCoefficients += GetStatCoefficients;

            IL.RoR2.HealNearbyController.Tick += HealNearbyController_Tick;
        }

        private static void GetStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            BuffQualityCounts eliteEarthArmorCounts = sender.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.EliteEarthArmor);
            args.armorAdd += (eliteEarthArmorCounts.UncommonCount != 0 ? 50 : 0) +
                             (eliteEarthArmorCounts.RareCount != 0 ? 100 : 0) +
                             (eliteEarthArmorCounts.EpicCount != 0 ? 200 : 0) +
                             (eliteEarthArmorCounts.LegendaryCount != 0 ? 400 : 0);
        }

        private static void HealNearbyController_Tick(ILContext il)
        {
            ILCursor c = new ILCursor(il);

            if (!c.TryGotoNext(MoveType.After,
                               x => x.MatchCallOrCallvirt<HealthComponent>(nameof(HealthComponent.Heal))))
            {
                Log.PatchError(il, "Failed to find patch location");
                return;
            }

            VariableDefinition targetHealthComponentVar = null;
            if (!c.Clone().TryGotoPrev(x => x.MatchLdloc<HealthComponent>(il, out targetHealthComponentVar)))
            {
                Log.PatchError(il, "Failed to find targetHealthComponent variable");
                return;
            }

            c.Emit(OpCodes.Ldarg_0);
            c.Emit(OpCodes.Ldloc, targetHealthComponentVar);
            c.EmitDelegate<Action<HealNearbyController, HealthComponent>>(onHealTarget);

            static void onHealTarget(HealNearbyController healNearbyController, HealthComponent targetHealthComponent)
            {
                if (healNearbyController.TryGetComponent(out EliteEarthAttachmentQualityController eliteEarthAttachmentQualityController))
                {
                    eliteEarthAttachmentQualityController.OnHealedTarget(targetHealthComponent);
                }
            }
        }
    }

    internal sealed class EliteEarthAttachmentQualityController : MonoBehaviour, INetworkedBodyAttachmentListener
    {
        private HealNearbyController _healNearbyController;
        private float _baseHealRadius;
        private int _baseMaxTargets;

        private CharacterBody _attachedBody;
        public CharacterBody AttachedBody
        {
            get => _attachedBody;
            private set
            {
                if (ReferenceEquals(_attachedBody, value))
                {
                    return;
                }

                if (!ReferenceEquals(_attachedBody, null))
                {
                    onAttachedBodyLost(_attachedBody);
                }

                _attachedBody = value.AsValidOrNull();

                if (!ReferenceEquals(_attachedBody, null))
                {
                    onAttachedBodyDiscovered(_attachedBody);
                }

                recalculateHealControllerStatsServer();
            }
        }

        private void Awake()
        {
            _healNearbyController = GetComponent<HealNearbyController>();
            _baseHealRadius = _healNearbyController.radius;
            _baseMaxTargets = _healNearbyController.maxTargets;
        }

        private void OnDestroy()
        {
            AttachedBody = null;
        }

        private void onAttachedBodyDiscovered(CharacterBody body)
        {
            body.onRecalculateStats += onAttachedBodyRecalculateStats;
        }

        private void onAttachedBodyLost(CharacterBody body)
        {
            body.onRecalculateStats -= onAttachedBodyRecalculateStats;
        }

        private void onAttachedBodyRecalculateStats(CharacterBody body)
        {
            if (NetworkServer.active)
            {
                recalculateHealControllerStatsServer();
            }
        }

        private void recalculateHealControllerStatsServer()
        {
            if (!NetworkServer.active)
            {
                Log.Warning("Called on client");
                return;
            }

            BuffQualityCounts eliteBuffCounts = _attachedBody ? _attachedBody.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.EliteEarth) : BuffQualityCounts.zero;
            QualityTier qualityTier = eliteBuffCounts.HighestQuality;

            float healRadius = _baseHealRadius;
            int maxTargets = _baseMaxTargets;

            switch (qualityTier)
            {
                case QualityTier.Uncommon:
                    healRadius *= 1.25f;
                    maxTargets += 1;
                    break;
                case QualityTier.Rare:
                    healRadius *= 1.5f;
                    maxTargets += 2;
                    break;
                case QualityTier.Epic:
                    healRadius *= 2f;
                    maxTargets += 3;
                    break;
                case QualityTier.Legendary:
                    healRadius *= 2.5f;
                    maxTargets += 4;
                    break;
            }

            _healNearbyController.Networkradius = healRadius;
            _healNearbyController.NetworkmaxTargets = maxTargets;
        }

        public void OnHealedTarget(HealthComponent target)
        {
            BuffQualityCounts eliteBuffCounts = _attachedBody ? _attachedBody.GetBuffCounts(ItemQualitiesContent.BuffQualityGroups.EliteEarth) : BuffQualityCounts.zero;
            QualityTier eliteQualityTier = eliteBuffCounts.HighestQuality;

            target.body.AddTimedBuff(ItemQualitiesContent.BuffQualityGroups.EliteEarthArmor.GetBuffIndex(eliteQualityTier), 1f);
        }

        void INetworkedBodyAttachmentListener.OnAttachedBodyDiscovered(NetworkedBodyAttachment networkedBodyAttachment, CharacterBody attachedBody)
        {
            AttachedBody = attachedBody;
        }
    }
}
