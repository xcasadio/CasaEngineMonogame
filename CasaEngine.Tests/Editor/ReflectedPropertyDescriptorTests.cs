using System.ComponentModel;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The remote commands show the component of a plugin as they show one of the engine, though they read it another way.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ReflectedPropertyDescriptorTests
{
    [Fact]
    public void ThePropertiesTheCommandsCanShow_AreThoseOfTypeDescriptor()
    {
        var types = ElementFactory.GetDerivedTypesFrom<EntityComponent>().Where(type => type.Assembly == typeof(EntityComponent).Assembly).ToList();
        Assert.True(types.Count > 20);
        foreach (var type in types)
        {
            Assert.Equal(
                Describe(type, TypeDescriptor.GetProperties(type).Cast<PropertyDescriptor>()),
                Describe(type, ReflectedPropertyDescriptor.GetProperties(type)));
        }
    }

    private static IEnumerable<string> Describe(Type type, IEnumerable<PropertyDescriptor> properties)
        => properties
            .Where(property => EditorPropertyRules.IsSupportedType(property.PropertyType))
            .Select(property => $"{type.Name}.{property.Name} {property.PropertyType} '{property.DisplayName}' {EditorPropertyRules.CanEditProperty(property)}")
            .Order(StringComparer.Ordinal);
}
