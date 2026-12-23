#nullable enable
using CasaEngine.Framework.Splines;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>ADR-0395: the ranges of a spline in the Inspector.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SplineRangeRowsTests : IDisposable
{
    private static readonly SplineRange Tunnel = new("tunnel", new SplineLocation(1, 0.25f), new SplineLocation(2, 0.5f));

    private readonly SplineEditorScene _scene = new();

    public SplineRangeRowsTests()
    {
        _scene.Spline.AddRange(Tunnel);
        _scene.Build();
    }

    public void Dispose() => _scene.Dispose();

    [Fact]
    public void TheEnd_IsWrittenAsOneEntry()
    {
        Assert.True(_scene.Tree.TryFind("Ranges/range0", out InspectorNode group));
        Assert.Equal("tunnel", group.DisplayName);
        Assert.False(group.IsExpandedByDefault);

        Assert.True(_scene.Property<float>("Ranges/range0/EndT").TrySetValue(0.75f));

        Assert.Equal(Tunnel with { End = new SplineLocation(2, 0.75f) }, _scene.Spline.GetRange(0));
        _scene.AssertOneEntry();
    }

    [Fact]
    public void TheNameAndTheStart_CanChange()
    {
        Assert.True(_scene.Property<string>("Ranges/range0/Name").TrySetValue("bridge"));
        _scene.Tree.TryFind("Ranges", out _);
        _scene.AssertOneEntry();
        _scene.Build();
        Assert.True(_scene.Property<int>("Ranges/range0/StartSegment").TrySetValue(0));
        Assert.Equal(new SplineLocation(0, 0.25f), _scene.Spline.GetRange(0).Start);
        _scene.AssertOneEntry();
        Assert.True(_scene.Property<float>("Ranges/range0/StartT").TrySetValue(0f));
        _scene.AssertOneEntry();
    }

    [Fact]
    public void AnEndOffTheCurve_IsRefused()
    {
        var segment = _scene.Property<int>("Ranges/range0/EndSegment");
        Assert.False(segment.TrySetValue(4));
        Assert.Contains("4 segments", segment.ErrorMessage);
        var parameter = _scene.Property<float>("Ranges/range0/EndT");
        Assert.False(parameter.TrySetValue(1.5f));
        Assert.Contains("between 0 and 1", parameter.ErrorMessage);
        var name = _scene.Property<string>("Ranges/range0/Name");
        Assert.False(name.TrySetValue(" "));
        _scene.AssertUnchanged();
    }

    [Fact]
    public void ARange_CanPassThroughTheJunction()
    {
        Assert.True(_scene.Property<int>("Ranges/range0/EndSegment").TrySetValue(0));

        Assert.True(_scene.Spline.IsInRange(0, new SplineLocation(3, 0.9f)));
        Assert.True(_scene.Spline.IsInRange(0, new SplineLocation(0, 0.1f)));
        Assert.False(_scene.Spline.IsInRange(0, new SplineLocation(0, 0.9f)));
        _scene.AssertOneEntry();
    }

    [Fact]
    public void AddAndRemove_AreOneEntryEach()
    {
        Assert.True(_scene.Editor.AddRange());
        Assert.Equal(new SplineRange("range", new SplineLocation(0, 0f), new SplineLocation(0, 1f)), _scene.Spline.GetRange(1));
        Assert.True(_scene.Editor.NeedsRebuild);
        _scene.AssertOneEntry();

        Assert.True(_scene.Editor.RemoveRange(0));
        Assert.Equal(0, _scene.Spline.RangeCount);
        _scene.AssertOneEntry();
    }

    [Fact]
    public void WithoutSegment_AddIsRefused_WithTheReason()
    {
        while (_scene.Spline.PointCount > 0)
        {
            _scene.Spline.RemovePoint(0);
        }

        _scene.Build();
        Assert.False(_scene.Editor.AddRange());
        Assert.Contains("0 segments", _scene.Property<int>("Spline/Points").ErrorMessage);
        _scene.AssertUnchanged();
    }
}
