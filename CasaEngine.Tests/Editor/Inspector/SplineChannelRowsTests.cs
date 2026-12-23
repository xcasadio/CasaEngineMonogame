#nullable enable
using CasaEngine.Framework.Splines;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>ADR-0395: the channels of a spline in the Inspector.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SplineChannelRowsTests : IDisposable
{
    private readonly SplineEditorScene _scene = new();

    public SplineChannelRowsTests()
    {
        _scene.Spline.AddChannel("width", 13.1f);
        _scene.Spline.AddChannel("roll", -0f, SplineChannelInterpolation.CatmullRom);
        _scene.Build();
    }

    public void Dispose() => _scene.Dispose();

    [Fact]
    public void AWidth_IsWrittenAtOnePoint_AsOneEntry()
    {
        Assert.True(_scene.Tree.TryFind("Channels/channel0", out InspectorNode group));
        Assert.Equal("width", group.DisplayName);
        Assert.False(group.IsExpandedByDefault);
        var width = _scene.Property<float>("Channels/channel0/point2");
        Assert.Equal(13.1f, width.GetValue());

        Assert.True(width.TrySetValue(20f));

        Assert.Equal([13.1f, 13.1f, 20f, 13.1f], Enumerable.Range(0, 4).Select(_scene.Spline.GetChannel(0).GetValue));
        Assert.Equal(20f, width.GetValue());
        _scene.AssertOneEntry();
    }

    [Fact]
    public void ARefusedValue_LeavesTheCurve()
    {
        var width = _scene.Property<float>("Channels/channel0/point2");
        Assert.False(width.TrySetValue(float.PositiveInfinity));
        Assert.Contains("finite", width.ErrorMessage);
        _scene.AssertUnchanged();
    }

    [Fact]
    public void ANameAlreadyUsed_IsRefused_AndANewOneRebuildsTheRows()
    {
        var name = _scene.Property<string>("Channels/channel1/Name");
        Assert.False(name.TrySetValue("width"));
        Assert.Contains("already has a channel", name.ErrorMessage);
        _scene.AssertUnchanged();

        Assert.True(name.TrySetValue("bank"));
        Assert.True(_scene.Editor.NeedsRebuild);
        Assert.Equal("bank", _scene.Spline.GetChannel(1).Name);
        _scene.AssertOneEntry();
    }

    [Fact]
    public void TheInterpolation_CanChange()
    {
        Assert.True(_scene.Property<SplineChannelInterpolation>("Channels/channel0/Interpolation").TrySetValue(SplineChannelInterpolation.Step));
        Assert.Equal(SplineChannelInterpolation.Step, _scene.Spline.GetChannel(0).Interpolation);
        _scene.AssertOneEntry();
    }

    [Fact]
    public void AddAndRemove_AreOneEntryEach()
    {
        Assert.True(_scene.Editor.AddChannel());
        Assert.Equal("channel", _scene.Spline.GetChannel(2).Name);
        Assert.Equal(4, _scene.Spline.GetChannel(2).ValueCount);
        Assert.True(_scene.Editor.NeedsRebuild);
        _scene.AssertOneEntry();

        Assert.True(_scene.Editor.RemoveChannel(0));
        Assert.Equal("roll", _scene.Spline.GetChannel(0).Name);
        _scene.AssertOneEntry();
    }

    [Fact]
    public void AnAddedChannel_TakesAFreeName()
    {
        _scene.Editor.AddChannel();
        _scene.Editor.AddChannel();
        Assert.Equal("channel 2", _scene.Spline.GetChannel(3).Name);
    }
}
