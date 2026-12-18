using HG;
using HG.Coroutines;
using ItemQualities.ContentManagement;
using ItemQualities.Utilities;
using ItemQualities.Utilities.Extensions;
using RoR2;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.Serialization;

namespace ItemQualities
{
    [DefaultExecutionOrder(-1000)]
    public sealed class AssignAddressableReferences : MonoBehaviour, IAsyncContentLoadCallback
    {
        private static readonly Regex _fieldNameCollectionIndexRegex = new Regex(@"(.+)\[(\d)\]", RegexOptions.Compiled);

        public ComponentFieldAddressableAssignment[] FieldAssignments = Array.Empty<ComponentFieldAddressableAssignment>();

        [SerializeField]
        [HideInInspector]
        private bool _hasLoaded = false;

        public bool HasLoaded => _hasLoaded;

        private void Awake()
        {
#if UNITY_EDITOR
            if (!_hasLoaded)
            {
                Log.Warning($"{Util.GetGameObjectHierarchyName(gameObject)}: Addressable references were not assigned to prefab during init, loading assets now");

                IEnumerator assignFieldsOperation = AssignFieldsAsync<IProgress<float>>();
                while (assignFieldsOperation.MoveNext())
                {
                }
            }
#endif
        }

#if UNITY_EDITOR
        [ContextMenu("Assign Fields")]
        private void AssignFields()
        {
            // For some reason this cant be done synchronously in editor (method just straight up doesnt run somehow), but starting a coroutine works
            IEnumerator assignFieldsOperation = AssignFieldsAsync<IProgress<float>>();
            StartCoroutine(assignFieldsOperation);
        }
#endif

        IEnumerator IAsyncContentLoadCallback.OnContentLoad<TProgress>(TProgress progressReceiver)
        {
            return AssignFieldsAsync(progressReceiver);
        }

        public IEnumerator AssignFieldsAsync<TProgress>(TProgress progressReceiver = default)
            where TProgress : IProgress<float>
        {
            if (FieldAssignments.Length > 0)
            {
                if (progressReceiver != null)
                {
                    ParallelProgressCoroutine parallelCoroutine = new ParallelProgressCoroutine(progressReceiver);
                    foreach (ComponentFieldAddressableAssignment componentFieldAssignment in FieldAssignments)
                    {
                        parallelCoroutine.AddProgressCoroutine(assignComponentFieldAsync, componentFieldAssignment);
                    }

                    yield return parallelCoroutine;
                }
                else
                {
                    ParallelCoroutine parallelCoroutine = new ParallelCoroutine();
                    foreach (ComponentFieldAddressableAssignment componentFieldAssignment in FieldAssignments)
                    {
                        parallelCoroutine.Add(assignComponentFieldAsync<IProgress<float>>(componentFieldAssignment));
                    }

                    yield return parallelCoroutine;
                }
            }

            _hasLoaded = true;
            enabled = false;
        }

        private static bool tryParseFieldPath(ref string fieldPath, out int collectionIndex)
        {
            Match collectionIndexMatch = _fieldNameCollectionIndexRegex.Match(fieldPath);
            if (!collectionIndexMatch.Success)
            {
                // Path is not a collection
                collectionIndex = -1;
                return true;
            }

            string collectionFieldName = collectionIndexMatch.Groups[1].Value;
            string collectionIndexString = collectionIndexMatch.Groups[2].Value;
            if (int.TryParse(collectionIndexString, out collectionIndex) && collectionIndex >= 0)
            {
                fieldPath = collectionFieldName;
                return true;
            }

            return false;
        }

