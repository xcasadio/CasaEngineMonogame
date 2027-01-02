using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Editor.Inspector;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The particle preview behind the shared playback bar (ADR-0550), and the single set of its buttons.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParticleTransportTests : IDisposable
{
    private static readonly GameTime Tick = new(TimeSpan.Zero, TimeSpan.FromTicks(166667));

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-particle-transport-" + Guid.NewGuid().ToString("N"));
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(620, 480);
    private readonly ParticleAssetInspectorPanel _panel;
    private readonly ParticlePreviewViewport _preview;

    public ParticleTransportTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        _panel = new ParticleAssetInspectorPanel(_harness.Window, ParticleAssetInspectorPanelTests.CreateRuntime(_projectDirectory), null);
        _preview = _panel.Preview;
    }

    public void Dispose()
    {
        _panel.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_projectDirectory, recursive: true);
    }

    private ParticleEffectAsset Load(bool looping)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Looping = looping, Duration = 0.5f };
        emitter.GetOrAddModule<RateModule>().Rate = 60f;
        var asset = new ParticleEffectAsset { Name = "Transport", Seed = 7u };
        asset.Emitters.Add(emitter);
        _panel.LoadAsset(asset, Path.Combine(_projectDirectory, "transport.particle"));
        return asset;
    }

    private void FinishSeek()
    {
        for (int update = 0; update < 100 && _preview.IsSeeking; update++)
        {
            _preview.Update(Tick);
        }
    }

    [Fact]
    public void TheOpeningStatus_WritesTheTimeWithAPoint_WhateverTheCultureOfTheMachine()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        try
        {
            Load(looping: false);

            Assert.Contains(_preview.GetAutomationStateSnapshot(), line => Regex.IsMatch(line, @"First visible particles at \d+\.\d{2} s\.$"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void AChangeThatThrows_IsNotReportedAsApplied()
    {
        Load(looping: false);
        _panel.TimelineDataChanged += () => throw new InvalidOperationException("the timeline broke");

        bool applied = _panel.TryApplyPropertyValue("emitter0.duration", "0.25", out string error);

        Assert.False(applied);
        Assert.Contains("the timeline broke", error);
    }

    [Fact]
    public void Start_ShowsStepZero_AtOnce_AndPlayCanFollow()
    {
        Load(looping: false);
        _preview.SeekTo(0.2);
        FinishSeek();

        _preview.GoToStart();

        Assert.Equal(0, _preview.PreviewStep);
        Assert.Equal(TimelineTransportStatus.Paused, _preview.Status);
        _preview.TogglePlayPause();
        Assert.Equal(TimelineTransportStatus.Playing, _preview.Status);
    }

    [Fact]
    public void TheTailOfAnEffect_IsNotItsEnd_UntilNoParticleIsLeft()
    {
        Load(looping: false);
        ITimelineTransport transport = _preview;
        _preview.SeekTo(_preview.DurationSeconds!.Value);
        FinishSeek();
        Assert.False(transport.IsAtEnd);

        _preview.TogglePlayPause();
        for (int update = 0; update < 600 && _preview.IsPlaying; update++)
        {
            _preview.Update(Tick);
        }

        Assert.True(transport.IsAtEnd);
    }

    [Fact]
    public void AStepBack_ReplaysToThePreviousStep_Paused()
    {
        Load(looping: true);
        for (int step = 0; step < 12; step++)
        {
            _preview.StepFrame(1);
        }

        int reached = _preview.PreviewStep;
        _preview.StepFrame(-1);
        FinishSeek();

        Assert.Equal(reached - 1, _preview.PreviewStep);
        Assert.Equal(TimelineTransportStatus.Paused, _preview.Status);
    }

    [Fact]
    public void ALongMove_CanBeCancelled_AndPlayPauseCancelsIt()
    {
        Load(looping: true);
        _preview.SeekTo(10);
        _preview.Update(Tick);
        Assert.Equal(TimelineTransportStatus.Seeking, _preview.Status);
        Assert.InRange(_preview.SeekProgress, 0f, 0.5f);

        _preview.TogglePlayPause();

        Assert.Equal(TimelineTransportStatus.Paused, _preview.Status);
        Assert.True(_preview.PreviewStep < 600);
    }

    [Fact]
    public void ALoopingEffect_HasNoEnd_AndTheViewLoopGivesOne_WithoutTouchingTheAsset()
    {
        ParticleEffectAsset asset = Load(looping: true);
        Assert.Null(_preview.DurationSeconds);

        _preview.SetLoop(false);
        _preview.SetSpeed(0.25f);

        Assert.Equal(0.5, _preview.DurationSeconds!.Value, 5);
        Assert.True(asset.Emitters[0].Looping);
        Assert.False(_panel.IsDirty);
    }

    [Fact]
    public void Speed_ChangesHowManyStepsASecondPlays()
    {
        Load(looping: true);
        _preview.GoToStart();
        _preview.SetSpeed(0.5f);
        _preview.TogglePlayPause();

        for (int update = 0; update < 60; update++)
        {
            _preview.Update(Tick);
        }

        Assert.InRange(_preview.PreviewStep, 29, 31);
    }

    [Fact]
    public void TheViewportToolbar_KeepsNoPlaybackButton()
    {
        Load(looping: true);
        var toolbar = _preview.CreateViewportToolbar(() => { });
        _harness.Window.SetContent(toolbar);

        var button = Assert.Single(toolbar.TraverseVisualTree<MGButton>());
        Assert.Contains(button.TraverseVisualTree<MGTextBlock>(), text => text.Text == "Frame effect");
    }

    [Fact]
    public void TheTimeline_DrivesThisPreview()
    {
        Load(looping: true);
        var timeline = new ParticleTimelinePanel(_harness.Window);
        timeline.SetDocument(_panel);

        Assert.Same(_preview, timeline.Bar.Transport);
        Assert.Same(_preview, timeline.Timeline.Transport);
        timeline.SetDocument(null);
        Assert.Null(timeline.Bar.Transport);
    }
}
