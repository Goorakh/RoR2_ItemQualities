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

namespace ItemQualities.Items
{
    public abstract class QualityItemBodyBehavior : BaseBodyBehavior<QualityItemBodyBehavior, ItemQualityGroupIndex>
    {
        private static readonly BodyBehaviorCollection[] _behaviorCollectionsLookup = new BodyBehaviorCollection[(int)QualityItemBehaviorUsageFlags.All];

        private static readonly Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo> _bodyQualityBehaviorInfoLookup = new Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo>();

        private ItemQualityCounts _stacks;
        public ref readonly ItemQualityCounts stacks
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
            Span<List<BodyBehaviorDefinition>> qualityGroupBehaviorDefinitionsByUsageLookup = new List<BodyBehaviorDefinition>[(int)QualityItemBehaviorUsageFlags.All];
            foreach (ref List<BodyBehaviorDefinition> qualityGroupBehaviorDefinitions in qualityGroupBehaviorDefinitionsByUsageLookup)
            {
                qualityGroupBehaviorDefinitions = new List<BodyBehaviorDefinition>();
            }

            foreach (ItemGroupAssociationAttribute itemGroupAttribute in SearchableAttribute.GetInstances<ItemGroupAssociationAttribute>()
                                                                                            .OfType<ItemGroupAssociationAttribute>())
            {
                MethodInfo getItemGroupMethod = itemGroupAttribute.target;
                if (getItemGroupMethod == null)
                {
                    Log.Error("Null target method for item group attribute.");
                    continue;
                }

                QualityItemBehaviorUsageFlags itemBehaviorUsage = itemGroupAttribute.Usage & QualityItemBehaviorUsageFlags.All;

                Type qualityItemBehaviorType = null;
                try
                {
                    qualityItemBehaviorType = getItemGroupMethod.DeclaringType;

                    if (itemBehaviorUsage == QualityItemBehaviorUsageFlags.None)
                    {
                        Log.Error($"{nameof(ItemGroupAssociationAttribute)} method ({qualityItemBehaviorType.FullName}.{getItemGroupMethod.Name}) has no usage defined.");
                        continue;
                    }

                    if (!typeof(QualityItemBodyBehavior).IsAssignableFrom(qualityItemBehaviorType))
                    {
                        Log.Error($"{nameof(ItemGroupAssociationAttribute)} method ({qualityItemBehaviorType.FullName}.{getItemGroupMethod.Name}) must be declared in a type that inherits from {nameof(QualityItemBodyBehavior)}. Found type: {qualityItemBehaviorType.FullName}");
                        continue;
                    }

                    if (!getItemGroupMethod.IsStatic)
                    {
                        Log.Error($"{nameof(ItemGroupAssociationAttribute)} method ({qualityItemBehaviorType.FullName}.{getItemGroupMethod.Name}) must be static");
                        continue;
                    }

                    if (getItemGroupMethod.ReturnType != typeof(ItemQualityGroup))
                    {
                        Log.Error($"{nameof(ItemGroupAssociationAttribute)} method ({qualityItemBehaviorType.FullName}.{getItemGroupMethod.Name}) must return {nameof(ItemQualityGroup)}. Found return type: {getItemGroupMethod.ReturnType.FullName}");
                        continue;
                    }

                    if (getItemGroupMethod.GetParameters().Length != 0)
                    {
                        Log.Error($"{nameof(ItemGroupAssociationAttribute)} method ({qualityItemBehaviorType.FullName}.{getItemGroupMethod.Name}) cannot have parameters");
                        continue;
                    }

                    ItemQualityGroup targetItemGroup = getItemGroupMethod.Invoke(null, Array.Empty<object>()) as ItemQualityGroup;
                    if (!targetItemGroup)
                    {
                        Log.Error($"{nameof(ItemGroupAssociationAttribute)} method ({qualityItemBehaviorType.FullName}.{getItemGroupMethod.Name}) returned null");
                        continue;
                    }

                    if (targetItemGroup.GroupIndex == ItemQualityGroupIndex.Invalid)
                    {
                        Log.Error($"{nameof(ItemGroupAssociationAttribute)} method ({qualityItemBehaviorType.FullName}.{getItemGroupMethod.Name}) returned a group that is not registered in {nameof(QualityCatalog)}.");
                        continue;
                    }

                    // Place this behavior in the lists such that we can quickly find it again just by using the full flags value as an index into an array
                    for (QualityItemBehaviorUsageFlags usageFlags = (QualityItemBehaviorUsageFlags)1; usageFlags <= QualityItemBehaviorUsageFlags.All; usageFlags++)
                    {
                        if ((usageFlags & itemBehaviorUsage) != 0)
                        {
                            List<BodyBehaviorDefinition> qualityGroupBehaviorDefinitions = qualityGroupBehaviorDefinitionsByUsageLookup[(int)usageFlags - 1];
                            qualityGroupBehaviorDefinitions.Add(new BodyBehaviorDefinition(targetItemGroup.GroupIndex, qualityItemBehaviorType));
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Error_NoCallerPrefix($"Failed to register quality item behavior for {qualityItemBehaviorType?.FullName ?? "[UNRESOLVED TYPE]"} ({getItemGroupMethod.Name}): {e}");
                }
            }

            Dictionary<int, FixedSizeArrayPool<QualityItemBodyBehavior>> behaviorArrayPoolBySizeCache = new Dictionary<int, FixedSizeArrayPool<QualityItemBodyBehavior>>(qualityGroupBehaviorDefinitionsByUsageLookup.Length);

            int numRegisteredBehaviors = 0;

            for (int i = 0; i < qualityGroupBehaviorDefinitionsByUsageLookup.Length; i++)
            {
                QualityItemBehaviorUsageFlags usageFlags = (QualityItemBehaviorUsageFlags)(i + 1);

                List<BodyBehaviorDefinition> qualityGroupBehaviorDefinitionsList = qualityGroupBehaviorDefinitionsByUsageLookup[i];
                BodyBehaviorDefinition[] qualityGroupBehaviorDefinitions = qualityGroupBehaviorDefinitionsList.Count > 0 ? qualityGroupBehaviorDefinitionsList.ToArray() : Array.Empty<BodyBehaviorDefinition>();

                FixedSizeArrayPool<QualityItemBodyBehavior> behaviorsArrayPool = null;
                if (qualityGroupBehaviorDefinitions.Length > 0)
                {
                    if (!behaviorArrayPoolBySizeCache.TryGetValue(qualityGroupBehaviorDefinitions.Length, out behaviorsArrayPool))
                    {
                        behaviorsArrayPool = new FixedSizeArrayPool<QualityItemBodyBehavior>(qualityGroupBehaviorDefinitions.Length);
                        behaviorArrayPoolBySizeCache.Add(qualityGroupBehaviorDefinitions.Length, behaviorsArrayPool);
                    }
                }

                _behaviorCollectionsLookup[i] = new BodyBehaviorCollection(qualityGroupBehaviorDefinitions, behaviorsArrayPool);
                numRegisteredBehaviors += qualityGroupBehaviorDefinitions.Length;

                Log.Debug($"({usageFlags}) behaviors: [{string.Join(", ", qualityGroupBehaviorDefinitions.Select(b => b.behaviorType.Name))}]");
            }

            Log.Debug($"Collected {numRegisteredBehaviors} quality item behavior type(s)");

            if (numRegisteredBehaviors > 0)
            {
                CharacterBody.onBodyStartGlobal += onBodyStartGlobal;
                CharacterBody.onBodyDestroyGlobal += onBodyDestroyGlobal;
                CharacterBody.onBodyInventoryChangedGlobal += onBodyInventoryChangedGlobal;
            }
        }

        public static bool TryGetBehavior<T>(CharacterBody body, out T behavior)
            where T : QualityItemBodyBehavior
        {
            if (_bodyQualityBehaviorInfoLookup.TryGetValue(body, out BodyBehaviorInfo bodyBehaviorInfo))
            {
                foreach (QualityItemBodyBehavior bodyBehavior in bodyBehaviorInfo.behaviors)
                {
                    if (bodyBehavior is T bodyBehaviorT && bodyBehaviorT.enabled)
                    {
                        behavior = bodyBehaviorT;
                        return true;
                    }
                }
            }

            behavior = null;
            return false;
        }

        private static QualityItemBehaviorUsageFlags getBehaviorFlagsForBody(CharacterBody body)
        {
            QualityItemBehaviorUsageFlags usageFlags = QualityItemBehaviorUsageFlags.None;

            if (NetworkServer.active)
            {
                usageFlags |= QualityItemBehaviorUsageFlags.Server;
            }

            if (NetworkClient.active)
            {
                usageFlags |= QualityItemBehaviorUsageFlags.Client;
            }

            if (body && body.hasEffectiveAuthority)
            {
                usageFlags |= QualityItemBehaviorUsageFlags.Authority;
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
                        QualityItemBodyBehavior[] qualityItemBehaviors = behaviorCollection.behaviorsArrayPool.Request();
                        BodyBehaviorInfo bodyBehaviorInfo = new BodyBehaviorInfo(body, qualityItemBehaviors, behaviorCollectionIndex);

                        _bodyQualityBehaviorInfoLookup.Add(body, bodyBehaviorInfo);
                        refreshBodyQualityBehaviors(bodyBehaviorInfo);
                    }
                }
            }
        }

