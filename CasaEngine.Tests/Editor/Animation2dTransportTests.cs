using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline.Playback;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The preview clock of a 2D animation behind the shared playback bar (ADR-0550).</summary>
public class Animation2dTransportTests
{
    private float _applied;

    private Animation2dPreviewTransport Create(float duration = 1f, bool assetLoops = false, params float[] keys)
    {
        var transport = new Animation2dPreviewTransport(time => _applied = time, times => times.AddRange(keys), () => { }, () => { });
        transport.SetAnimation(true, duration, assetLoops);
        return transport;
    }

    [Fact]
    public void Steps_GoFromKeyToKey_ThenToTheBounds()
    {
        var transport = Create(keys: new[] { 0.6f, 0.2f, 0.2f, 0.4f });

        foreach (float expected in new[] { 0.2f, 0.4f, 0.6f, 1f, 1f })
        {
            transport.StepFrame(1);
            Assert.Equal(expected, _applied);
        }

        foreach (float expected in new[] { 0.6f, 0.4f, 0.2f, 0f, 0f })
        {
            transport.StepFrame(-1);
            Assert.Equal(expected, _applied);
        }
    }

    [Fact]
    public void AStep_PausesThePreview()
    {
        var transport = Create(keys: new[] { 0.5f });
        transport.Play();

        transport.StepFrame(1);

        Assert.Equal(TimelineTransportStatus.Paused, transport.Status);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(30)]
    public void Speed_ScalesTheElapsedTime_WhateverTheFrameRate(int framesPerSecond)
    {
        var transport = Create(duration: 10f);
        transport.SetSpeed(0.5f);
        transport.Play();

        for (int frame = 0; frame < framesPerSecond; frame++)
        {
            transport.Advance(1f / framesPerSecond);
        }

        Assert.Equal(0.5, transport.TimeSeconds, 4);
    }

    [Theory]
    [InlineData(false, 1.0, false)]
    [InlineData(true, 0.25, true)]
    public void TheEnd_StopsOrWraps_FollowingTheViewLoop(bool loop, double time, bool keepsPlaying)
    {
        var transport = Create(assetLoops: !loop);
        transport.SetLoop(loop);
        transport.Play();

        transport.Advance(1.25f);

        Assert.Equal(time, transport.TimeSeconds, 4);
        Assert.Equal(keepsPlaying, transport.Status == TimelineTransportStatus.Playing);
    }

    [Fact]
    public void TheViewLoop_SurvivesARebuild_AndOtherwiseFollowsTheAsset()
    {
        var transport = Create(assetLoops: true);
        Assert.True(transport.Loop);

        transport.SetAnimation(true, 1f, false);
        Assert.False(transport.Loop);

        transport.SetLoop(true);
        transport.SetAnimation(true, 1f, false);
        Assert.True(transport.Loop);
    }

    [Fact]
    public void Play_AtTheEnd_StartsAgain()
    {
        var transport = Create();
        transport.SeekTo(1);

        transport.TogglePlayPause();

        Assert.Equal(0, transport.TimeSeconds);
        Assert.Equal(TimelineTransportStatus.Playing, transport.Status);
    }

    [Fact]
    public void WithoutAnimation_ItSaysWhy_AndDoesNotPlay()
    {
        var transport = Create(duration: 0f);

        transport.Play();

        Assert.Equal("This animation has nothing to play.", transport.UnavailableReason);
        Assert.Equal(TimelineTransportStatus.Paused, transport.Status);
        transport.SetAnimation(false, 0f, false);
        Assert.Equal("No document is open.", transport.UnavailableReason);
    }
}