        private IEnumerator assignComponentFieldAsync<TProgress>(ComponentFieldAddressableAssignment componentFieldAssignment, TProgress progressReceiver = default)
            where TProgress : IProgress<float>
        {
            if (!componentFieldAssignment.TargetObject)
                yield break;

            Type componentType = componentFieldAssignment.TargetObject.GetType();
            
            string fieldName = componentFieldAssignment.FieldName;
            if (!tryParseFieldPath(ref fieldName, out int fieldCollectionIndex))
            {
                Log.Error($"Failed to parse field path '{componentFieldAssignment.FieldName}' on component {componentFieldAssignment.TargetObject}");
                yield break;
            }

            SettableMemberInfo targetMember = findTargetMember(componentType, fieldName);
            if (targetMember == null)
            {
                Log.Error($"Failed to find field '{componentFieldAssignment.FieldName}' on component {componentFieldAssignment.TargetObject}");
                yield break;
            }

            Type memberType = targetMember.ReturnType;
            if (fieldCollectionIndex != -1)
            {
                if (memberType.IsArray ||
                    (memberType.IsConstructedGenericType && memberType.GetGenericTypeDefinition() == typeof(List<>)))
                {
                    memberType = memberType.GetElementType();
                }
                else
                {
                    Log.Error($"Unknown collection type: {memberType.FullName}");
                    yield break;
                }
            }

            Type assetType = (Type)componentFieldAssignment.AssetTypeOverride ?? memberType;

            AsyncOperationHandle assetLoadHandle = AddressableUtil.LoadAssetAsync(componentFieldAssignment.AssetReference, assetType);

            if (progressReceiver != null)
            {
                yield return assetLoadHandle.AsProgressCoroutine(progressReceiver);
            }
            else
            {
                yield return assetLoadHandle;
            }

            if (assetLoadHandle.AssertLoaded($"{componentFieldAssignment.AssetReference.RuntimeKey} for {componentFieldAssignment.FieldName} on component {componentFieldAssignment.TargetObject}"))
            {
                applyFieldValue(componentFieldAssignment, targetMember, fieldCollectionIndex, assetLoadHandle.Result as UnityEngine.Object);
            }
        }

