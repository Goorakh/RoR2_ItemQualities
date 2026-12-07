using HG;
using HG.Reflection;
using ItemQualities.Utilities.Extensions;
using RoR2;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine.Networking;

namespace ItemQualities.Equipments
{
    public abstract class QualityEquipmentBodyBehavior : BaseBodyBehavior<QualityEquipmentBodyBehavior, QualityEquipmentBodyBehavior.QualityEquipmentGroupBehaviorDescription>
    {
        private static readonly BodyBehaviorCollection[] _behaviorCollectionsLookup = new BodyBehaviorCollection[(int)QualityEquipmentBehaviorUsageFlags.All];

        private static readonly Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo> _bodyQualityBehaviorInfoLookup = new Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo>();

        [SystemInitializer(typeof(QualityCatalog))]
        private static void Init()
        {
            Span<List<BodyBehaviorDefinition>> qualityGroupBehaviorDefinitionsByUsageLookup = new List<BodyBehaviorDefinition>[(int)QualityEquipmentBehaviorUsageFlags.All];
            foreach (ref List<BodyBehaviorDefinition> qualityGroupBehaviorDefinitions in qualityGroupBehaviorDefinitionsByUsageLookup)
            {
                qualityGroupBehaviorDefinitions = new List<BodyBehaviorDefinition>();
            }

            foreach (EquipmentGroupAssociationAttribute equipmentGroupAttribute in SearchableAttribute.GetInstances<EquipmentGroupAssociationAttribute>()
                                                                                                      .OfType<EquipmentGroupAssociationAttribute>())
            {
                MethodInfo getEquipmentGroupMethod = equipmentGroupAttribute.target;
                if (getEquipmentGroupMethod == null)
                {
                    Log.Error("Null target method for equipment group attribute.");
                    continue;
                }

                QualityEquipmentBehaviorUsageFlags equipmentBehaviorUsage = equipmentGroupAttribute.Usage & QualityEquipmentBehaviorUsageFlags.All;

                Type qualityEquipmentBehaviorType = null;
                try
                {
                    qualityEquipmentBehaviorType = getEquipmentGroupMethod.DeclaringType;

                    if (equipmentBehaviorUsage == QualityEquipmentBehaviorUsageFlags.None)
                    {
                        Log.Error($"{nameof(EquipmentGroupAssociationAttribute)} method ({qualityEquipmentBehaviorType.FullName}.{getEquipmentGroupMethod.Name}) has no usage defined.");
                        continue;
                    }

                    if (!typeof(QualityEquipmentBodyBehavior).IsAssignableFrom(qualityEquipmentBehaviorType))
                    {
                        Log.Error($"{nameof(EquipmentGroupAssociationAttribute)} method ({qualityEquipmentBehaviorType.FullName}.{getEquipmentGroupMethod.Name}) must be declared in a type that inherits from {nameof(QualityEquipmentBodyBehavior)}. Found type: {qualityEquipmentBehaviorType.FullName}");
                        continue;
                    }

                    if (!getEquipmentGroupMethod.IsStatic)
                    {
                        Log.Error($"{nameof(EquipmentGroupAssociationAttribute)} method ({qualityEquipmentBehaviorType.FullName}.{getEquipmentGroupMethod.Name}) must be static");
                        continue;
                    }

                    if (getEquipmentGroupMethod.ReturnType != typeof(EquipmentQualityGroup))
                    {
                        Log.Error($"{nameof(EquipmentGroupAssociationAttribute)} method ({qualityEquipmentBehaviorType.FullName}.{getEquipmentGroupMethod.Name}) must return {nameof(EquipmentQualityGroup)}. Found return type: {getEquipmentGroupMethod.ReturnType.FullName}");
                        continue;
                    }

                    if (getEquipmentGroupMethod.GetParameters().Length != 0)
                    {
                        Log.Error($"{nameof(EquipmentGroupAssociationAttribute)} method ({qualityEquipmentBehaviorType.FullName}.{getEquipmentGroupMethod.Name}) cannot have parameters");
                        continue;
                    }

                    EquipmentQualityGroup targetEquipmentGroup = getEquipmentGroupMethod.Invoke(null, Array.Empty<object>()) as EquipmentQualityGroup;
                    if (!targetEquipmentGroup)
                    {
                        Log.Error($"{nameof(EquipmentGroupAssociationAttribute)} method ({qualityEquipmentBehaviorType.FullName}.{getEquipmentGroupMethod.Name}) returned null");
                        continue;
                    }

                    if (targetEquipmentGroup.GroupIndex == EquipmentQualityGroupIndex.Invalid)
                    {
                        Log.Error($"{nameof(EquipmentGroupAssociationAttribute)} method ({qualityEquipmentBehaviorType.FullName}.{getEquipmentGroupMethod.Name}) returned a group that is not registered in {nameof(QualityCatalog)}.");
                        continue;
                    }

                    // Place this behavior in the lists such that we can quickly find it again just by using the full flags value as an index into an array
                    for (QualityEquipmentBehaviorUsageFlags usageFlags = (QualityEquipmentBehaviorUsageFlags)1; usageFlags <= QualityEquipmentBehaviorUsageFlags.All; usageFlags++)
                    {
                        if ((usageFlags & equipmentBehaviorUsage) != 0)
                        {
                            List<BodyBehaviorDefinition> qualityGroupBehaviorDefinitions = qualityGroupBehaviorDefinitionsByUsageLookup[(int)usageFlags - 1];
                            qualityGroupBehaviorDefinitions.Add(new BodyBehaviorDefinition(new QualityEquipmentGroupBehaviorDescription(targetEquipmentGroup.GroupIndex, equipmentGroupAttribute.AllowOffhand), qualityEquipmentBehaviorType));
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Error_NoCallerPrefix($"Failed to register quality equipment behavior for {qualityEquipmentBehaviorType?.FullName ?? "[UNRESOLVED TYPE]"} ({getEquipmentGroupMethod.Name}): {e}");
                }
            }

            Dictionary<int, FixedSizeArrayPool<QualityEquipmentBodyBehavior>> behaviorArrayPoolBySizeCache = new Dictionary<int, FixedSizeArrayPool<QualityEquipmentBodyBehavior>>(qualityGroupBehaviorDefinitionsByUsageLookup.Length);

            int numRegisteredBehaviors = 0;

            for (int i = 0; i < qualityGroupBehaviorDefinitionsByUsageLookup.Length; i++)
            {
                QualityEquipmentBehaviorUsageFlags usageFlags = (QualityEquipmentBehaviorUsageFlags)(i + 1);

                List<BodyBehaviorDefinition> qualityGroupBehaviorDefinitionsList = qualityGroupBehaviorDefinitionsByUsageLookup[i];
                BodyBehaviorDefinition[] qualityGroupBehaviorDefinitions = qualityGroupBehaviorDefinitionsList.Count > 0 ? qualityGroupBehaviorDefinitionsList.ToArray() : Array.Empty<BodyBehaviorDefinition>();

                FixedSizeArrayPool<QualityEquipmentBodyBehavior> behaviorsArrayPool = null;
                if (qualityGroupBehaviorDefinitions.Length > 0)
                {
                    if (!behaviorArrayPoolBySizeCache.TryGetValue(qualityGroupBehaviorDefinitions.Length, out behaviorsArrayPool))
                    {
                        behaviorsArrayPool = new FixedSizeArrayPool<QualityEquipmentBodyBehavior>(qualityGroupBehaviorDefinitions.Length);
                        behaviorArrayPoolBySizeCache.Add(qualityGroupBehaviorDefinitions.Length, behaviorsArrayPool);
                    }
                }

                _behaviorCollectionsLookup[i] = new BodyBehaviorCollection(qualityGroupBehaviorDefinitions, behaviorsArrayPool);
                numRegisteredBehaviors += qualityGroupBehaviorDefinitions.Length;

                Log.Debug($"({usageFlags}) behaviors: [{string.Join(", ", qualityGroupBehaviorDefinitions.Select(b => b.behaviorType.Name))}]");
            }

            Log.Debug($"Collected {numRegisteredBehaviors} quality equipment behavior type(s)");

            if (numRegisteredBehaviors > 0)
            {
                CharacterBody.onBodyStartGlobal += onBodyStartGlobal;
                CharacterBody.onBodyDestroyGlobal += onBodyDestroyGlobal;
                CharacterBody.onBodyInventoryChangedGlobal += onBodyInventoryChangedGlobal;
            }
        }

        private static QualityEquipmentBehaviorUsageFlags getBehaviorFlagsForBody(CharacterBody body)
        {
            QualityEquipmentBehaviorUsageFlags usageFlags = QualityEquipmentBehaviorUsageFlags.None;

            if (NetworkServer.active)
            {
                usageFlags |= QualityEquipmentBehaviorUsageFlags.Server;
            }

            if (NetworkClient.active)
            {
                usageFlags |= QualityEquipmentBehaviorUsageFlags.Client;
            }

            if (body && body.hasEffectiveAuthority)
            {
                usageFlags |= QualityEquipmentBehaviorUsageFlags.Authority;
            }

            return usageFlags;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int getBehaviorCollectionIndex(CharacterBody body)
        {
            return (int)getBehaviorFlagsForBody(body) - 1;
        }

        private static void onBodyStartGlobal(CharacterBody body)
        {
            // if body has an inventory OR is waiting on a master link
            if ((body.inventory || !body.masterObjectId.IsEmpty()) && !_bodyQualityBehaviorInfoLookup.ContainsKey(body))
            {
                int behaviorCollectionIndex = getBehaviorCollectionIndex(body);
                if (ArrayUtils.IsInBounds(_behaviorCollectionsLookup, behaviorCollectionIndex))
                {
                    ref readonly BodyBehaviorCollection behaviorCollection = ref _behaviorCollectionsLookup[behaviorCollectionIndex];
                    if (behaviorCollection.behaviorsArrayPool != null)
                    {
                        QualityEquipmentBodyBehavior[] qualityEquipmentBehaviors = behaviorCollection.behaviorsArrayPool.Request();
                        BodyBehaviorInfo bodyBehaviorInfo = new BodyBehaviorInfo(body, qualityEquipmentBehaviors, behaviorCollectionIndex);

                        _bodyQualityBehaviorInfoLookup.Add(body, bodyBehaviorInfo);
                        refreshBodyQualityBehaviors(bodyBehaviorInfo);
                    }
                }
            }
        }

        private static void onBodyDestroyGlobal(CharacterBody body)
        {
            if (_bodyQualityBehaviorInfoLookup.Remove(body, out BodyBehaviorInfo bodyBehaviorInfo))
            {
                for (int i = 0; i < bodyBehaviorInfo.behaviors.Length; i++)
                {
                    ref QualityEquipmentBodyBehavior buffBehavior = ref bodyBehaviorInfo.behaviors[i];
                    if (buffBehavior != null)
                    {
                        if (buffBehavior.enabled)
                        {
                            buffBehavior.Disable();
                        }

                        buffBehavior = null;
                    }
                }

                _behaviorCollectionsLookup[bodyBehaviorInfo.lookupIndex].behaviorsArrayPool?.Return(bodyBehaviorInfo.behaviors, true);
            }
        }

        private static void onBodyInventoryChangedGlobal(CharacterBody body)
        {
            if (!_bodyQualityBehaviorInfoLookup.TryGetValue(body, out BodyBehaviorInfo bodyBehaviorInfo))
            {
                return;
            }

            refreshBodyQualityBehaviors(bodyBehaviorInfo);
        }

        private static void refreshBodyQualityBehaviors(BodyBehaviorInfo bodyBehaviorInfo)
        {
            CharacterBody body = bodyBehaviorInfo?.body;
            if (body && body.inventory)
            {
                ref readonly BodyBehaviorCollection behaviorCollection = ref _behaviorCollectionsLookup[bodyBehaviorInfo.lookupIndex];

                EquipmentQualityGroupIndex currentEquipmentGroupIndex = QualityCatalog.FindEquipmentQualityGroupIndex(body.inventory.currentEquipmentIndex);
                QualityTier currentEquipmentQualityTier = body.inventory.GetActiveEquipmentQualityTier();

                for (int i = 0; i < behaviorCollection.behaviorDefinitions.Length; i++)
                {
                    ref readonly BodyBehaviorDefinition behaviorDefinition = ref behaviorCollection.behaviorDefinitions[i];
                    ref readonly QualityEquipmentGroupBehaviorDescription behaviorDescription = ref behaviorDefinition.description;

                    bool shouldHaveEquipmentBehavior =
                        (currentEquipmentQualityTier != QualityTier.None && currentEquipmentGroupIndex == behaviorDescription.equipmentGroupIndex) ||
                        (behaviorDescription.allowOffhand && body.inventory.HasAnyQualityEquipment(behaviorDescription.equipmentGroupIndex));

                    updateEquipmentBehavior(bodyBehaviorInfo, ref bodyBehaviorInfo.behaviors[i], behaviorDefinition.behaviorType, shouldHaveEquipmentBehavior);
                }
            }
            else
            {
                for (int i = 0; i < bodyBehaviorInfo.behaviors.Length; i++)
                {
                    ref QualityEquipmentBodyBehavior behavior = ref bodyBehaviorInfo.behaviors[i];
                    if (behavior != null)
                    {
                        if (behavior.enabled)
                        {
                            behavior.Disable();
                        }
                    }
                }
            }
        }

        private static void updateEquipmentBehavior(BodyBehaviorInfo bodyBehaviorInfo, ref QualityEquipmentBodyBehavior equipmentBehavior, Type qualityBehaviorType, bool shouldHaveBehavior)
        {
            bool hasBehavior = equipmentBehavior != null && equipmentBehavior.enabled;

            if (hasBehavior != shouldHaveBehavior)
            {
                if (shouldHaveBehavior)
                {
                    equipmentBehavior ??= CreateBodyBehavior(qualityBehaviorType, bodyBehaviorInfo);
                    equipmentBehavior.Enable();

                    hasBehavior = true;
                }
                else
                {
                    equipmentBehavior.Disable();

                    hasBehavior = false;
                }
            }
        }

        public readonly struct QualityEquipmentGroupBehaviorDescription
        {
            public readonly EquipmentQualityGroupIndex equipmentGroupIndex;

            public readonly bool allowOffhand;

            public QualityEquipmentGroupBehaviorDescription(EquipmentQualityGroupIndex equipmentGroupIndex, bool allowOffhand)
            {
                this.equipmentGroupIndex = equipmentGroupIndex;
                this.allowOffhand = allowOffhand;
            }
        }

        [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
        protected sealed class EquipmentGroupAssociationAttribute : SearchableAttribute
        {
            public new MethodInfo target => base.target as MethodInfo;

            public QualityEquipmentBehaviorUsageFlags Usage { get; }

            public bool AllowOffhand { get; set; }

            public EquipmentGroupAssociationAttribute(QualityEquipmentBehaviorUsageFlags usage)
            {
                Usage = usage;
            }
        }

        [Flags]
        public enum QualityEquipmentBehaviorUsageFlags : byte
        {
            None = 0,
            Server = 1 << 0,
            Client = 1 << 1,
            Authority = 1 << 2,
            All = Server | Client | Authority,
        }
    }
}
