using System.Reflection;
using Xunit;

namespace CasaEngine.Tests;

/// <summary>Reads and writes, by reflection, the members a test cannot reach.</summary>
internal static class TestReflection
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>The field of the runtime type of <paramref name="target"/>.</summary>
    public static object GetField(object target, string fieldName) => GetField(target.GetType(), target, fieldName);

    /// <summary>The field declared by <paramref name="declaringType"/>.</summary>
    public static object GetField(Type declaringType, object target, string fieldName)
        => Field(declaringType, fieldName).GetValue(target)!;

    public static T GetField<T>(object target, string fieldName) => (T)GetField(target, fieldName);

    public static T GetField<T>(Type declaringType, object target, string fieldName)
        => (T)GetField(declaringType, target, fieldName);

    public static void SetField(object target, string fieldName, object? value)
        => SetField(target.GetType(), target, fieldName, value);

    public static void SetField(Type declaringType, object target, string fieldName, object? value)
        => Field(declaringType, fieldName).SetValue(target, value);

    /// <summary>Writes the field behind an auto property that has no setter the test can call.</summary>
    public static void SetBackingField(object target, string propertyName, object? value)
        => SetBackingField(target.GetType(), target, propertyName, value);

    public static void SetBackingField(Type declaringType, object target, string propertyName, object? value)
        => SetField(declaringType, target, $"<{propertyName}>k__BackingField", value);

    /// <summary>Calls the setter of a property declared by <typeparamref name="TTarget"/>.</summary>
    public static void SetProperty<TTarget, TValue>(TTarget target, string propertyName, TValue value)
    {
        PropertyInfo? property = typeof(TTarget).GetProperty(propertyName, Members);
        Assert.NotNull(property);
        property.SetValue(target, value);
    }

    private static FieldInfo Field(Type type, string fieldName)
    {
        FieldInfo? field = type.GetField(fieldName, Members);
        Assert.True(field != null, $"{type.Name} has no field '{fieldName}'.");
        return field!;
    }
}
