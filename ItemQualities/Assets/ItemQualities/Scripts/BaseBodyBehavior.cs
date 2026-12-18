using ItemQualities.Utilities.Extensions;
using RoR2;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

using UnityObject = UnityEngine.Object;

namespace ItemQualities
{
    public abstract class BaseBodyBehavior<TBehavior, TDescription> : BaseBodyBehavior
        where TBehavior : BaseBodyBehavior<TBehavior, TDescription>
    {
        protected static TBehavior CreateBodyBehavior(Type behaviorType, BodyBehaviorInfo bodyBehaviorInfo)
        {
            BodyBehaviorCreationArgs bodyBehaviorArgs = new BodyBehaviorCreationArgs(bodyBehaviorInfo.body, bodyBehaviorInfo.bodyExtraStats);
            return (TBehavior)CreateBodyBehavior(behaviorType, bodyBehaviorArgs);
        }

        protected sealed class BodyBehaviorInfo
        {
            public readonly CharacterBody body;
            public readonly CharacterBodyExtraStatsTracker bodyExtraStats;

            public readonly TBehavior[] behaviors;

            public readonly int lookupIndex;

            public BodyBehaviorInfo(CharacterBody body, TBehavior[] behaviors, int lookupIndex)
            {
                this.body = body;
                bodyExtraStats = body.GetComponentCached<CharacterBodyExtraStatsTracker>();
                this.behaviors = behaviors;
                this.lookupIndex = lookupIndex;
            }
        }

        protected readonly struct BodyBehaviorDefinition
        {
            public readonly TDescription description;

            public readonly Type behaviorType;

            public BodyBehaviorDefinition(TDescription description, Type behaviorType)
            {
                this.description = description;
                this.behaviorType = behaviorType;
            }
        }

        protected readonly struct BodyBehaviorCollection
        {
            public readonly BodyBehaviorDefinition[] behaviorDefinitions;

            public readonly FixedSizeArrayPool<TBehavior> behaviorsArrayPool;

            public BodyBehaviorCollection(BodyBehaviorDefinition[] behaviorDefinitions, FixedSizeArrayPool<TBehavior> behaviorsArrayPool)
            {
                this.behaviorDefinitions = behaviorDefinitions;
                this.behaviorsArrayPool = behaviorsArrayPool;
            }
        }
    }

    public abstract class BaseBodyBehavior
    {
        private static readonly List<IBodyBehaviorFixedUpdate> enabledFixedUpdateBehaviors = new List<IBodyBehaviorFixedUpdate>();

        public bool enabled { get; private set; }

        protected CharacterBody body { get; private set; }
        protected CharacterBodyExtraStatsTracker bodyExtraStats { get; private set; }

        private MemoizedGetComponentCached<CharacterMasterExtraStatsTracker> memoizedMasterExtraStats;
        protected CharacterMasterExtraStatsTracker masterExtraStats => memoizedMasterExtraStats.Get(body.masterObject);

        protected virtual void Initialize()
        {
        }

        protected virtual void OnEnable()
        {
        }

        protected virtual void OnDisable()
        {
        }

        public void Enable()
        {
            if (enabled)
            {
                return;
            }

            if (this is IBodyBehaviorFixedUpdate fixedUpdateBehavior)
            {
                enabledFixedUpdateBehaviors.Add(fixedUpdateBehavior);

                if (enabledFixedUpdateBehaviors.Count == 1)
                {
                    RoR2Application.onFixedUpdate += staticFixedUpdate;
                }
            }

            enabled = true;

            OnEnable();
        }

        public void Disable()
        {
            if (!enabled)
            {
                return;
            }

            if (this is IBodyBehaviorFixedUpdate fixedUpdateBehavior && enabledFixedUpdateBehaviors.Remove(fixedUpdateBehavior))
            {
                if (enabledFixedUpdateBehaviors.Count == 0)
                {
                    RoR2Application.onFixedUpdate -= staticFixedUpdate;
                }
            }

            enabled = false;

            OnDisable();
        }

        private static void staticFixedUpdate()
        {
            float deltaTime = Time.fixedDeltaTime;

            foreach (IBodyBehaviorFixedUpdate fixedUpdateBehavior in enabledFixedUpdateBehaviors)
            {
                fixedUpdateBehavior.FixedUpdate(deltaTime);
            }
        }

        protected static BaseBodyBehavior CreateBodyBehavior(Type behaviorType, in BodyBehaviorCreationArgs bodyBehaviorArgs)
        {
            BaseBodyBehavior behavior = (BaseBodyBehavior)Activator.CreateInstance(behaviorType);
            behavior.body = bodyBehaviorArgs.body;
            behavior.bodyExtraStats = bodyBehaviorArgs.bodyExtraStats;

            behavior.Initialize();

            return behavior;
        }

        protected readonly struct BodyBehaviorCreationArgs
        {
            public readonly CharacterBody body;
            public readonly CharacterBodyExtraStatsTracker bodyExtraStats;

            public BodyBehaviorCreationArgs(CharacterBody body, CharacterBodyExtraStatsTracker bodyExtraStats)
            {
                this.body = body;
                this.bodyExtraStats = bodyExtraStats;
            }
        }

        #region Unity shortcuts
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected T GetComponent<T>()
        {
            return body.GetComponent<T>();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected T GetComponentCached<T>()
            where T : Component
        {
            return ComponentCache.TryGetComponent(body.gameObject, out T component) ? component : null;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected bool TryGetComponent<T>(out T component)
        {
            return body.TryGetComponent(out component);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected bool TryGetComponentCached<T>(out T component)
            where T : Component
        {
            return ComponentCache.TryGetComponent(body.gameObject, out component);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected static T Instantiate<T>(T prefab)
            where T : UnityObject
        {
            return UnityObject.Instantiate(prefab);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected static T Instantiate<T>(T prefab, Transform parent, bool worldPositionStays = false)
            where T : UnityObject
        {
            return UnityObject.Instantiate(prefab, parent, worldPositionStays);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected static T Instantiate<T>(T prefab, Transform parent, Vector3 position, Quaternion rotation)
            where T : UnityObject
        {
            return UnityObject.Instantiate(prefab, position, rotation, parent);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected static T Instantiate<T>(T prefab, Vector3 position, Quaternion rotation)
            where T : UnityObject
        {
            return UnityObject.Instantiate(prefab, position, rotation);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected static void Destroy<T>(T obj)
            where T : UnityObject
        {
            UnityObject.Destroy(obj);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected static void Destroy<T>(T obj, float t)
            where T : UnityObject
        {
            UnityObject.Destroy(obj, t);
        }
        #endregion
    }
}
