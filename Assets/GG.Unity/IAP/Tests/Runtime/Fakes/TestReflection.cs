// ***Claude created tests***
using System;
using System.Reflection;
using NUnit.Framework;

namespace GG.Unity.IAP.Tests
{
    /// <summary>Sets the private inspector fields of IAPServiceHost before its Awake runs.</summary>
    internal static class TestReflection
    {
        private const BindingFlags InstanceFields =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static object GetField(object owner, string fieldName)
        {
            return FindField(owner.GetType(), fieldName).GetValue(owner);
        }

        public static void SetField(object owner, string fieldName, object value)
        {
            FindField(owner.GetType(), fieldName).SetValue(owner, value);
        }

        /// <summary>
        /// Points an InterfaceRef&lt;T&gt; field at a UnityEngine.Object.
        /// InterfaceRef's source wasn't available, so this looks for its UnityEngine.Object backing field by type.
        /// If InterfaceRef has a public way to assign its target, use that here instead.
        /// </summary>
        public static void AssignInterfaceRef(object owner, string fieldName, UnityEngine.Object target)
        {
            FieldInfo refField = FindField(owner.GetType(), fieldName);
            object interfaceRef = refField.GetValue(owner) ?? Activator.CreateInstance(refField.FieldType);

            FieldInfo backingField = FindUnityObjectField(interfaceRef.GetType());
            if (backingField == null)
            {
                Assert.Inconclusive(
                    $"Couldn't find a UnityEngine.Object field inside {refField.FieldType.Name}. "
                        + "Update TestReflection.AssignInterfaceRef to match InterfaceRef."
                );
            }

            backingField.SetValue(interfaceRef, target);

            // Write the value back in case InterfaceRef is a struct (a boxed copy was changed above).
            refField.SetValue(owner, interfaceRef);
        }

        private static FieldInfo FindField(Type type, string fieldName)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(fieldName, InstanceFields);
                if (field != null)
                {
                    return field;
                }
            }

            throw new MissingFieldException(type.Name, fieldName);
        }

        private static FieldInfo FindUnityObjectField(Type type)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(InstanceFields))
                {
                    if (typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType))
                    {
                        return field;
                    }
                }
            }

            return null;
        }
    }
}
