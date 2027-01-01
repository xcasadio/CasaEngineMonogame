using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockBaselineTests;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockTests;

namespace CasaEngine.Tests.Effects;

/// <summary>The screen veil played by an effect (ADR-0434 D7, D8): its values, its end and its render time.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectScreenVeilTests : IDisposable
{
    private static readonly Vector3 Orange = new(1f, 0.5f, 0f);

    private readonly CapturingLogger _logger = new();

    public VisualEffectScreenVeilTests()
    {
        Logs.AddLogger(_logger);
    }

    public void Dispose() => Logs.RemoveLogger(_logger);

    private static VisualEffectScreenVeilElement Veil(int start = 0, int? end = null, EffectTrack opacity = null)
    {
        var element = new VisualEffectScreenVeilElement
        {
            StartSeconds = start / (double)Rate,
            EndSeconds = end / (double?)Rate,
        };
        var color = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear);
        color.AddVectorKey(0.0, Orange);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, color));
        if (opacity != null)
        {
            element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        }

        return element;
    }

    // One tenth more at each step.
    private static EffectTrack Rising() => BaselineFixture.Number(EffectTrackInterpolation.Linear, (0.0, 0f), (10.0 / Rate, 1f));

    private static (TrackedScene Scene, ScreenEffectService Service) NewScene(bool directorHasClock = false)
    {
        var scene = new TrackedScene(attachBody: false, directorHasClock: directorHasClock);
        var service = new ScreenEffectService();
        scene.Director.EffectHost = new Host(service);
        return (scene, service);
    }

    private static int DrawnAlpha(TrackedScene scene, ScreenVeil veil)
    {
        int alpha = 0;
        scene.Drawn(() => alpha = veil.TryGetDrawColor(out Color color) ? color.A : 0);
        return alpha;
    }

    [Fact]
    public void ThreeFlashes_AreThreeOpacityKeys_AndTheVeilLeavesWithItsElement()
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene();
        EffectTrack flashes = BaselineFixture.Number(EffectTrackInterpolation.Step,
            (0.0, 0f), (1.0 / Rate, 1f), (2.0 / Rate, 0f), (3.0 / Rate, 1f), (4.0 / Rate, 0f), (5.0 / Rate, 1f), (6.0 / Rate, 0f));
        scene.Play(Veil(end: 8, opacity: flashes));
        ScreenVeil veil = Assert.Single(service.Veils);
        Assert.Same(scene.Fixture.World, veil.World);

        var lit = new List<float> { veil.Opacity };
        for (int step = 1; step < 8; step++)
        {
            scene.Frame();
            lit.Add(veil.Opacity);
        }

        Assert.Equal([0f, 1f, 0f, 1f, 0f, 1f, 0f, 0f], lit);
        Assert.Equal(Orange, veil.Color);
        scene.Frame();
        Assert.Empty(service.Veils);
        Assert.False(service.Active);
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void AHeldVeil_IsOpaqueWithoutAnOpacityTrack_FromItsStartToItsEnd()
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene();
        VisualEffectScreenVeilElement element = Veil(start: 2, end: 4);
        element.Blend = SpriteBlendMode.Subtractive;
        element.Layer = ScreenEffectLayer.AboveUI;
        element.SortOrder = 300;
        scene.Play(element);
        ScreenVeil veil = Assert.Single(service.Veils);
        Assert.Equal((SpriteBlendMode.Subtractive, ScreenEffectLayer.AboveUI, 300), (veil.Blend, veil.Layer, veil.SortOrder));

        for (int step = 1; step <= 5; step++)
        {
            scene.Frame();
            Assert.Equal(step is 2 or 3 ? 1f : 0f, veil.Opacity);
            Assert.Equal(step < 4 ? 1 : 0, service.Veils.Count);
        }
    }

    [Fact]
    public void TheVisibleTrack_HidesTheVeil()
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene();
        VisualEffectScreenVeilElement element = Veil();
        var visible = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
        visible.AddBooleanKey(0.0, true);
        visible.AddBooleanKey(1.0 / Rate, false);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, visible));
        scene.Play(element);
        Assert.Equal(1f, service.Veils[0].Opacity);
        scene.Frame();
        Assert.Equal(0f, service.Veils[0].Opacity);
    }

    [Fact]
    public void TheVeils_AreHeldInTheOrderOfTheElements_WhateverTheirStart()
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene();
        VisualEffectScreenVeilElement late = Veil(start: 3);
        late.Blend = SpriteBlendMode.Additive;
        scene.Play(late, Veil());
        scene.Frame();
        Assert.Equal([SpriteBlendMode.Additive, SpriteBlendMode.AlphaBlend], service.Veils.Select(veil => veil.Blend));
    }

    [Fact]
    public void AVeil_IsDrawnByStep_OnTheClockOfTheDirector()
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene(directorHasClock: true);
        scene.Play(Veil(end: 4, opacity: Rising()));
        ScreenVeil veil = Assert.Single(service.Veils);
        scene.Frame();
        scene.Frame();
        scene.Frame();

        // Step 3 committed: step 2 is drawn until alpha reaches 1.
        Assert.Equal(0.3f, veil.Opacity, 5);
        Assert.Equal(51, DrawnAlpha(scene, veil));

        // Step 4 ends its logic: step 3 is still drawn, then nothing.
        scene.Frame();
        Assert.Equal(0f, veil.Opacity);
        Assert.Equal(1, scene.Director.DrawnEndedElementCount);
        Assert.InRange(DrawnAlpha(scene, veil), 76, 77);
        scene.Clock.Advance(StepSeconds);
        Assert.Equal(0, DrawnAlpha(scene, veil));
        scene.Frame(advance: 0d);
        scene.Frame();
        Assert.Empty(service.Veils);
        Assert.Equal(0, scene.Director.DrawnEndedElementCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStoppedEffect_RemovesItsVeilAtOnce(bool directorHasClock)
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene(directorHasClock);
        int id = scene.Play(Veil(end: 1), Veil());
        scene.Frame();
        Assert.NotEmpty(service.Veils);

        scene.Director.StopEffect(id);

        Assert.Empty(service.Veils);
        Assert.Equal(0, scene.Director.DrawnEndedElementCount);
    }

    [Fact]
    public void AStoppedPlay_RemovesTheVeilOfItsEffect()
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene();
        Guid effectId = scene.Fixture.Add(scene.Effect(Veil()), "owned");
        scene.Director.Play(new CutsceneAsset { Name = "owner", RootAction = new PlayEffectCutsceneActionData { EffectAssetId = effectId, Wait = true } });
        scene.Frame();
        Assert.Equal(1f, Assert.Single(service.Veils).Opacity);

        scene.Director.Stop();

        Assert.Empty(service.Veils);
    }

    [Fact]
    public void AnEffectThatCannotStart_LeavesNoVeil()
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene();
        VisualEffectMeshElement lost = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Nobody" });
        Assert.Equal(0, scene.Director.PlayEffect(scene.Effect(Veil(), lost)));
        Assert.Empty(service.Veils);
    }

    [Fact]
    public void WithoutAScreenEffectService_TheElementIsNamedOnce_AndTheEffectGoesOn()
    {
        var scene = new TrackedScene(attachBody: false);
        scene.Play(Veil(start: 1, end: 3));
        for (int frame = 0; frame < 4; frame++)
        {
            scene.Frame();
        }

        Assert.Contains("no screen effect service", Assert.Single(_logger.Warnings), StringComparison.Ordinal);
        Assert.Equal(1, scene.Director.EffectCount);
    }

    [Fact]
    public void AVeilRemovedWithItsWorld_IsNotBroughtBackByTheEffect()
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene();
        scene.Play(Veil());
        service.RemoveVeilsOf(scene.Fixture.World);
        scene.Frame();
        scene.Director.StopEffects();
        Assert.Empty(service.Veils);
    }

    [Fact]
    public void AStepACommitAndADraw_AllocateNothing()
    {
        (TrackedScene scene, ScreenEffectService service) = NewScene(directorHasClock: true);
        scene.Play(Veil(opacity: Rising()), Veil(end: 7));
        ScreenVeil veil = service.Veils[0];
        for (int frame = 0; frame < 4; frame++)
        {
            Run();
        }

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 8; frame++)
        {
            Run();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Run()
        {
            scene.Frame(advance: StepSeconds);
            scene.Clock.OpenRenderScope();
            veil.TryGetDrawColor(out _);
            scene.Clock.CloseRenderScope();
        }
    }

    private sealed class Host(ScreenEffectService screenEffects) : ICutsceneEffectHost
    {
        public AudioService Audio => null;

        public ScreenEffectService ScreenEffects { get; } = screenEffects;

        public bool AllowGameRequest(CutsceneActionData action) => false;
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }

        public void WriteTrace(string msg) { }

        public void WriteDebug(string msg) { }

        public void WriteInfo(string msg) { }

        public void WriteWarning(string msg) => Warnings.Add(msg);

        public void WriteError(string msg) { }
    }
}
