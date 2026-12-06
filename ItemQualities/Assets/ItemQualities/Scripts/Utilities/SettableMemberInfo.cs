using System;
using System.Reflection;

namespace ItemQualities.Utilities
{
    internal sealed class SettableMemberInfo
    {
        private readonly FieldInfo _fieldInfo;
        private readonly PropertyInfo _propertyInfo;

        public readonly Type ReturnType;

        public SettableMemberInfo(FieldInfo fieldInfo)
        {
            if (fieldInfo is null)
                throw new ArgumentNullException(nameof(fieldInfo));

            _fieldInfo = fieldInfo;
            ReturnType = _fieldInfo.FieldType;
        }

        public SettableMemberInfo(PropertyInfo propertyInfo)
        {
            if (propertyInfo is null)
                throw new ArgumentNullException(nameof(propertyInfo));

            _propertyInfo = propertyInfo;
            ReturnType = _propertyInfo.PropertyType;
        }

        public object Get(object instance)
        {
            if (_fieldInfo != null)
            {
                return _fieldInfo.GetValue(instance);
            }
            else if (_propertyInfo != null)
            {
                return _propertyInfo.GetValue(instance);
            }
            else
            {
                throw new InvalidOperationException("SettableMemberInfo must be constructed with either a field or property");
            }
        }

        public T Get<T>(object instance)
        {
            object value = Get(instance);
            if (value is T valueT)
            {
                return valueT;
            }
            else if (typeof(T).IsClass || typeof(T).IsInterface)
            {
                return default;
            }
            else
            {
                throw new InvalidCastException();
            }
        }

        public void Set<T>(object instance, T value)
        {
            if (_fieldInfo != null)
            {
                _fieldInfo.SetValue(instance, value);
            }
            else if (_propertyInfo != null)
            {
                _propertyInfo.SetValue(instance, value);
            }
            else
            {
                throw new InvalidOperationException("SettableMemberInfo must be constructed with either a field or property");
            }
        }

        public static SettableMemberInfo Create(FieldInfo fieldInfo)
        {
            return fieldInfo != null ? new SettableMemberInfo(fieldInfo) : null;
        }

        public static SettableMemberInfo Create(PropertyInfo propertyInfo)
        {
            return propertyInfo != null ? new SettableMemberInfo(propertyInfo) : null;
        }
    }
}
