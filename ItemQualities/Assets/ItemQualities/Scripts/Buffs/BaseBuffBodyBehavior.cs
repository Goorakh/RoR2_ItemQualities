using HG;
using HG.Reflection;
using RoR2;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Networking;

namespace ItemQualities.Buffs
{
    internal abstract class BaseBuffBodyBehavior
    {
        private static BuffIndex[] _allBuffsToCheck = Array.Empty<BuffIndex>();

        private static readonly BuffBehaviorCollection[] _behaviorCollectionsLookup = new BuffBehaviorCollection[(int)BuffBehaviorUsageFlags.All];

        private static readonly Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo> _bodyBehaviorInfoLookup = new Dictionary<UnityObjectWrapperKey<CharacterBody>, BodyBehaviorInfo>();

        private static readonly List<BaseBuffBodyBehavior> instancesList = new List<BaseBuffBodyBehavior>();

        [SystemInitializer(typeof(BuffCatalog))]
        private static void Init()
        {
            Span<List<BuffBehaviorDescription>> buffBehaviorDescriptionsByUsageLookup = new List<BuffBehaviorDescription>[(int)BuffBehaviorUsageFlags.All];
            foreach (ref List<BuffBehaviorDescription> buffBehaviorsDescriptions in buffBehaviorDescriptionsByUsageLookup)
            {
                buffBehaviorsDescriptions = new List<BuffBehaviorDescription>();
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
                            List<BuffBehaviorDescription> buffBehaviorDescriptions = buffBehaviorDescriptionsByUsageLookup[(int)usageFlags - 1];
                            buffBehaviorDescriptions.Add(new BuffBehaviorDescription(targetBuff.buffIndex, buffBehaviorType));
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Error_NoCallerPrefix($"Failed to register buff behavior for {buffBehaviorType?.FullName ?? "[UNRESOLVED TYPE]"} ({getBuffMethod.Name}): {e}");
                }
            }

            Dictionary<int, FixedSizeArrayPool<BaseBuffBodyBehavior>> behaviorArrayPoolBySizeCache = new Dictionary<int, FixedSizeArrayPool<BaseBuffBodyBehavior>>(buffBehaviorDescriptionsByUsageLookup.Length);

            HashSet<BuffIndex> allBuffsToCheck = new HashSet<BuffIndex>(BuffCatalog.buffCount);

            int numRegisteredBehaviors = 0;

            for (int i = 0; i < buffBehaviorDescriptionsByUsageLookup.Length; i++)
            {
                BuffBehaviorUsageFlags usageFlags = (BuffBehaviorUsageFlags)(i + 1);

                List<BuffBehaviorDescription> buffBehaviorDescriptionsList = buffBehaviorDescriptionsByUsageLookup[i];
                BuffBehaviorDescription[] buffBehaviorDescriptions = buffBehaviorDescriptionsList.Count > 0 ? buffBehaviorDescriptionsList.ToArray() : Array.Empty<BuffBehaviorDescription>();

                FixedSizeArrayPool<BaseBuffBodyBehavior> behaviorsArrayPool = null;
                if (buffBehaviorDescriptions.Length > 0)
                {
                    if (!behaviorArrayPoolBySizeCache.TryGetValue(buffBehaviorDescriptions.Length, out behaviorsArrayPool))
                    {
                        behaviorsArrayPool = new FixedSizeArrayPool<BaseBuffBodyBehavior>(buffBehaviorDescriptions.Length);
                        behaviorArrayPoolBySizeCache.Add(buffBehaviorDescriptions.Length, behaviorsArrayPool);
                    }

                    Array.Sort(buffBehaviorDescriptions, (x, y) => x.BuffIndex - y.BuffIndex);
                }

                _behaviorCollectionsLookup[i] = new BuffBehaviorCollection(buffBehaviorDescriptions, behaviorsArrayPool);
                numRegisteredBehaviors += buffBehaviorDescriptions.Length;

                foreach (BuffBehaviorDescription behaviorDescription in buffBehaviorDescriptions)
                {
                    allBuffsToCheck.Add(behaviorDescription.BuffIndex);
                }

                Log.Debug($"({usageFlags}) behaviors: [{string.Join(", ", buffBehaviorDescriptions.Select(b => b.BehaviorType.Name))}]");
            }

