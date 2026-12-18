using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ItemQualities.Utilities
{
    internal static class StaticReflectionCache
    {
        public static class GameObject
        {
            public static class AddComponent
            {
                public static readonly MethodInfo Method;

                static AddComponent()
                {
                    Method = typeof(UnityEngine.GameObject).GetMethod(nameof(UnityEngine.GameObject.AddComponent), BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, Array.Empty<Type>(), Array.Empty<ParameterModifier>());
                    if (Method == null || !Method.IsGenericMethodDefinition)
                    {
                        Log.Error("Failed to find method GameObject.AddComponent<T>()");
                        Method = null;
                    }
                }

                public static class OfType<T>
                    where T : UnityEngine.Component
                {
                    public static readonly MethodInfo Method = AddComponent.Method?.MakeGenericMethod(typeof(T));
                }
            }

            public static class GetComponent
            {
                public static readonly MethodInfo Method;

                static GetComponent()
                {
                    Method = typeof(UnityEngine.GameObject).GetMethod(nameof(UnityEngine.GameObject.GetComponent), BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, Array.Empty<Type>(), Array.Empty<ParameterModifier>());
                    if (Method == null || !Method.IsGenericMethodDefinition)
                    {
                        Log.Error("Failed to find method GameObject.GetComponent<T>()");
                        Method = null;
                    }
                }

                public static class OfType<T>
                    where T : UnityEngine.Component
                {
                    public static readonly MethodInfo Method = GetComponent.Method?.MakeGenericMethod(typeof(T));
                }
            }
        }

        public static class Component
        {
            public static class GetComponent
            {
                public static readonly MethodInfo Method;

                static GetComponent()
                {
                    Method = typeof(UnityEngine.Component).GetMethod(nameof(UnityEngine.Component.GetComponent), BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, Array.Empty<Type>(), Array.Empty<ParameterModifier>());
                    if (Method == null || !Method.IsGenericMethodDefinition)
                    {
                        Log.Error("Failed to find method Component.GetComponent<T>()");
                        Method = null;
                    }
                }

                public static class OfType<T>
                    where T : UnityEngine.Component
                {
                    public static readonly MethodInfo Method = GetComponent.Method?.MakeGenericMethod(typeof(T));
                }
            }
        }

        public static class WeightedSelection<T>
        {
            public static readonly MethodInfo Evaluate;

            static WeightedSelection()
            {
                Evaluate = typeof(global::WeightedSelection<T>).GetMethod(nameof(global::WeightedSelection<T>.Evaluate), BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, new Type[] { typeof(float) }, Array.Empty<ParameterModifier>());
                if (Evaluate == null)
                {
                    Log.Error($"Failed to find method WeightedSelection<{typeof(T).FullName}>.Evaluate(float)");
                }
            }
        }

        public static class List<T>
        {
            public static readonly MethodInfo Add;

            static List()
            {
                Add = typeof(System.Collections.Generic.List<T>).GetMethod(nameof(System.Collections.Generic.List<T>.Add), BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, new Type[] { typeof(T) }, Array.Empty<ParameterModifier>());
                if (Add == null)
                {
                    Log.Error($"Failed to find method List<{typeof(T).FullName}>.Add({typeof(T).FullName})");
                }
            }
        }

        public static class Xoroshiro128Plus
        {
            public static class NextElementUniform_List
            {
                public static readonly MethodInfo Method;

                static NextElementUniform_List()
                {
                    Method = typeof(global::Xoroshiro128Plus).GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(m => m.Name == nameof(global::Xoroshiro128Plus.NextElementUniform) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsGenericType && m.GetParameters()[0].ParameterType.GetGenericTypeDefinition() == typeof(System.Collections.Generic.List<>));
                    if (Method == null)
                    {
                        Log.Error("Failed to find method Xoroshiro128Plus.NextElementUniform<T>(List<T>)");
                    }
                }

                public static class OfType<T>
                {
                    public static readonly MethodInfo Method;

                    static OfType()
                    {
                        Method = NextElementUniform_List.Method?.MakeGenericMethod(typeof(T));
                    }
                }
            }
        }
    }
}
