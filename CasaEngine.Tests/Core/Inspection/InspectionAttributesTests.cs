using System.Reflection;
using CasaEngine.Core.Inspection;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Core.Inspection;

public sealed class InspectionAttributesTests
{
    [Fact]
    public void The_Attributes_Are_Read_From_Annotated_Component_Properties()
    {
        var outerCone = typeof(LightComponent).GetProperty(nameof(LightComponent.OuterConeAngleDegrees))!.GetCustomAttribute<InspectorRangeAttribute>();
        Assert.NotNull(outerCone);
        Assert.Equal(0.0, outerCone.Minimum);
        Assert.Equal(89.0, outerCone.Maximum);

        Assert.Equal(0.1, typeof(LightComponent).GetProperty(nameof(LightComponent.Intensity))!.GetCustomAttribute<InspectorStepAttribute>()!.Step);
        Assert.NotNull(typeof(LightComponent).GetProperty(nameof(LightComponent.SpecularColor))!.GetCustomAttribute<InspectorAdvancedAttribute>());
        Assert.NotNull(typeof(PerspectiveCameraComponent).GetProperty(nameof(PerspectiveCameraComponent.PictureScale))!.GetCustomAttribute<InspectorAdvancedAttribute>());
        Assert.Null(typeof(LightComponent).GetProperty(nameof(LightComponent.Color))!.GetCustomAttribute<InspectorAdvancedAttribute>());
    }

    [Theory]
    [InlineData(2.0, 1.0)]
    [InlineData(double.NaN, 1.0)]
    [InlineData(0.0, double.NaN)]
    public void An_Invalid_Range_Is_Refused(double minimum, double maximum)
        => Assert.Throws<ArgumentException>(() => new InspectorRangeAttribute(minimum, maximum));

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void An_Invalid_Step_Is_Refused(double step)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new InspectorStepAttribute(step));
}
