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

    [Theory]
    [InlineData(typeof(Hiding))]
    [InlineData(typeof(HidingWithOwnAttributes))]
    [InlineData(typeof(HidingWithAnotherType))]
    [InlineData(typeof(Overriding))]
    public void APropertyThatHidesOrOverridesAnother_IsTheOneOfTypeDescriptor(Type type)
    {
        Assert.Equal(
            Describe(type, TypeDescriptor.GetProperties(type).Cast<PropertyDescriptor>()),
            Describe(type, ReflectedPropertyDescriptor.GetProperties(type)));
    }

    [Fact]
    public void ARefusedProperty_StaysRefused_WhenItIsHidden()
    {
        var properties = ReflectedPropertyDescriptor.GetProperties(typeof(Hiding));

        Assert.False(EditorPropertyRules.CanEditProperty(properties.Single(property => property.Name == nameof(Base.Locked))));
        Assert.False(EditorPropertyRules.CanEditProperty(properties.Single(property => property.Name == nameof(Base.Unseen))));
        Assert.False(EditorPropertyRules.CanEditProperty(properties.Single(property => property.Name == nameof(Base.OfLockedType))));
        Assert.Equal("Shown name", properties.Single(property => property.Name == nameof(Base.Named)).DisplayName);
    }

    private static IEnumerable<string> Describe(Type type, IEnumerable<PropertyDescriptor> properties)
        => properties
            .Where(property => EditorPropertyRules.IsSupportedType(property.PropertyType))
            .Select(property => $"{type.Name}.{property.Name} {property.PropertyType} '{property.DisplayName}' {EditorPropertyRules.CanEditProperty(property)}");

    [ReadOnly(true)]
    public enum LockedMode { Slow, Fast }

    public class Base
    {
        public float First { get; set; }
        [ReadOnly(true)] public virtual float Locked { get; set; }
        [Browsable(false)] public virtual float Unseen { get; set; }
        [DisplayName("Shown name")] public virtual float Named { get; set; }
        public LockedMode OfLockedType { get; set; }
    }

    public class Hiding : Base
    {
        public float Own { get; set; }
        public new float Named { get; set; }
        public new float Locked { get; set; }
        public new float Unseen { get; set; }
    }

    public class HidingWithOwnAttributes : Base
    {
        [ReadOnly(false)] public new float Locked { get; set; }
        [Browsable(true)] public new float Unseen { get; set; }
        [DisplayName("Another name")] public new float Named { get; set; }
        [ReadOnly(false)] public new LockedMode OfLockedType { get; set; }
    }

    public class HidingWithAnotherType : Base
    {
        public new int Locked { get; set; }
        public new int Unseen { get; set; }
        public new string Named { get; set; }
    }

    public class Overriding : Base
    {
        public override float Locked { get; set; }
        public override float Unseen { get => 0; }
        public override float Named { get; set; }
    }
}