            Log.Debug($"Collected {numRegisteredBehaviors} buff behavior type(s)");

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
            if (!_bodyBehaviorInfoLookup.ContainsKey(body))
            {
                int behaviorCollectionIndex = getBehaviorCollectionIndex(body);
                if (ArrayUtils.IsInBounds(_behaviorCollectionsLookup, behaviorCollectionIndex))
                {
                    ref readonly BuffBehaviorCollection behaviorCollection = ref _behaviorCollectionsLookup[behaviorCollectionIndex];
                    if (behaviorCollection.BehaviorsArrayPool != null)
                    {
                        BaseBuffBodyBehavior[] buffBehaviors = behaviorCollection.BehaviorsArrayPool.Request();
                        BodyBehaviorInfo bodyBehaviorInfo = new BodyBehaviorInfo(buffBehaviors, behaviorCollectionIndex);

                        _bodyBehaviorInfoLookup.Add(body, bodyBehaviorInfo);
                        refreshBodyBuffBehaviors(body, bodyBehaviorInfo);
                    }
                }
            }
        }

        private static void onBodyDestroyGlobal(CharacterBody body)
        {
            if (_bodyBehaviorInfoLookup.Remove(body, out BodyBehaviorInfo bodyBehaviorInfo))
            {
                for (int i = 0; i < bodyBehaviorInfo.Behaviors.Length; i++)
                {
                    ref BaseBuffBodyBehavior buffBehavior = ref bodyBehaviorInfo.Behaviors[i];
                    if (buffBehavior != null)
                    {
                        buffBehavior.OnDisable();
                        buffBehavior = null;
                    }
                }

                _behaviorCollectionsLookup[bodyBehaviorInfo.CollectionIndex].BehaviorsArrayPool?.Return(bodyBehaviorInfo.Behaviors, true);
            }
        }

        private static void onBodyBuffCountChangedGlobal(CharacterBody body, BuffIndex buffIndex, int newCount)
        {
            if (Array.BinarySearch(_allBuffsToCheck, buffIndex) < 0)
            {
                // Early out if the changed buff has no behaviors associated with it
                return;
            }

            if (_bodyBehaviorInfoLookup.TryGetValue(body, out BodyBehaviorInfo bodyBehaviorInfo))
            {
                ref readonly BuffBehaviorCollection behaviorCollection = ref _behaviorCollectionsLookup[bodyBehaviorInfo.CollectionIndex];
                ReadOnlySpan<BuffBehaviorDescription> behaviorDescriptions = behaviorCollection.BehaviorDescriptions.AsSpan();
                int behaviorIndex = behaviorDescriptions.BinarySearch(new BuffBehaviorDescription.BuffIndexCompareHelper(buffIndex));
                if (behaviorIndex >= 0)
                {
                    refreshBodyBuffBehavior(body, ref bodyBehaviorInfo.Behaviors[behaviorIndex], behaviorDescriptions[behaviorIndex]);
                }

                // If behaviorIndex is not found, then that means this buff has no behavior on the body's current usage context, so there is nothing to do
            }
        }

