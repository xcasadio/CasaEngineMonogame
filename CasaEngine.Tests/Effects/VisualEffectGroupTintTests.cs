using CasaEngine.Core.Logging;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockBaselineTests;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockTests;

namespace CasaEngine.Tests.Effects;

/// <summary>The tint of a render group played by an effect (ADR-0436 D5, D6): its values, its end and its render time.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectGroupTintTests : IDisposable
{
    private const string Scenery = "scenery";
    private static readonly Vector3 Night = new(0f, 0f, 0.5f);

    private readonly CapturingLogger _logger = new();

    public VisualEffectGroupTintTests()
    {
        Logs.AddLogger(_logger);
    }

    public void Dispose() => Logs.RemoveLogger(_logger);

    // The amount goes up by one tenth per step.
    private static VisualEffectGroupTintElement Tint(int start = 0, int? end = null, string group = Scenery)
    {
        var element = new VisualEffectGroupTintElement
        {
            Group = group,
            StartSeconds = start / (double)Rate,
            EndSeconds = end / (double?)Rate,
        };
        var color = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear);
        color.AddVectorKey(0.0, Night);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintColor, color));
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount,
            BaselineFixture.Number(EffectTrackInterpolation.Linear, (0.0, 0f), (10.0 / Rate, 1f))));
        return element;
    }

    private static Entity AddFloor(TrackedScene scene)
    {
        var floor = new Entity { Name = "Floor", RootComponent = new TransformComponent() };
        floor.AddComponent(new RenderGroupComponent { Group = Scenery });
        scene.Fixture.World.AddRuntimeEntityImmediate(floor);
        return floor;
    }

    private static RenderGroupSystem Groups(TrackedScene scene) => scene.Fixture.World.RuntimeSystems.RenderGroups;

    private static float DrawnAmount(TrackedScene scene, Entity floor)
    {
        float amount = -1f;
        scene.Drawn(() => amount = Groups(scene).GetDrawnTint(floor).Amount);
        return amount;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTint_FollowsItsTracksFromItsStartToItsEnd(bool directorHasClock)
    {
        var scene = new TrackedScene(directorHasClock: directorHasClock);
        AddFloor(scene);
        scene.Play(Tint(start: 2, end: 5));
        Assert.Equal(0f, Groups(scene).GetTint(Scenery).Amount);

        for (int step = 1; step <= 6; step++)
        {
            scene.Frame();
            RenderGroupTint tint = Groups(scene).GetTint(Scenery);
            Assert.Equal(step is >= 2 and < 5 ? step / 10f : 0f, tint.Amount, 5);
            if (step is >= 2 and < 5)
            {
                Assert.Equal(Night, tint.Color);
            }
        }

        scene.Frame();
        Assert.False(Groups(scene).HasTints);
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void AnEffectWithoutAnAnchor_IsDrawnOnTheClockOfTheDirector()
    {
        var scene = new TrackedScene(attachBody: false, directorHasClock: true);
        Entity floor = AddFloor(scene);
        scene.Play(Tint(start: 0, end: 4));
        scene.Frame();
        scene.Frame();
        scene.Frame(advance: StepSeconds);

        // Step 3 committed: step 2 is drawn until alpha reaches 1.
        Assert.Equal(0.2f, DrawnAmount(scene, floor), 5);
        Assert.Equal(0.3f, Groups(scene).GetTint(Scenery).Amount, 5);

        // Step 4 ends its logic: step 3 is still drawn, then nothing.
        scene.Frame();
        Assert.Equal(0f, Groups(scene).GetTint(Scenery).Amount);
        Assert.Equal(1, scene.Director.DrawnEndedElementCount);
        Assert.Equal(0.3f, DrawnAmount(scene, floor), 5);
        scene.Clock.Advance(StepSeconds);
        Assert.Equal(0f, DrawnAmount(scene, floor));
        scene.Frame(advance: 0d);
        scene.Frame();
        Assert.False(Groups(scene).HasTints);
        Assert.Equal(0, scene.Director.DrawnEndedElementCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStoppedEffect_GivesThePictureBackAtOnce(bool directorHasClock)
    {
        var scene = new TrackedScene(directorHasClock: directorHasClock);
        Entity floor = AddFloor(scene);
        int id = scene.Play(Tint());
        scene.Frame();
        scene.Frame();
        Assert.True(Groups(scene).HasTints);

        scene.Director.StopEffect(id);

        Assert.False(Groups(scene).HasTints);
        Assert.Equal(0f, DrawnAmount(scene, floor));
    }

    [Fact]
    public void AStoppedEffect_RemovesItsTintThatWaitsForItsLastDrawnStep()
    {
        var scene = new TrackedScene(directorHasClock: true);
        AddFloor(scene);
        int id = scene.Play(Tint(start: 0, end: 1));
        scene.Frame();
        Assert.Equal(1, scene.Director.DrawnEndedElementCount);

        scene.Director.StopEffect(id);

        Assert.Equal(0, scene.Director.DrawnEndedElementCount);
        Assert.False(Groups(scene).HasTints);
    }

    [Fact]
    public void AnEffectPlayedAgain_LeavesNoTintBehind()
    {
        var scene = new TrackedScene();
        AddFloor(scene);
        VisualEffectAsset effect = scene.Effect(10, Tint());
        for (int play = 0; play < 3; play++)
        {
            Assert.True(scene.Director.PlayEffect(effect) > 0, scene.Director.LastEffectFailure);
            scene.Frame();
            scene.Frame();
            Assert.Equal(0.2f, Groups(scene).GetTint(Scenery).Amount, 5);
            for (int step = 3; step <= 10; step++)
            {
                scene.Frame();
            }

            Assert.Equal(0, scene.Director.EffectCount);
            Assert.False(Groups(scene).HasTints);
        }
    }

    [Fact]
    public void ACompletedPlay_LeavesTheLastStepDrawn_AndAStoppedPlayRemovesTheTintAtOnce()
    {
        (TrackedScene completed, Entity floor) = PlayInAPlay();
        for (int frame = 0; frame < 4 && completed.Director.IsPlaying; frame++)
        {
            completed.Frame();
        }

        Assert.False(completed.Director.IsPlaying);
        Assert.Equal(1, completed.Director.DrawnEndedElementCount);
        Assert.Equal(0f, Groups(completed).GetTint(Scenery).Amount);
        Assert.True(DrawnAmount(completed, floor) > 0f);
        completed.Frame();
        completed.Frame();
        Assert.False(Groups(completed).HasTints);

        (TrackedScene stopped, _) = PlayInAPlay();
        Assert.True(Groups(stopped).HasTints);
        stopped.Director.Stop();
        Assert.False(Groups(stopped).HasTints);
        Assert.Equal(0, stopped.Director.DrawnEndedElementCount);

        static (TrackedScene, Entity) PlayInAPlay()
        {
            var scene = new TrackedScene(directorHasClock: true);
            Entity floor = AddFloor(scene);
            Guid effectId = scene.Fixture.Add(scene.Effect(Tint()), "owned");
            var sequence = new SequenceCutsceneActionData();
            sequence.Actions.Add(new PlayEffectCutsceneActionData { EffectAssetId = effectId, Wait = false });
            sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 3f * (float)StepSeconds });
            scene.Director.Play(new CutsceneAsset { Name = "owner", RootAction = sequence });
            scene.Frame();
            scene.Frame();
            return (scene, floor);
        }
    }

    [Fact]
    public void TwoElementsOnOneGroup_ApplyInTheOrderOfTheFile_WhateverTheirStart()
    {
        var scene = new TrackedScene();
        AddFloor(scene);
        VisualEffectGroupTintElement first = Tint(start: 2);
        VisualEffectGroupTintElement second = Tint(start: 0);
        Replace(first, new Vector3(1f, 0f, 0f));
        Replace(second, new Vector3(0f, 1f, 0f));
        scene.Play(first, second);
        scene.Frame();
        scene.Frame();
        scene.Frame();

        // White, then 0.3 of red, then 0.3 of green: the second element applies over the first one.
        RenderGroupTint tint = Groups(scene).GetTint(Scenery);
        Vector3 expected = Vector3.Lerp(Vector3.Lerp(Vector3.One, new Vector3(1f, 0f, 0f), 0.3f), new Vector3(0f, 1f, 0f), 0.3f);
        Vector3 actual = Vector3.Lerp(Vector3.One, tint.Color, tint.Amount);
        Assert.Equal(expected.X, actual.X, 5);
        Assert.Equal(expected.Y, actual.Y, 5);
        Assert.Equal(expected.Z, actual.Z, 5);

        static void Replace(VisualEffectGroupTintElement element, Vector3 color)
        {
            var track = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear);
            track.AddVectorKey(0.0, color);
            element.Tracks[0] = new VisualEffectPropertyTrack(VisualEffectProperty.TintColor, track);
        }
    }

    [Fact]
    public void AGroupNobodyIsIn_IsNamedOnceByAWarning_AndTheEffectGoesOn()
    {
        var scene = new TrackedScene();
        scene.Play(Tint(start: 1, end: 3, group: "nowhere"));
        for (int frame = 0; frame < 4; frame++)
        {
            scene.Frame();
        }

        string warning = Assert.Single(_logger.Warnings);
        Assert.Contains("'nowhere'", warning, StringComparison.Ordinal);
        Assert.Equal(1, scene.Director.EffectCount);
    }

    [Fact]
    public void AClearedWorld_AndAnEffectThatGoesOn_DoNotMeet()
    {
        var scene = new TrackedScene();
        AddFloor(scene);
        scene.Play(Tint());
        scene.Frame();
        Groups(scene).Clear();
        scene.Frame();
        Assert.False(Groups(scene).HasTints);
    }

    [Fact]
    public void AnEffectThatCannotStart_LeavesNoTint()
    {
        var scene = new TrackedScene();
        AddFloor(scene);
        VisualEffectMeshElement lost = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Nobody" });
        Assert.Equal(0, scene.Director.PlayEffect(scene.Effect(Tint(), lost)));
        Assert.False(Groups(scene).HasTints);
    }

    [Fact]
    public void AStepACommitAndADraw_AllocateNothing()
    {
        var scene = new TrackedScene(directorHasClock: true);
        Entity floor = AddFloor(scene);
        scene.Play(Tint(), Tint(start: 0, end: 7));
        for (int frame = 0; frame < 4; frame++)
        {
            Run();
        }

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 8; frame++)
        {
            Run();
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);

        void Run()
        {
            scene.Frame(advance: StepSeconds);
            scene.Clock.OpenRenderScope();
            Groups(scene).GetDrawnTint(floor);
            scene.Clock.CloseRenderScope();
        }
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