        private void applyFieldValue(ComponentFieldAddressableAssignment componentFieldAssignment, SettableMemberInfo member, int collectionIndex, UnityEngine.Object value)
        {
            Type componentType = componentFieldAssignment.TargetObject.GetType();
            object assetKey = componentFieldAssignment.AssetReference.RuntimeKey;

            if (!value)
            {
                Log.Warning($"{Util.GetGameObjectHierarchyName(gameObject)} ({componentType.FullName}.{componentFieldAssignment.FieldName}): Null asset loaded for asset {assetKey}");
            }
            else
            {
                Log.Debug($"{Util.GetGameObjectHierarchyName(gameObject)} ({componentType.FullName}.{componentFieldAssignment.FieldName}): Loaded asset {value} from {assetKey}");
            }

            try
            {
                if (collectionIndex == -1)
                {
                    member.Set(componentFieldAssignment.TargetObject, value);
                }
                else
                {
                    Type collectionType = member.ReturnType;
                    Type elementType = collectionType.GetElementType();

                    if (collectionType.IsArray)
                    {
                        Array array = member.Get<Array>(componentFieldAssignment.TargetObject);
                        if (array == null || array.Length < collectionIndex + 1)
                        {
                            Array newArray = Array.CreateInstance(elementType, collectionIndex + 1);
                            if (array != null)
                            {
                                Array.Copy(array, newArray, array.Length);
                            }

                            array = newArray;
                        }

                        array.SetValue(value, collectionIndex);
                        member.Set(componentFieldAssignment.TargetObject, array);
                    }
                    else if (collectionType.IsConstructedGenericType && collectionType.GetGenericTypeDefinition() == typeof(List<>))
                    {
                        IList list = member.Get<IList>(componentFieldAssignment.TargetObject) ?? (IList)Activator.CreateInstance(collectionType);

                        while (list.Count < collectionIndex + 1)
                        {
                            list.Add(null); // Null will always be fine, since we are only ever dealing with collections of unity objects
                        }

                        list[collectionIndex] = value;
                        member.Set(componentFieldAssignment.TargetObject, list);
                    }
                    else
                    {
                        Log.Error($"{Util.GetGameObjectHierarchyName(gameObject)}: Invalid collection type '{collectionType.FullName}': {componentType.FullName}.{componentFieldAssignment.FieldName} to asset {value} from {assetKey}");
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error_NoCallerPrefix($"{Util.GetGameObjectHierarchyName(gameObject)}: Failed to set field {componentType.FullName}.{componentFieldAssignment.FieldName} to asset {value} from {assetKey}: {e}");
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            foreach (ComponentFieldAddressableAssignment componentFieldAssignment in FieldAssignments)
            {
                componentFieldAssignment.OnValidate();

                if (!componentFieldAssignment.TargetObject)
                    continue;
                
                string fieldName = componentFieldAssignment.FieldName;
                if (!tryParseFieldPath(ref fieldName, out int fieldCollectionIndex))
                {
                    Debug.LogWarning($"Failed to parse field path '{componentFieldAssignment.FieldName}' on component {componentFieldAssignment.TargetObject}");
                    continue;
                }

                Type componentType = componentFieldAssignment.TargetObject.GetType();
                SettableMemberInfo targetMember = findTargetMember(componentType, fieldName);
                if (targetMember == null)
                {
                    Debug.LogWarning($"Field or property '{componentFieldAssignment.FieldName}' does not exist in type {componentType.FullName}", this);
                    continue;
                }

                Type targetMemberType = targetMember.ReturnType;

                if (fieldCollectionIndex != -1)
                {
                    Type targetMemberElementType;
                    if (targetMemberType.IsArray ||
                        (targetMemberType.IsConstructedGenericType && targetMemberType.GetGenericTypeDefinition() == typeof(List<>)))
                    {
                        targetMemberElementType = targetMemberType.GetElementType();
                    }
                    else
                    {
                        targetMemberElementType = null;
                    }

                    if (targetMemberElementType == null || !typeof(UnityEngine.Object).IsAssignableFrom(targetMemberElementType))
                    {
                        Debug.LogWarning($"Invalid element type {targetMemberElementType?.FullName ?? "null"} on collection field ({targetMemberType.FullName}) {componentType.FullName}.{componentFieldAssignment.FieldName} (must be collection of UnityEngine.Object)", this);
                    }

                    Type assetType = (Type)componentFieldAssignment.AssetTypeOverride;
                    if (assetType != null && !targetMemberElementType.IsAssignableFrom(assetType))
                    {
                        Debug.LogWarning($"Asset type {assetType.FullName} cannot be assigned to collection field of type {targetMemberType.FullName} ({targetMemberElementType.FullName}) ({componentType.FullName}.{componentFieldAssignment.FieldName})", this);
                    }
                }
                else
                {
                    if (!typeof(UnityEngine.Object).IsAssignableFrom(targetMemberType))
                    {
                        Debug.LogWarning($"Invalid type {targetMemberType.FullName} on field {componentType.FullName}.{componentFieldAssignment.FieldName} (must be UnityEngine.Object)", this);
                    }

                    Type assetType = (Type)componentFieldAssignment.AssetTypeOverride;
                    if (assetType != null && !targetMemberType.IsAssignableFrom(assetType))
                    {
                        Debug.LogWarning($"Asset type {assetType.FullName} cannot be assigned to field of type {targetMemberType.FullName} ({componentType.FullName}.{componentFieldAssignment.FieldName})", this);
                    }
                }
            }
        }
#endif

        private static SettableMemberInfo findTargetMember(Type componentType, string fieldName)
        {
            FieldInfo field = componentType.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
            {
                return new SettableMemberInfo(field);
            }

            PropertyInfo property = componentType.GetProperty(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null)
            {
                return new SettableMemberInfo(property);
            }

            return null;
        }

        [Serializable]
        public sealed class ComponentFieldAddressableAssignment
        {
            [Tooltip("The object to assign the field on")]
            [SerializeField]
            [FormerlySerializedAs("TargetObject")]
            private UnityEngine.Object _targetObject;

            [SerializeField]
            [HideInInspector]
            private Component _targetObjectComponent;

            [Tooltip("If set, the first component of this type will be located on the Target Object and used as the field instance")]
            [SerializableSystemType.RequiredBaseType(typeof(Component))]
            public SerializableSystemType TargetObjectComponentType;

            [Tooltip("The name of the field or property to set")]
            public string FieldName;

            [Tooltip("Address of the asset to load")]
            public AssetReferenceT<UnityEngine.Object> AssetReference = new AssetReferenceT<UnityEngine.Object>(string.Empty);

            [Tooltip("Determines what type is used to load the asset, if not set, the type of the field/property is used")]
            [SerializableSystemType.RequiredBaseType(typeof(UnityEngine.Object))]
            public SerializableSystemType AssetTypeOverride;

            public UnityEngine.Object TargetObject => _targetObjectComponent ? _targetObjectComponent : _targetObject;

            public void OnValidate()
            {
                _targetObjectComponent = null;

                Type componentType = (Type)TargetObjectComponentType;
                if (componentType != null && _targetObject)
                {
                    switch (_targetObject)
                    {
                        case GameObject targetGameObject:
                            _targetObjectComponent = targetGameObject.GetComponent(componentType);
                            break;
                        case Component targetComponent:
                            _targetObjectComponent = targetComponent.GetComponent(componentType);
                            break;
                    }
                }
            }
        }
    }
}