        private static void onBodyDestroyGlobal(CharacterBody body)
        {
            if (_bodyQualityBehaviorInfoLookup.Remove(body, out BodyBehaviorInfo behaviorInfo))
            {
                for (int i = 0; i < behaviorInfo.behaviors.Length; i++)
                {
                    ref QualityItemBodyBehavior behavior = ref behaviorInfo.behaviors[i];
                    if (behavior != null)
                    {
                        if (behavior.enabled)
                        {
                            behavior.Disable();
                        }

                        behavior = null;
                    }
                }

                _behaviorCollectionsLookup[behaviorInfo.lookupIndex].behaviorsArrayPool?.Return(behaviorInfo.behaviors, true);
            }
        }

        private static void onBodyInventoryChangedGlobal(CharacterBody body)
        {
            if (!_bodyQualityBehaviorInfoLookup.TryGetValue(body, out BodyBehaviorInfo behaviorInfo))
            {
                return;
            }

            refreshBodyQualityBehaviors(behaviorInfo);
        }

        private static void refreshBodyQualityBehaviors(BodyBehaviorInfo bodyBehaviorInfo)
        {
            CharacterBody body = bodyBehaviorInfo.body;
            if (body && body.inventory)
            {
                ref readonly BodyBehaviorCollection behaviorCollection = ref _behaviorCollectionsLookup[bodyBehaviorInfo.lookupIndex];

                for (int i = 0; i < behaviorCollection.behaviorDefinitions.Length; i++)
                {
                    ref readonly BodyBehaviorDefinition behaviorDefinition = ref behaviorCollection.behaviorDefinitions[i];

                    updateItemStacks(bodyBehaviorInfo, ref bodyBehaviorInfo.behaviors[i], behaviorDefinition.behaviorType, body.inventory.GetItemCountsEffective(behaviorDefinition.description));
                }
            }
            else
            {
                for (int i = 0; i < bodyBehaviorInfo.behaviors.Length; i++)
                {
                    ref QualityItemBodyBehavior behavior = ref bodyBehaviorInfo.behaviors[i];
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

        private static void updateItemStacks(BodyBehaviorInfo bodyBehaviorInfo, ref QualityItemBodyBehavior itemBehavior, Type qualityBehaviorType, in ItemQualityCounts itemCounts)
        {
            bool hasBehavior = itemBehavior != null && itemBehavior.enabled;
            bool shouldHaveBehavior = itemCounts.TotalQualityCount > 0;

            if (hasBehavior != shouldHaveBehavior)
            {
                if (shouldHaveBehavior)
                {
                    itemBehavior ??= CreateBodyBehavior(qualityBehaviorType, bodyBehaviorInfo);
                    itemBehavior._stacks = itemCounts;
                    itemBehavior.Enable();

                    hasBehavior = true;
                }
                else
                {
                    itemBehavior.Disable();

                    hasBehavior = false;
                }
            }
            else if (hasBehavior && itemBehavior._stacks != itemCounts)
            {
                itemBehavior._stacks = itemCounts;
                itemBehavior.OnStacksChanged();
            }
        }

        [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
        protected sealed class ItemGroupAssociationAttribute : SearchableAttribute
        {
            public new MethodInfo target => base.target as MethodInfo;

            public QualityItemBehaviorUsageFlags Usage { get; }

            public ItemGroupAssociationAttribute(QualityItemBehaviorUsageFlags usage)
            {
                Usage = usage;
            }
        }

        [Flags]
        protected enum QualityItemBehaviorUsageFlags : byte
        {
            None = 0,
            Server = 1 << 0,
            Client = 1 << 1,
            Authority = 1 << 2,
            All = Server | Client | Authority,
        }
    }
}
