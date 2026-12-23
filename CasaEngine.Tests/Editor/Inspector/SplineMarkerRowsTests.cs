#nullable enable
using CasaEngine.Framework.Splines;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>ADR-0395: the markers of a spline in the Inspector.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SplineMarkerRowsTests : IDisposable
{
    private readonly SplineEditorScene _scene = new();

    public SplineMarkerRowsTests() => _scene.Build();

    public void Dispose() => _scene.Dispose();

    [Fact]
    public void TheFirstMarker_CanBeAdded()
    {
        Assert.True(_scene.Editor.AddMarker());
        Assert.Equal(new SplineMarker("marker", Vector3.Zero, 0f), _scene.Spline.GetMarker(0));
        Assert.True(_scene.Editor.NeedsRebuild);
        _scene.AssertOneEntry();
    }

    [Fact]
    public void EachField_IsOneEntry()
    {
        AddThree();
        Assert.True(_scene.Tree.TryFind("Markers/marker1", out InspectorNode group));
        Assert.Equal("1: m1", group.DisplayName);
        Assert.False(group.IsExpandedByDefault);

        Assert.True(_scene.Property<Vector3>("Markers/marker1/Position").TrySetValue(Vector3.One));
        Assert.Equal(new SplineMarker("m1", Vector3.One, 1f), _scene.Spline.GetMarker(1));
        _scene.AssertOneEntry();

        Assert.True(_scene.Property<float>("Markers/marker1/Value").TrySetValue(9f));
        Assert.Equal(9f, _scene.Spline.GetMarker(1).Value);
        _scene.AssertOneEntry();

        Assert.True(_scene.Property<string>("Markers/marker1/Name").TrySetValue("width"));
        Assert.Equal("width", _scene.Spline.GetMarker(1).Name);
        _scene.AssertOneEntry();
    }

    [Fact]
    public void ARefusedValue_LeavesTheCurve()
    {
        AddThree();
        var value = _scene.Property<float>("Markers/marker1/Value");
        Assert.False(value.TrySetValue(float.NaN));
        Assert.Contains("finite", value.ErrorMessage);
        Assert.False(_scene.Property<string>("Markers/marker1/Name").TrySetValue(string.Empty));
        _scene.AssertUnchanged();
    }

    [Fact]
    public void Remove_KeepsTheOrderOfTheOthers()
    {
        AddThree();
        Assert.True(_scene.Editor.RemoveMarker(1));
        Assert.Equal(["m0", "m2"], new[] { _scene.Spline.GetMarker(0).Name, _scene.Spline.GetMarker(1).Name });
        _scene.AssertOneEntry();
    }

    private void AddThree()
    {
        for (int index = 0; index < 3; index++)
        {
            _scene.Spline.AddMarker(new SplineMarker($"m{index}", new Vector3(index, 0f, -0f), index));
        }

        _scene.Build();
    }
}
