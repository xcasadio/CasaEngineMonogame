using System;
using System.Collections.Generic;
using System.ComponentModel;
using CasaEngine.Framework.DebugTools.Internal;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The rule of the engine (<see cref="InspectableProperties"/>, ADR-0511) under the names the editor uses: the editor does
/// not see the internals of the engine, this assembly does.
/// </summary>
internal static class EditorPropertyRules
{
    public static HashSet<string> UnsupportedPropertyNames => InspectableProperties.UnsupportedPropertyNames;

    public static bool IsSupportedType(Type type) => InspectableProperties.IsSupportedType(type);

    public static bool CanEditProperty(PropertyDescriptor property) => InspectableProperties.CanEditProperty(property);

    public static IReadOnlyList<PropertyDescriptor> GetEditableProperties(object target)
        => InspectableProperties.GetEditableProperties(target);

    public static PropertyDescriptor FindEditableProperty(object target, string name)
        => InspectableProperties.FindEditableProperty(target, name);
}

/// <summary>The descriptors of a type that can be unloaded, as the engine reads them.</summary>
internal static class ReflectedPropertyDescriptor
{
    public static IReadOnlyList<PropertyDescriptor> GetProperties(Type type)
        => CasaEngine.Framework.DebugTools.Internal.ReflectedPropertyDescriptor.GetProperties(type);
}
