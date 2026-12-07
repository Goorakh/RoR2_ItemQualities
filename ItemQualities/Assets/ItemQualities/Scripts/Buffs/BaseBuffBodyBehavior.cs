using HG;
using HG.Reflection;
using RoR2;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine.Networking;

namespace ItemQualities.Buffs
{
    internal abstract class BaseBuffBodyBehavior : BaseBodyBehavior<BaseBuffBodyBehavior, BuffIndex>
    {
        private static BuffIndex[] allBuffsToCheck = Array.Empty<BuffIndex>();

        protected static readonly BodyBehaviorCollection[] behaviorCollectionsLookup = new BodyBehaviorCollection[(int)BuffBehaviorUsageFlags.All];

        protected static readonly Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo> bodyBehaviorInfoLookup = new Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo>();

        protected int buffCount { get; private set; }

        protected virtual void OnBuffCountChanged()
        {
        }

        [SystemInitializer(typeof(BuffCatalog))]
        private static void Init()
        {
            Span<List<BodyBehaviorDefinition>> buffBehaviorDefinitionsByUsageLookup = new List<BodyBehaviorDefinition>[(int)BuffBehaviorUsageFlags.All];
            foreach (ref List<BodyBehaviorDefinition> buffBehaviorsDescriptions in buffBehaviorDefinitionsByUsageLookup)
            {
                buffBehaviorsDescriptions = new List<BodyBehaviorDefinition>();
            }

            foreach (BuffAssociationAttribute buffGroupAttribute in SearchableAttribute.GetInstances<BuffAssociationAttribute>()
                                                                                       .OfType<BuffAssociationAttribute>())
            {
                MethodInfo getBuffMethod = buffGroupAttribute.target;
                if (getBuffMethod == null)
                {
                    Log.Error("Null target method for buff association attribute.");
                    continue;
                }

                BuffBehaviorUsageFlags buffBehaviorUsage = buffGroupAttribute.Usage & BuffBehaviorUsageFlags.All;

                Type buffBehaviorType = null;
                try
                {
                    buffBehaviorType = getBuffMethod.DeclaringType;

                    if (buffBehaviorUsage == BuffBehaviorUsageFlags.None)
                    {
                        Log.Error($"{nameof(BuffAssociationAttribute)} method ({buffBehaviorType.FullName}.{getBuffMethod.Name}) has no usage defined.");
                        continue;
                    }

                    if (!typeof(BaseBuffBodyBehavior).IsAssignableFrom(buffBehaviorType))
                    {
                        Log.Error($"{nameof(BuffAssociationAttribute)} method ({buffBehaviorType.FullName}.{getBuffMethod.Name}) must be declared in a type that inherits from {nameof(BaseBuffBodyBehavior)}. Found type: {buffBehaviorType.FullName}");
                        continue;
                    }

                    if (!getBuffMethod.IsStatic)
                    {
                        Log.Error($"{nameof(BuffAssociationAttribute)} method ({buffBehaviorType.FullName}.{getBuffMethod.Name}) must be static");
                        continue;
                    }

                    if (getBuffMethod.ReturnType != typeof(BuffDef))
                    {
                        Log.Error($"{nameof(BuffAssociationAttribute)} method ({buffBehaviorType.FullName}.{getBuffMethod.Name}) must return {nameof(BuffDef)}. Found return type: {getBuffMethod.ReturnType.FullName}");
                        continue;
                    }

                    if (getBuffMethod.GetParameters().Length != 0)
                    {
                        Log.Error($"{nameof(BuffAssociationAttribute)} method ({buffBehaviorType.FullName}.{getBuffMethod.Name}) cannot have parameters");
                        continue;
                    }

                    BuffDef targetBuff = getBuffMethod.Invoke(null, Array.Empty<object>()) as BuffDef;
                    if (!targetBuff)
                    {
                        Log.Error($"{nameof(BuffAssociationAttribute)} method ({buffBehaviorType.FullName}.{getBuffMethod.Name}) returned null");
                        continue;
                    }

                    if (targetBuff.buffIndex == BuffIndex.None)
                    {
                        Log.Error($"{nameof(BuffAssociationAttribute)} method ({buffBehaviorType.FullName}.{getBuffMethod.Name}) returned a buff that is not registered in a catalog.");
                        continue;
                    }

                    // Place this behavior in the lists such that we can quickly find it again just by using the full flags value as an index into an array
                    for (BuffBehaviorUsageFlags usageFlags = (BuffBehaviorUsageFlags)1; usageFlags <= BuffBehaviorUsageFlags.All; usageFlags++)
                    {
                        if ((usageFlags & buffBehaviorUsage) != 0)
                        {
                            List<BodyBehaviorDefinition> buffBehaviorDefinitions = buffBehaviorDefinitionsByUsageLookup[(int)usageFlags - 1];
                            buffBehaviorDefinitions.Add(new BodyBehaviorDefinition(targetBuff.buffIndex, buffBehaviorType));
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Error_NoCallerPrefix($"Failed to register buff behavior for {buffBehaviorType?.FullName ?? "[UNRESOLVED TYPE]"} ({getBuffMethod.Name}): {e}");
                }
            }

            Dictionary<int, FixedSizeArrayPool<BaseBuffBodyBehavior>> behaviorArrayPoolBySizeCache = new Dictionary<int, FixedSizeArrayPool<BaseBuffBodyBehavior>>(buffBehaviorDefinitionsByUsageLookup.Length);

            HashSet<BuffIndex> allBuffsWithBehaviors = new HashSet<BuffIndex>(BuffCatalog.buffCount);

            int numRegisteredBehaviors = 0;

            for (int i = 0; i < buffBehaviorDefinitionsByUsageLookup.Length; i++)
            {
                BuffBehaviorUsageFlags usageFlags = (BuffBehaviorUsageFlags)(i + 1);

                List<BodyBehaviorDefinition> buffBehaviorDefinitionsList = buffBehaviorDefinitionsByUsageLookup[i];
                BodyBehaviorDefinition[] buffBehaviorDefinitions = buffBehaviorDefinitionsList.Count > 0 ? buffBehaviorDefinitionsList.ToArray() : Array.Empty<BodyBehaviorDefinition>();

                FixedSizeArrayPool<BaseBuffBodyBehavior> behaviorsArrayPool = null;
                if (buffBehaviorDefinitions.Length > 0)
                {
                    if (!behaviorArrayPoolBySizeCache.TryGetValue(buffBehaviorDefinitions.Length, out behaviorsArrayPool))
                    {
                        behaviorsArrayPool = new FixedSizeArrayPool<BaseBuffBodyBehavior>(buffBehaviorDefinitions.Length);
                        behaviorArrayPoolBySizeCache.Add(buffBehaviorDefinitions.Length, behaviorsArrayPool);
                    }

                    Array.Sort(buffBehaviorDefinitions, (x, y) => x.description - y.description);
                }

                behaviorCollectionsLookup[i] = new BodyBehaviorCollection(buffBehaviorDefinitions, behaviorsArrayPool);
                numRegisteredBehaviors += buffBehaviorDefinitions.Length;

                foreach (BodyBehaviorDefinition behaviorDefinition in buffBehaviorDefinitions)
                {
                    allBuffsWithBehaviors.Add(behaviorDefinition.description);
                }

                Log.Debug($"({usageFlags}) behaviors: [{string.Join(", ", buffBehaviorDefinitions.Select(b => b.behaviorType.Name))}]");
            }

            Log.Debug($"Collected {numRegisteredBehaviors} buff behavior type(s)");

            if (numRegisteredBehaviors > 0)
            {
                CharacterBody.onBodyStartGlobal += onBodyStartGlobal;
                CharacterBody.onBodyDestroyGlobal += onBodyDestroyGlobal;
                BuffHooks.OnBodyBuffCountChangedGlobal += onBodyBuffCountChangedGlobal;
            }

            if (allBuffsWithBehaviors.Count > 0)
            {
                allBuffsToCheck = allBuffsWithBehaviors.ToArray();
                Array.Sort(allBuffsToCheck);
            }
        }

        private static BuffBehaviorUsageFlags getBehaviorFlagsForBody(CharacterBody body)
        {
            BuffBehaviorUsageFlags usageFlags = BuffBehaviorUsageFlags.None;

            if (NetworkServer.active)
            {
                usageFlags |= BuffBehaviorUsageFlags.Server;
            }

            if (NetworkClient.active)
            {
                usageFlags |= BuffBehaviorUsageFlags.Client;
            }

            if (body && body.hasEffectiveAuthority)
            {
                usageFlags |= BuffBehaviorUsageFlags.Authority;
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
            if (!bodyBehaviorInfoLookup.ContainsKey(body))
            {
                int behaviorCollectionIndex = getBehaviorCollectionIndex(body);
                if (ArrayUtils.IsInBounds(behaviorCollectionsLookup, behaviorCollectionIndex))
                {
                    ref readonly BodyBehaviorCollection behaviorCollection = ref behaviorCollectionsLookup[behaviorCollectionIndex];
                    if (behaviorCollection.behaviorsArrayPool != null)
                    {
                        BaseBuffBodyBehavior[] buffBehaviors = behaviorCollection.behaviorsArrayPool.Request();
                        BodyBehaviorInfo bodyBehaviorInfo = new BodyBehaviorInfo(body, buffBehaviors, behaviorCollectionIndex);

                        bodyBehaviorInfoLookup.Add(body, bodyBehaviorInfo);
                        refreshBodyBuffBehaviors(bodyBehaviorInfo);
                    }
                }
            }
        }

        private static void onBodyDestroyGlobal(CharacterBody body)
        {
            if (bodyBehaviorInfoLookup.Remove(body, out BodyBehaviorInfo bodyBehaviorInfo))
            {
                for (int i = 0; i < bodyBehaviorInfo.behaviors.Length; i++)
                {
                    ref BaseBuffBodyBehavior buffBehavior = ref bodyBehaviorInfo.behaviors[i];
                    if (buffBehavior != null)
                    {
                        if (buffBehavior.enabled)
                        {
                            buffBehavior.Disable();
                        }

                        buffBehavior = null;
                    }
                }

                behaviorCollectionsLookup[bodyBehaviorInfo.lookupIndex].behaviorsArrayPool?.Return(bodyBehaviorInfo.behaviors, true);
            }
        }

        private static void onBodyBuffCountChangedGlobal(CharacterBody body, BuffIndex buffIndex, int newCount)
        {
            if (Array.BinarySearch(allBuffsToCheck, buffIndex) < 0)
            {
                // Early out if the changed buff has no behaviors associated with it
                return;
            }

            if (bodyBehaviorInfoLookup.TryGetValue(body, out BodyBehaviorInfo bodyBehaviorInfo))
            {
                ref readonly BodyBehaviorCollection behaviorCollection = ref behaviorCollectionsLookup[bodyBehaviorInfo.lookupIndex];
                ReadOnlySpan<BodyBehaviorDefinition> behaviorDefinitions = behaviorCollection.behaviorDefinitions.AsSpan();
                int behaviorIndex = behaviorDefinitions.BinarySearch(new BehaviorDescriptionCompareHelper(buffIndex));
                if (behaviorIndex >= 0)
                {
                    refreshBodyBuffBehavior(bodyBehaviorInfo, ref bodyBehaviorInfo.behaviors[behaviorIndex], behaviorDefinitions[behaviorIndex]);
                }

                // If behaviorIndex is not found, then that means this buff has no behavior on the body's current usage context, so there is nothing to do
            }
        }

        private static void refreshBodyBuffBehaviors(BodyBehaviorInfo bodyBehaviorInfo)
        {
            if (bodyBehaviorInfo?.body)
            {
                ref readonly BodyBehaviorCollection behaviorCollection = ref behaviorCollectionsLookup[bodyBehaviorInfo.lookupIndex];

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
                    ref BaseBuffBodyBehavior buffBehavior = ref bodyBehaviorInfo.behaviors[i];
                    if (buffBehavior != null)
                    {
                        if (buffBehavior.enabled)
                        {
                            buffBehavior.Disable();
                        }
                    }
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void refreshBodyBuffBehavior(BodyBehaviorInfo bodyBehaviorInfo, ref BaseBuffBodyBehavior buffBehavior, in BodyBehaviorDefinition behaviorDefinition)
        {
            updateBuffStacks(bodyBehaviorInfo, ref buffBehavior, behaviorDefinition.behaviorType, bodyBehaviorInfo.body.GetBuffCount(behaviorDefinition.description));
        }

        private static void updateBuffStacks(BodyBehaviorInfo bodyBehaviorInfo, ref BaseBuffBodyBehavior buffBehavior, Type buffBehaviorType, int buffCount)
        {
            bool hasBehavior = buffBehavior != null && buffBehavior.enabled;
            bool shouldHaveBehavior = buffCount > 0;

            if (hasBehavior != shouldHaveBehavior)
            {
                if (shouldHaveBehavior)
                {
                    buffBehavior ??= CreateBodyBehavior(buffBehaviorType, bodyBehaviorInfo);
                    buffBehavior.buffCount = buffCount;
                    buffBehavior.Enable();

                    hasBehavior = true;
                }
                else
                {
                    buffBehavior.Disable();

                    hasBehavior = false;
                }
            }
            else if (hasBehavior && buffBehavior.buffCount != buffCount)
            {
                buffBehavior.buffCount = buffCount;
                buffBehavior.OnBuffCountChanged();
            }
        }

        private readonly struct BehaviorDescriptionCompareHelper : IComparable<BodyBehaviorDefinition>
        {
            public readonly BuffIndex buffIndex;

            public BehaviorDescriptionCompareHelper(BuffIndex buffIndex)
            {
                this.buffIndex = buffIndex;
            }

            public int CompareTo(BodyBehaviorDefinition other)
            {
                return buffIndex - other.description;
            }
        }

        [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
        protected sealed class BuffAssociationAttribute : SearchableAttribute
        {
            public new MethodInfo target => base.target as MethodInfo;

            public BuffBehaviorUsageFlags Usage { get; }

            public BuffAssociationAttribute(BuffBehaviorUsageFlags usage)
            {
                Usage = usage;
            }
        }

        [Flags]
        protected enum BuffBehaviorUsageFlags : byte
        {
            None = 0,
            Server = 1 << 0,
            Client = 1 << 1,
            Authority = 1 << 2,
            All = Server | Client | Authority,
        }
    }
}
