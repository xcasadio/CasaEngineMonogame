using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices.Effects;

/// <summary>The preview of a visual effect in the editor (ADR-0324): play, pause, one step, restart, loop and cadence.</summary>
public sealed class VisualEffectPreviewPlaybackTests
{
    private const int Rate = 4;

    [Fact]
    public void Update_ShowsOneWholeStepPerStepDuration_AndNothingWhilePaused()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Loop = false };
        Assert.True(playback.Start(fixture.Effect(1.0)));
        Assert.Equal(4, playback.TotalSteps);
        Assert.Equal(0, playback.StepIndex);

        playback.Update(0.1f);
        Assert.Equal(0, playback.StepIndex);
        playback.Update(0.2f);
        Assert.Equal(1, playback.StepIndex);

        playback.Pause();
        playback.Update(1f);
        Assert.Equal(1, playback.StepIndex);
        Assert.True(playback.IsPaused);

        playback.StepOnce();
        Assert.Equal(2, playback.StepIndex);
        Assert.Equal(0.5, playback.ElapsedSeconds, 9);
        playback.Dispose();
    }

    [Fact]
    public void TheEffectEndsAfterItsLastStep_AndALoopStartsItAgain()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Loop = true };
        Assert.True(playback.Start(fixture.Effect(1.0)));

        for (int step = 0; step < 4; step++)
        {
            playback.StepOnce();
        }

        Assert.False(playback.HasEffect);
        Assert.True(playback.HasEnded);
        Assert.Empty(fixture.Elements());

        playback.Update(0.01f);

        Assert.True(playback.HasEffect);
        Assert.False(playback.HasEnded);
        Assert.Equal(0, playback.StepIndex);
        Assert.Single(fixture.Elements());
        playback.Dispose();
    }

    [Fact]
    public void WithoutLoop_AnEndedEffectStaysEnded()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Loop = false };
        Assert.True(playback.Start(fixture.Effect(0.5)));

        playback.Update(1f);
        playback.Update(1f);

        Assert.True(playback.HasEnded);
        Assert.False(playback.HasEffect);
        playback.Dispose();
    }

    [Fact]
    public void Start_AtAStep_RunsTheStepsBeforeIt()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };

        Assert.True(playback.Start(fixture.Effect(2.0), startStep: 3));

        Assert.Equal(3, playback.StepIndex);
        Assert.Equal(8, playback.TotalSteps);
        Assert.True(playback.HasEffect);
        playback.Dispose();
    }

    [Fact]
    public void ANewCadence_TakesEffectAtTheNextStart()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };
        VisualEffectAsset effect = fixture.Effect(1.0);
        Assert.True(playback.Start(effect));
        Assert.Equal(4, playback.TotalSteps);

        playback.StepsPerSecond = 10;
        Assert.True(playback.Start(effect));

        Assert.Equal(10, playback.TotalSteps);
        Assert.Single(fixture.Elements());
        playback.Dispose();
    }

    [Fact]
    public void TheClockOfTheWorld_HasNoStepCount_AndFollowsTheTimeGiven()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = 0, Loop = false };
        Assert.True(playback.Start(fixture.Effect(1.0)));

        playback.Update(0.25f);

        Assert.Equal(0, playback.TotalSteps);
        Assert.Equal(0.25, playback.ElapsedSeconds, 5);
        Assert.True(playback.HasEffect);
        playback.Dispose();
    }

    [Fact]
    public void ARoleWithoutTarget_LeavesTheReasonInFailure_AndShowsNothing()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };
        var effect = new VisualEffectAsset { Name = "bound", DurationSeconds = 1.0 };
        effect.Elements.Add(new VisualEffectBoundMeshesElement { Target = "$hero" });

        Assert.False(playback.Start(effect));

        Assert.NotEmpty(playback.Failure);
        Assert.False(playback.HasEffect);
        Assert.Empty(fixture.Elements());
        playback.Dispose();
    }

    [Fact]
    public void Child_Targets_Use_The_StandIns_Hierarchy_Or_Report_The_Missing_Child()
    {
        using var fixture = new Fixture();
        var standIn = new Entity { Name = "Stand-in", RootComponent = new StaticModelComponent { LocalPosition = new Vector3(3f, 0f, 0f) } };
        var rig = new Entity { Name = "Rig", RootComponent = new StaticModelComponent() };
        var lamp = new SkinnedMeshComponent
        {
            LocalPosition = new Vector3(2f, 0f, 0f),
            SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(),
        };
        standIn.AddChild(rig);
        rig.AddChild(new Entity { Name = "Lamp", RootComponent = lamp });
        var incomplete = new Entity { Name = "Incomplete", RootComponent = new StaticModelComponent() };
        incomplete.AddChild(new Entity { Name = "Rig", RootComponent = new StaticModelComponent() });
        fixture.World.AddEntity(standIn);
        fixture.World.AddEntity(incomplete);
        fixture.World.Update(0f);

        VisualEffectAsset effect = fixture.Effect(1.0);
        var mesh = Assert.IsType<VisualEffectMeshElement>(effect.Elements[0]);
        mesh.Anchor = new EffectAnchorData { Target = "$anchor", ChildPath = "Rig/Lamp" };
        var opacity = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Step);
        opacity.AddNumberKey(0.0, 0.25f);
        var bound = new VisualEffectBoundMeshesElement { Target = "$body", ChildPath = "Rig/Lamp" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        effect.Elements.Add(bound);
        Assert.Equal(["anchor", "body"], VisualEffectAssetEditing.CollectRoles(effect));

        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Target = standIn };
        Assert.True(playback.Start(effect), playback.Failure);
        Assert.Equal(0.25f, lamp.Opacity);
        Assert.Equal(5f, Assert.Single(fixture.Elements()).RootComponent.Position.X);

        playback.Stop();
        Assert.Equal(1f, lamp.Opacity);
        playback.Target = incomplete;
        Assert.False(playback.Start(effect));
        Assert.Contains("$anchor", playback.Failure);
        Assert.Contains("Rig/Lamp", playback.Failure);
        Assert.Contains("segment 'Lamp' was not found", playback.Failure);
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void Stop_EmptiesTheWorldOfTheElements()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };
        Assert.True(playback.Start(fixture.Effect(1.0)));
        Assert.Single(fixture.Elements());

        playback.Stop();

        Assert.Empty(fixture.Elements());
        Assert.False(playback.HasEffect);
        playback.Dispose();
    }

    private sealed class Fixture : IDisposable
    {
        private readonly Dictionary<Guid, AssetInfo> _infos = new();
        private readonly Dictionary<string, object> _models = new();

        public Fixture()
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
            var manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => _infos.GetValueOrDefault(id)),
            };
            manager.RegisterAssetLoader(typeof(StaticModel), new MapLoader(_models));
            typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.AssetContentManager)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(game, manager);
            World = new World();
            typeof(World).GetField($"<{nameof(World.Game)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(World, game);

            ModelId = Guid.NewGuid();
            string fileName = $"model-{ModelId:N}.asset";
            _infos[ModelId] = new AssetInfo(ModelId) { Name = "model", FileName = fileName };
            _models[fileName] = new StaticModel();
        }

        public World World { get; }

        public Guid ModelId { get; }

        public VisualEffectAsset Effect(double duration)
        {
            var effect = new VisualEffectAsset { Name = "spark", DurationSeconds = duration };
            effect.Elements.Add(new VisualEffectMeshElement
            {
                ModelAssetId = ModelId,
                Anchor = new EffectAnchorData { Position = Vector3.Zero },
            });
            return effect;
        }

        public List<Entity> Elements()
            => World.Entities.Where(entity => entity.Name != null && entity.Name.StartsWith("Effect '", StringComparison.Ordinal)).ToList();

        public void Dispose()
        {
        }
    }

    private sealed class MapLoader : IAssetLoader
    {
        private readonly Dictionary<string, object> _map;

        public MapLoader(Dictionary<string, object> map) => _map = map;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _map[Path.GetFileName(fileName)];

        public bool IsFileSupported(string fileName) => true;
    }
}