        private static void refreshBodyBuffBehaviors(CharacterBody body, in BodyBehaviorInfo bodyBehaviorInfo)
        {
            if (body)
            {
                ref readonly BuffBehaviorCollection behaviorCollection = ref _behaviorCollectionsLookup[bodyBehaviorInfo.CollectionIndex];

                for (int i = 0; i < behaviorCollection.BehaviorDescriptions.Length; i++)
                {
                    ref readonly BuffBehaviorDescription behaviorDescription = ref behaviorCollection.BehaviorDescriptions[i];

                    refreshBodyBuffBehavior(body, ref bodyBehaviorInfo.Behaviors[i], behaviorDescription);
                }
            }
            else
            {
                for (int i = 0; i < bodyBehaviorInfo.Behaviors.Length; i++)
                {
                    ref BaseBuffBodyBehavior buffBehavior = ref bodyBehaviorInfo.Behaviors[i];
                    if (buffBehavior != null)
                    {
                        buffBehavior.OnDisable();
                        buffBehavior = null;
                    }
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void refreshBodyBuffBehavior(CharacterBody body, ref BaseBuffBodyBehavior buffBehavior, in BuffBehaviorDescription behaviorDescription)
        {
            updateBuffStacks(body, ref buffBehavior, behaviorDescription.BehaviorType, body.GetBuffCount(behaviorDescription.BuffIndex));
        }

        private static void updateBuffStacks(CharacterBody body, ref BaseBuffBodyBehavior buffBehavior, Type buffBehaviorType, int buffCount)
        {
            bool hasBehavior = buffBehavior != null;
            bool shouldHaveBehavior = buffCount > 0;

            if (hasBehavior != shouldHaveBehavior)
            {
                if (shouldHaveBehavior)
                {
                    buffBehavior = (BaseBuffBodyBehavior)Activator.CreateInstance(buffBehaviorType);
                    buffBehavior.body = body;
                    buffBehavior.buffCount = buffCount;
                    buffBehavior.OnEnable();

                    instancesList.Add(buffBehavior);
                    if (instancesList.Count == 1)
                    {
                        RoR2Application.onFixedUpdate += staticFixedUpdate;
                    }

                    hasBehavior = true;
                }
                else
                {
                    instancesList.Remove(buffBehavior);

                    buffBehavior.OnDisable();
                    buffBehavior = null;

                    if (instancesList.Count == 0)
                    {
                        RoR2Application.onFixedUpdate -= staticFixedUpdate;
                    }

                    hasBehavior = false;
                }
            }
            else if (hasBehavior && buffBehavior.buffCount != buffCount)
            {
                buffBehavior.buffCount = buffCount;
                buffBehavior.OnBuffCountChanged();
            }
        }

        private static void staticFixedUpdate()
        {
            float deltaTime = Time.fixedDeltaTime;

            foreach (BaseBuffBodyBehavior buffBehavior in instancesList)
            {
                buffBehavior.FixedUpdate(deltaTime);
            }
        }

        protected CharacterBody body { get; private set; }
        protected int buffCount { get; private set; }

        protected virtual void OnEnable()
        {
        }

        protected virtual void FixedUpdate(float delta)
        {
        }

        protected virtual void OnDisable()
        {
        }

        protected virtual void OnBuffCountChanged()
        {
        }

        private readonly struct BodyBehaviorInfo
        {
            public readonly BaseBuffBodyBehavior[] Behaviors;

            public readonly int CollectionIndex;

            public BodyBehaviorInfo(BaseBuffBodyBehavior[] behaviors, int collectionIndex)
            {
                Behaviors = behaviors;
                CollectionIndex = collectionIndex;
            }
        }

        private readonly struct BuffBehaviorDescription
        {
            public readonly BuffIndex BuffIndex;

            public readonly Type BehaviorType;

            public BuffBehaviorDescription(BuffIndex buffIndex, Type qualityBuffBehaviorType)
            {
                BuffIndex = buffIndex;
                BehaviorType = qualityBuffBehaviorType;
            }

            public readonly struct BuffIndexCompareHelper : IComparable<BuffBehaviorDescription>
            {
                public readonly BuffIndex buffIndex;

                public BuffIndexCompareHelper(BuffIndex buffIndex)
                {
                    this.buffIndex = buffIndex;
                }

                public readonly int CompareTo(BuffBehaviorDescription other)
                {
                    return buffIndex - other.BuffIndex;
                }
            }
        }

        private readonly struct BuffBehaviorCollection
        {
            public readonly BuffBehaviorDescription[] BehaviorDescriptions;

            public readonly FixedSizeArrayPool<BaseBuffBodyBehavior> BehaviorsArrayPool;

            public BuffBehaviorCollection(BuffBehaviorDescription[] behaviorDescriptions, FixedSizeArrayPool<BaseBuffBodyBehavior> behaviorsArrayPool)
            {
                BehaviorDescriptions = behaviorDescriptions;
                BehaviorsArrayPool = behaviorsArrayPool;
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
