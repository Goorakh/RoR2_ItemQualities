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

namespace ItemQualities.Buffs
{
    public abstract class QualityBuffBodyBehavior : BaseBodyBehavior<QualityBuffBodyBehavior, BuffQualityGroupIndex>
    {
        private static BuffIndex[] _allBuffsToCheck = Array.Empty<BuffIndex>();

        private static readonly BodyBehaviorCollection[] _behaviorCollectionsLookup = new BodyBehaviorCollection[(int)QualityBuffBehaviorUsageFlags.All];

        private static readonly Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo> _bodyQualityBehaviorInfoLookup = new Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo>();

        private BuffQualityCounts _stacks;
        protected ref readonly BuffQualityCounts stacks
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref _stacks;
        }

        protected virtual void OnStacksChanged()
        {
        }

        [SystemInitializer(typeof(QualityCatalog))]
        private static void Init()
        {
            Span<List<BodyBehaviorDefinition>> qualityGroupBehaviorDefinitionsByUsageLookup = new List<BodyBehaviorDefinition>[(int)QualityBuffBehaviorUsageFlags.All];
            foreach (ref List<BodyBehaviorDefinition> qualityGroupBehaviorDefinitions in qualityGroupBehaviorDefinitionsByUsageLookup)
            {
                qualityGroupBehaviorDefinitions = new List<BodyBehaviorDefinition>();
            }

            foreach (BuffGroupAssociationAttribute buffGroupAttribute in SearchableAttribute.GetInstances<BuffGroupAssociationAttribute>()
                                                                                            .OfType<BuffGroupAssociationAttribute>())
            {
                MethodInfo getBuffGroupMethod = buffGroupAttribute.target;
                if (getBuffGroupMethod == null)
                {
                    Log.Error("Null target method for buff group attribute.");
                    continue;
                }

                QualityBuffBehaviorUsageFlags buffBehaviorUsage = buffGroupAttribute.Usage & QualityBuffBehaviorUsageFlags.All;

                Type qualityBuffBehaviorType = null;
                try
                {
                    qualityBuffBehaviorType = getBuffGroupMethod.DeclaringType;

                    if (buffBehaviorUsage == QualityBuffBehaviorUsageFlags.None)
                    {
                        Log.Error($"{nameof(BuffGroupAssociationAttribute)} method ({qualityBuffBehaviorType.FullName}.{getBuffGroupMethod.Name}) has no usage defined.");
                        continue;
                    }

                    if (!typeof(QualityBuffBodyBehavior).IsAssignableFrom(qualityBuffBehaviorType))
                    {
                        Log.Error($"{nameof(BuffGroupAssociationAttribute)} method ({qualityBuffBehaviorType.FullName}.{getBuffGroupMethod.Name}) must be declared in a type that inherits from {nameof(QualityBuffBodyBehavior)}. Found type: {qualityBuffBehaviorType.FullName}");
                        continue;
                    }

                    if (!getBuffGroupMethod.IsStatic)
                    {
                        Log.Error($"{nameof(BuffGroupAssociationAttribute)} method ({qualityBuffBehaviorType.FullName}.{getBuffGroupMethod.Name}) must be static");
                        continue;
                    }

                    if (getBuffGroupMethod.ReturnType != typeof(BuffQualityGroup))
                    {
                        Log.Error($"{nameof(BuffGroupAssociationAttribute)} method ({qualityBuffBehaviorType.FullName}.{getBuffGroupMethod.Name}) must return {nameof(BuffQualityGroup)}. Found return type: {getBuffGroupMethod.ReturnType.FullName}");
                        continue;
                    }

                    if (getBuffGroupMethod.GetParameters().Length != 0)
                    {
                        Log.Error($"{nameof(BuffGroupAssociationAttribute)} method ({qualityBuffBehaviorType.FullName}.{getBuffGroupMethod.Name}) cannot have parameters");
                        continue;
                    }

                    BuffQualityGroup targetBuffGroup = getBuffGroupMethod.Invoke(null, Array.Empty<object>()) as BuffQualityGroup;
                    if (!targetBuffGroup)
                    {
                        Log.Error($"{nameof(BuffGroupAssociationAttribute)} method ({qualityBuffBehaviorType.FullName}.{getBuffGroupMethod.Name}) returned null");
                        continue;
                    }

                    if (targetBuffGroup.GroupIndex == BuffQualityGroupIndex.Invalid)
                    {
                        Log.Error($"{nameof(BuffGroupAssociationAttribute)} method ({qualityBuffBehaviorType.FullName}.{getBuffGroupMethod.Name}) returned a group that is not registered in {nameof(QualityCatalog)}.");
                        continue;
                    }

                    // Place this behavior in the lists such that we can quickly find it again just by using the full flags value as an index into an array
                    for (QualityBuffBehaviorUsageFlags usageFlags = (QualityBuffBehaviorUsageFlags)1; usageFlags <= QualityBuffBehaviorUsageFlags.All; usageFlags++)
                    {
                        if ((usageFlags & buffBehaviorUsage) != 0)
                        {
                            List<BodyBehaviorDefinition> qualityGroupBehaviorDefinitions = qualityGroupBehaviorDefinitionsByUsageLookup[(int)usageFlags - 1];
                            qualityGroupBehaviorDefinitions.Add(new BodyBehaviorDefinition(targetBuffGroup.GroupIndex, qualityBuffBehaviorType));
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Error_NoCallerPrefix($"Failed to register quality buff behavior for {qualityBuffBehaviorType?.FullName ?? "[UNRESOLVED TYPE]"} ({getBuffGroupMethod.Name}): {e}");
                }
            }

            Dictionary<int, FixedSizeArrayPool<QualityBuffBodyBehavior>> behaviorArrayPoolBySizeCache = new Dictionary<int, FixedSizeArrayPool<QualityBuffBodyBehavior>>(qualityGroupBehaviorDefinitionsByUsageLookup.Length);

            HashSet<BuffIndex> allBuffsToCheck = new HashSet<BuffIndex>(BuffCatalog.buffCount);

            int numRegisteredBehaviors = 0;

            for (int i = 0; i < qualityGroupBehaviorDefinitionsByUsageLookup.Length; i++)
            {
                QualityBuffBehaviorUsageFlags usageFlags = (QualityBuffBehaviorUsageFlags)(i + 1);

                List<BodyBehaviorDefinition> qualityGroupBehaviorDefinitionsList = qualityGroupBehaviorDefinitionsByUsageLookup[i];
                BodyBehaviorDefinition[] qualityGroupBehaviorDefinitions = qualityGroupBehaviorDefinitionsList.Count > 0 ? qualityGroupBehaviorDefinitionsList.ToArray() : Array.Empty<BodyBehaviorDefinition>();

                FixedSizeArrayPool<QualityBuffBodyBehavior> behaviorsArrayPool = null;
                if (qualityGroupBehaviorDefinitions.Length > 0)
                {
                    if (!behaviorArrayPoolBySizeCache.TryGetValue(qualityGroupBehaviorDefinitions.Length, out behaviorsArrayPool))
                    {
                        behaviorsArrayPool = new FixedSizeArrayPool<QualityBuffBodyBehavior>(qualityGroupBehaviorDefinitions.Length);
                        behaviorArrayPoolBySizeCache.Add(qualityGroupBehaviorDefinitions.Length, behaviorsArrayPool);
                    }

                    Array.Sort(qualityGroupBehaviorDefinitions, (x, y) => x.description - y.description);
                }

                _behaviorCollectionsLookup[i] = new BodyBehaviorCollection(qualityGroupBehaviorDefinitions, behaviorsArrayPool);
                numRegisteredBehaviors += qualityGroupBehaviorDefinitions.Length;

                foreach (BodyBehaviorDefinition behaviorDefinition in qualityGroupBehaviorDefinitions)
                {
                    BuffQualityGroup buffGroup = QualityCatalog.GetBuffQualityGroup(behaviorDefinition.description);

                    for (QualityTier qualityTier = 0; qualityTier < QualityTier.Count; qualityTier++)
                    {
                        BuffIndex buffIndex = buffGroup.GetBuffIndex(qualityTier);
                        if (buffIndex != BuffIndex.None)
                        {
                            allBuffsToCheck.Add(buffIndex);
                        }
                    }
                }

                Log.Debug($"({usageFlags}) behaviors: [{string.Join(", ", qualityGroupBehaviorDefinitions.Select(b => b.behaviorType.Name))}]");
            }

            Log.Debug($"Collected {numRegisteredBehaviors} quality buff behavior type(s)");

            if (numRegisteredBehaviors > 0)
            {
                CharacterBody.onBodyStartGlobal += onBodyStartGlobal;
                CharacterBody.onBodyDestroyGlobal += onBodyDestroyGlobal;
                BuffHooks.OnBodyBuffCountChangedGlobal += onBodyBuffCountChangedGlobal;
            }

            if (allBuffsToCheck.Count > 0)
            {
                _allBuffsToCheck = allBuffsToCheck.ToArray();
                Array.Sort(_allBuffsToCheck);
            }
        }

        private static QualityBuffBehaviorUsageFlags getBehaviorFlagsForBody(CharacterBody body)
        {
            QualityBuffBehaviorUsageFlags usageFlags = QualityBuffBehaviorUsageFlags.None;

            if (NetworkServer.active)
            {
                usageFlags |= QualityBuffBehaviorUsageFlags.Server;
            }

            if (NetworkClient.active)
            {
                usageFlags |= QualityBuffBehaviorUsageFlags.Client;
            }

            if (body && body.hasEffectiveAuthority)
            {
                usageFlags |= QualityBuffBehaviorUsageFlags.Authority;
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
            if (!_bodyQualityBehaviorInfoLookup.ContainsKey(body))
            {
                int behaviorCollectionIndex = getBehaviorCollectionIndex(body);
                if (ArrayUtils.IsInBounds(_behaviorCollectionsLookup, behaviorCollectionIndex))
                {
                    ref readonly BodyBehaviorCollection behaviorCollection = ref _behaviorCollectionsLookup[behaviorCollectionIndex];
                    if (behaviorCollection.behaviorsArrayPool != null)
                    {
                        QualityBuffBodyBehavior[] qualityBuffBehaviors = behaviorCollection.behaviorsArrayPool.Request();
                        BodyBehaviorInfo bodyBehaviorInfo = new BodyBehaviorInfo(body, qualityBuffBehaviors, behaviorCollectionIndex);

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
                    ref QualityBuffBodyBehavior buffBehavior = ref bodyBehaviorInfo.behaviors[i];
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

        private static void onBodyBuffCountChangedGlobal(CharacterBody body, BuffIndex buffIndex, int newCount)
        {
            if (Array.BinarySearch(_allBuffsToCheck, buffIndex) < 0)
            {
                // Early out if this buff has no behaviors associated with it
                return;
            }

            BuffQualityGroupIndex buffGroupIndex = QualityCatalog.FindBuffQualityGroupIndex(buffIndex);
            if (buffGroupIndex == BuffQualityGroupIndex.Invalid)
            {
                return;
            }

            if (_bodyQualityBehaviorInfoLookup.TryGetValue(body, out BodyBehaviorInfo bodyBehaviorInfo))
            {
                ref readonly BodyBehaviorCollection behaviorCollection = ref _behaviorCollectionsLookup[bodyBehaviorInfo.lookupIndex];
                ReadOnlySpan<BodyBehaviorDefinition> behaviorDefinitions = behaviorCollection.behaviorDefinitions.AsSpan();
                int behaviorIndex = behaviorDefinitions.BinarySearch(new BehaviorDescriptionCompareHelper(buffGroupIndex));
                if (behaviorIndex >= 0)
                {
                    refreshBodyBuffBehavior(bodyBehaviorInfo, ref bodyBehaviorInfo.behaviors[behaviorIndex], behaviorDefinitions[behaviorIndex]);
                }

                // If behaviorIndex is not found, then that means this buff has no behavior on the body's current usage context, so there is nothing to do
            }
        }

        private static void refreshBodyQualityBehaviors(BodyBehaviorInfo bodyBehaviorInfo)
        {
            if (bodyBehaviorInfo?.body)
            {
                ref readonly BodyBehaviorCollection behaviorCollection = ref _behaviorCollectionsLookup[bodyBehaviorInfo.lookupIndex];

                for (int i = 0; i < behaviorCollection.behaviorDefinitions.Length; i++)
                {
                    ref readonly BodyBehaviorDefinition behaviorDefinition = ref behaviorCollection.behaviorDefinitions[i];

                    refreshBodyBuffBehavior(bodyBehaviorInfo, ref bodyBehaviorInfo.behaviors[i], behaviorDefinition);
                }
            }
            else
            {
                for (int i = 0; i < bodyBehaviorInfo.behaviors.Length; i++)
                {
                    ref QualityBuffBodyBehavior behavior = ref bodyBehaviorInfo.behaviors[i];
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

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void refreshBodyBuffBehavior(BodyBehaviorInfo bodyBehaviorInfo, ref QualityBuffBodyBehavior buffBehavior, in BodyBehaviorDefinition behaviorDefinition)
        {
            updateBuffStacks(bodyBehaviorInfo, ref buffBehavior, behaviorDefinition.behaviorType, bodyBehaviorInfo.body.GetBuffCounts(behaviorDefinition.description));
        }

        private static void updateBuffStacks(BodyBehaviorInfo bodyBehaviorInfo, ref QualityBuffBodyBehavior buffBehavior, Type qualityBehaviorType, in BuffQualityCounts buffCounts)
        {
            bool hasBehavior = buffBehavior != null && buffBehavior.enabled;
            bool shouldHaveBehavior = buffCounts.TotalQualityCount > 0;

            if (hasBehavior != shouldHaveBehavior)
            {
                if (shouldHaveBehavior)
                {
                    buffBehavior ??= CreateBodyBehavior(qualityBehaviorType, bodyBehaviorInfo);
                    buffBehavior._stacks = buffCounts;

                    buffBehavior.Enable();

                    hasBehavior = true;
                }
                else
                {
                    buffBehavior.Disable();

                    hasBehavior = false;
                }
            }
            else if (hasBehavior && buffBehavior._stacks != buffCounts)
            {
                buffBehavior._stacks = buffCounts;
                buffBehavior.OnStacksChanged();
            }
        }

        private readonly struct BehaviorDescriptionCompareHelper : IComparable<BodyBehaviorDefinition>
        {
            public readonly BuffQualityGroupIndex buffGroupIndex;

            public BehaviorDescriptionCompareHelper(BuffQualityGroupIndex buffGroupIndex)
            {
                this.buffGroupIndex = buffGroupIndex;
            }

            public int CompareTo(BodyBehaviorDefinition other)
            {
                return buffGroupIndex - other.description;
            }
        }

        [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
        protected sealed class BuffGroupAssociationAttribute : SearchableAttribute
        {
            public new MethodInfo target => base.target as MethodInfo;

            public QualityBuffBehaviorUsageFlags Usage { get; }

            public BuffGroupAssociationAttribute(QualityBuffBehaviorUsageFlags usage)
            {
                Usage = usage;
            }
        }

        [Flags]
        public enum QualityBuffBehaviorUsageFlags : byte
        {
            None = 0,
            Server = 1 << 0,
            Client = 1 << 1,
            Authority = 1 << 2,
            All = Server | Client | Authority,
        }
    }
}
