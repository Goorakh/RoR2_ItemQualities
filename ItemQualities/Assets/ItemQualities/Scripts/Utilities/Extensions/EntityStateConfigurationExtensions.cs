using HG.GeneralSerializer;
using RoR2;
using System;
using System.Reflection;

namespace ItemQualities.Utilities.Extensions
{
    internal static class EntityStateConfigurationExtensions
    {
        public static FieldInfo GetSerializedFieldInfo(this EntityStateConfiguration entityStateConfiguration, string fieldName)
        {
            Type targetType = (Type)entityStateConfiguration.targetType;
            if (targetType == null)
            {
                return null;
            }

            FieldInfo targetField = targetType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (targetField == null)
            {
                return null;
            }

            foreach (SerializedField field in entityStateConfiguration.serializedFieldsCollection.serializedFields)
            {
                if (field.fieldName == fieldName)
                {
                    return targetField;
                }
            }

            return null;
        }

        public static bool TryGetFieldValue<T>(this EntityStateConfiguration entityStateConfiguration, string fieldName, out T value)
        {
            Type targetType = (Type)entityStateConfiguration.targetType;
            if (targetType == null)
            {
                Log.Error($"Failed to resolve target type of entity state configuration: {entityStateConfiguration}");
                value = default;
                return false;
            }

            FieldInfo targetField = targetType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (targetField == null)
            {
                Log.Error($"Failed to find field '{fieldName}' in entity state '{targetType.FullName}' ({entityStateConfiguration})");
                value = default;
                return false;
            }

            foreach (SerializedField field in entityStateConfiguration.serializedFieldsCollection.serializedFields)
            {
                if (field.fieldName == fieldName)
                {
                    try
                    {
                        value = (T)field.fieldValue.GetValue(targetField);
                        return true;
                    }
                    catch (Exception e)
                    {
                        Log.Error_NoCallerPrefix($"Failed to get entity type field {targetType.FullName}.{fieldName} as type {typeof(T).FullName}: {e}");
                        value = default;
                        return false;
                    }
                }
            }

            Log.Warning($"Field '{fieldName}' does not exist in state configuration {entityStateConfiguration}");

            value = default;
            return false;
        }

        public static bool TrySetFieldValue<T>(this EntityStateConfiguration entityStateConfiguration, string fieldName, T value)
        {
            Type targetType = (Type)entityStateConfiguration.targetType;
            if (targetType == null)
            {
                Log.Error($"Failed to resolve target type of entity state configuration: {entityStateConfiguration}");
                return false;
            }

            FieldInfo targetField = targetType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (targetField == null)
            {
                Log.Error($"Failed to find field '{fieldName}' in entity state '{targetType.FullName}' ({entityStateConfiguration})");
                return false;
            }

            ref SerializedFieldCollection fieldsCollection = ref entityStateConfiguration.serializedFieldsCollection;
            for (int i = 0; i < fieldsCollection.serializedFields.Length; i++)
            {
                ref SerializedField field = ref fieldsCollection.serializedFields[i];
                if (field.fieldName == fieldName)
                {
                    try
                    {
                        field.fieldValue.SetValue(targetField, value);
                        return true;
                    }
                    catch (Exception e)
                    {
                        Log.Error_NoCallerPrefix($"Failed to assign entity type field {targetType.FullName}.{fieldName} to a value of type {typeof(T).FullName}: {e}");
                        return false;
                    }
                }
            }

            Log.Warning($"Field '{fieldName}' does not exist in state configuration {entityStateConfiguration}");

            return false;
        }
    }
}
