using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// A property of a type that can be unloaded, read by reflection: unlike the descriptors of <see cref="TypeDescriptor"/>, it leaves
/// nothing in a static cache. Its <see cref="PropertyDescriptor.Converter"/> does: do not use it for a type of a plugin.
/// </summary>
internal sealed class ReflectedPropertyDescriptor : PropertyDescriptor
{
    private readonly PropertyInfo _property;
    private readonly MethodInfo _setter;

    private ReflectedPropertyDescriptor(PropertyInfo property)
        : base(property.Name, GetAttributes(property))
    {
        _property = property;
        _setter = FindSetter(property);
    }

    public override Type ComponentType => _property.DeclaringType;

    public override Type PropertyType => _property.PropertyType;

    public override bool IsReadOnly => _setter == null || Attributes[typeof(ReadOnlyAttribute)] is ReadOnlyAttribute { IsReadOnly: true };

    /// <summary>The public properties of <paramref name="type"/> and of its base types, a hidden one left out.</summary>
    public static IReadOnlyList<PropertyDescriptor> GetProperties(Type type)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var properties = new List<PropertyDescriptor>();
        for (var declaring = type; declaring != null; declaring = declaring.BaseType)
        {
            foreach (var property in declaring.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (property.GetGetMethod() != null && property.GetIndexParameters().Length == 0 && names.Add(property.Name))
                {
                    properties.Add(new ReflectedPropertyDescriptor(property));
                }
            }
        }

        return properties;
    }

    public override object GetValue(object component)
        => _property.GetGetMethod()!.Invoke(component, BindingFlags.DoNotWrapExceptions, null, null, null);

    public override void SetValue(object component, object value)
        => _setter?.Invoke(component, BindingFlags.DoNotWrapExceptions, null, new[] { value }, null);

    public override bool CanResetValue(object component) => false;

    public override void ResetValue(object component)
    {
    }

    public override bool ShouldSerializeValue(object component) => true;

    // As TypeDescriptor does: the property, those of the same name and type it overrides or hides, then the type of the property. The
    // first attribute of a kind wins.
    private static Attribute[] GetAttributes(PropertyInfo property)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var attributes = new Dictionary<object, Attribute>();
        for (var type = property.DeclaringType; type != null; type = type.BaseType)
        {
            Add(type.GetProperty(property.Name, flags, null, property.PropertyType, Type.EmptyTypes, null));
        }

        for (var type = property.PropertyType; type != null; type = type.BaseType)
        {
            Add(type);
        }

        foreach (var type in property.PropertyType.GetInterfaces())
        {
            Add(type);
        }

        return attributes.Values.ToArray();

        void Add(MemberInfo member)
        {
            if (member != null)
            {
                foreach (Attribute attribute in member.GetCustomAttributes(typeof(Attribute), inherit: false))
                {
                    attributes.TryAdd(attribute.TypeId, attribute);
                }
            }
        }
    }

    // An override may give the getter only: the setter is then the one of a base type.
    private static MethodInfo FindSetter(PropertyInfo property)
    {
        var setter = property.GetSetMethod();
        var isOverride = property.GetGetMethod() is { IsVirtual: true } getter && getter.GetBaseDefinition() != getter;
        for (var type = property.DeclaringType!.BaseType; setter == null && isOverride && type != null; type = type.BaseType)
        {
            setter = type.GetProperty(property.Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)?.GetSetMethod();
        }

        return setter;
    }
}
