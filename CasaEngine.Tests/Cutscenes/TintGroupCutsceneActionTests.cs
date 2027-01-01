using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The TintGroup cutscene action (ADR-0436 D7) without a graphics device: its file, its ramps on both clocks, how actions take
/// over from one another, and how the tint leaves with the play.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TintGroupCutsceneActionTests : IDisposable
{
    private const string Scenery = "scenery";
    private const int Rate = 10;
    private static readonly Vector3 Black = Vector3.Zero;
    private static readonly Vector3 Red = new(1f, 0f, 0f);

    private readonly CapturingLogger _logger = new();
    private readonly World _world = new();
    private readonly Entity _floor;

    public TintGroupCutsceneActionTests()
    {
        Logs.AddLogger(_logger);
        _floor = new Entity { Name = "Floor", RootComponent = new TransformComponent() };
        _floor.AddComponent(new RenderGroupComponent { Group = Scenery });
        _world.AddRuntimeEntityImmediate(_floor);
    }

    public void Dispose() => Logs.RemoveLogger(_logger);

    private RenderGroupSystem Groups => _world.RuntimeSystems.RenderGroups;

    private RenderGroupTint Tint => Groups.GetTint(Scenery);

    private static TintGroupCutsceneActionData Action(Vector3? color, float? amount, float seconds = 0f, string group = Scenery)
        => new() { Group = group, Color = color, Amount = amount, Seconds = seconds };

    private static WaitCutsceneActionData Wait(float seconds) => new() { Seconds = seconds };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static ParallelCutsceneActionData Parallel(params CutsceneActionData[] actions)
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.AddRange(actions);
        return parallel;
    }

    private CutsceneDirector Play(CutsceneActionData root, RenderInterpolationClock clock = null)
    {
        CutsceneDirector director = _world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.RenderInterpolationClock = clock;
        director.Play(new CutsceneAsset { Name = "night", RootAction = root });
        return director;
    }

    private static void Steps(CutsceneDirector director, int count)
    {
        for (int step = 0; step < count; step++)
        {
            director.Step();
        }
    }

    private static CutsceneAsset Load(string action)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "night",
            ["version"] = CutsceneAsset.CurrentVersion,
            ["root_action"] = JObject.Parse(action),
        });
        return asset;
    }

    // ---- file ----

    [Theory]
    [InlineData("""{"type":"TintGroup","group":"scenery","color":[0.0,0.5,1.5],"amount":0.75,"seconds":0.5,"interpolation":"ease"}""")]
    [InlineData("""{"type":"TintGroup","group":"scenery","color":[0.0,0.5,1.5],"seconds":0.0}""")]
    [InlineData("""{"type":"TintGroup","group":"scenery","amount":0.0,"seconds":2.0}""")]
    public void AnAction_IsReadAndWrittenBack(string json)
    {
        CutsceneAsset asset = Load(json);
        Assert.IsType<TintGroupCutsceneActionData>(asset.RootAction);
        Assert.True(asset.Validate().IsValid);

        var saved = new JObject();
        CutsceneAssetJsonWriter.Save(asset, saved);
        Assert.Equal(json, saved["root_action"]!.ToString(Newtonsoft.Json.Formatting.None));
    }

    [Theory]
    [InlineData("""{ "type": "TintGroup", "amount": 1 }""", "TintGroup.group is required.")]
    [InlineData("""{ "type": "TintGroup", "group": 3, "amount": 1 }""", "TintGroup.group must be")]
    [InlineData("""{ "type": "TintGroup", "group": "scenery" }""", "TintGroup needs a color, an amount, or both.")]
    [InlineData("""{ "type": "TintGroup", "group": "scenery", "color": [ 0, 0 ] }""", "TintGroup.color must be [ red, green, blue ]")]
    [InlineData("""{ "type": "TintGroup", "group": "scenery", "color": "black" }""", "TintGroup.color must be [ red, green, blue ]")]
    [InlineData("""{ "type": "TintGroup", "group": "scenery", "color": [ 0, -1, 0 ] }""", "TintGroup.color must be three numbers greater")]
    [InlineData("""{ "type": "TintGroup", "group": "scenery", "amount": 1.5 }""", "TintGroup.amount must be between zero and one.")]
    [InlineData("""{ "type": "TintGroup", "group": "scenery", "amount": "all" }""", "TintGroup.amount must be a number")]
    [InlineData("""{ "type": "TintGroup", "group": "scenery", "amount": 1, "seconds": -1 }""", "TintGroup.seconds must be greater than or equal to zero.")]
    [InlineData("""{ "type": "TintGroup", "group": "scenery", "amount": 1, "seconds": "slow" }""", "TintGroup.seconds must be a number")]
    [InlineData("""{ "type": "TintGroup", "group": "scenery", "amount": 1, "interpolation": "step" }""", "TintGroup.interpolation must be \"linear\", \"ease\", \"accelerate\" or \"decelerate\"")]
    public void Validate_NamesTheKeyThatIsMissingOrWrong(string json, string message)
        => Assert.StartsWith(message, Assert.Single(Load(json).Validate().Messages).Message, StringComparison.Ordinal);

    // ---- ramps ----

    [Theory]
    [InlineData("accelerate", 0.25f)]
    [InlineData("decelerate", 0.75f)]
    public void ARampWithConstantAcceleration_HasItsValueAtTheMiddle_AndRoundTrips(string curve, float atTheMiddle)
    {
        string json = $$"""{"type":"TintGroup","group":"scenery","color":[0.0,0.0,0.0],"amount":1.0,"seconds":0.2,"interpolation":"{{curve}}"}""";
        CutsceneAsset asset = Load(json);
        Assert.True(asset.Validate().IsValid);
        var saved = new JObject();
        CutsceneAssetJsonWriter.Save(asset, saved);
        Assert.Equal(json, saved["root_action"]!.ToString(Newtonsoft.Json.Formatting.None));

        CutsceneDirector director = Play(Sequence(asset.RootAction, Wait(1f)));
        Steps(director, 2);
        Assert.Equal(atTheMiddle, Tint.Amount);
        director.Step();
        Assert.Equal(1f, Tint.Amount);
    }

    [Fact]
    public void OnTheGameClock_TheAmountIsExactAtItsStep_AndAHeldStepDoesNotChangeIt()
    {
        CutsceneDirector director = Play(Sequence(Action(Red, 1f, seconds: 0.2f), Wait(1f)));
        director.Step();
        Assert.Equal(0f, Tint.Amount);
        director.Step();
        Assert.Equal(0.5f, Tint.Amount);
        Assert.Equal(Red, Tint.Color);

        // The world goes on, the game does not step.
        _world.Update(new FrameTime(0.5f, 0.5f, 0.5f, 0.5f, 1f, 1));
        Assert.Equal(0.5f, Tint.Amount);

        director.Step();
        Assert.Equal(1f, Tint.Amount);
    }

    [Fact]
    public void OnTheClockOfTheWorld_TheRampFollowsElapsedTime()
    {
        _world.RuntimeSystems.CutsceneDirector.Play(new CutsceneAsset { Name = "night", RootAction = Sequence(Action(Red, 1f, seconds: 1f), Wait(10f)) });
        var amounts = new List<float>();
        for (int update = 1; update <= 6; update++)
        {
            _world.Update(new FrameTime(0.25f, 0.25f, 0.25f * update, 0.25f * update, 1f, update));
            amounts.Add(Tint.Amount);
        }

        // The action starts during the first update.
        Assert.Equal([0f, 0.25f, 0.5f, 0.75f, 1f, 1f], amounts);
    }

    [Fact]
    public void WithoutATime_TheTargetIsSetAtTheSameStep()
    {
        CutsceneDirector director = Play(Sequence(Action(Red, 0.75f), Wait(1f)));
        director.Step();
        Assert.Equal(new RenderGroupTint(Red, 0.75f), Tint);
    }

    [Fact]
    public void AnEasedRamp_IsSlowAtItsStart_AndExactAtItsEnd()
    {
        TintGroupCutsceneActionData eased = Action(Red, 1f, seconds: 0.4f);
        eased.Interpolation = CutsceneRampInterpolation.Ease;
        CutsceneDirector director = Play(Sequence(eased, Wait(1f)));
        Steps(director, 2);
        Assert.Equal(CameraShotBlend.EaseWeight(0.25f), Tint.Amount, 5);
        Assert.True(Tint.Amount < 0.25f);
        Steps(director, 3);
        Assert.Equal(1f, Tint.Amount);
    }

    // ---- taking over ----

    [Fact]
    public void ANewTargetInTheMiddleOfARamp_StartsFromTheValueReached_AndTheOldActionWritesNoMore()
    {
        CutsceneDirector director = Play(Sequence(
            Parallel(
                Action(Black, 1f, seconds: 1f),
                Sequence(Wait(0.5f), Action(null, 0f, seconds: 0.5f))),
            Wait(1f)));
        Steps(director, 6);
        Assert.Equal(0.5f, Tint.Amount, 5);
        for (int step = 1; step <= 5; step++)
        {
            director.Step();
            Assert.Equal(0.5f - (step * 0.1f), Tint.Amount, 5);
        }
    }

    [Fact]
    public void AColorChangedDuringARampOfTheAmount_LeavesTheAmountGoOn()
    {
        CutsceneDirector director = Play(Sequence(
            Parallel(
                Action(Black, 1f, seconds: 1f),
                Sequence(Wait(0.4f), Action(Red, null, seconds: 0.2f))),
            Wait(1f)));
        Steps(director, 5);
        Assert.Equal(Black, Tint.Color);
        Assert.Equal(0.4f, Tint.Amount, 5);
        director.Step();
        Assert.Equal(new Vector3(0.5f, 0f, 0f), Tint.Color);
        Assert.Equal(0.5f, Tint.Amount, 5);
        director.Step();
        Assert.Equal(Red, Tint.Color);
        Assert.Equal(0.6f, Tint.Amount, 5);
        Steps(director, 4);
        Assert.Equal(new RenderGroupTint(Red, 1f), Tint);
    }

    [Fact]
    public void AnAmountAlone_KeepsTheColor_AndAColorAloneKeepsTheAmount()
    {
        CutsceneDirector director = Play(Sequence(Action(Red, 0.5f), Wait(0.1f), Action(null, 0.25f), Wait(0.1f), Action(Black, null), Wait(1f)));
        director.Step();
        Assert.Equal(new RenderGroupTint(Red, 0.5f), Tint);
        director.Step();
        Assert.Equal(new RenderGroupTint(Red, 0.25f), Tint);
        director.Step();
        Assert.Equal(new RenderGroupTint(Black, 0.25f), Tint);
    }

    [Fact]
    public void TheFirstActionWithoutAColor_FailsThePlay_AndNamesTheGroup()
    {
        CutsceneDirector director = Play(Sequence(Action(null, 1f), Wait(1f)));
        director.Step();
        Assert.Contains(_logger.Errors, error => error.Contains("'scenery' needs a color", StringComparison.Ordinal));
        Assert.False(director.IsPlaying);
        Assert.False(Groups.HasTints);
    }

    // ---- ends ----

    [Fact]
    public void AStoppedPlay_AFailedBranchAndAReplacingPlay_GiveThePictureBack()
    {
        CutsceneDirector stopped = Play(Sequence(Action(Red, 1f), Wait(10f)));
        stopped.Step();
        Assert.True(Groups.HasTints);
        stopped.Stop();
        Assert.False(Groups.HasTints);

        CutsceneDirector failed = Play(Parallel(
            Sequence(Action(Red, 1f), Wait(0.3f)),
            Sequence(Wait(0.1f), new FadeEntityCutsceneActionData { EntityName = "Nobody", Opacity = 0f })));
        failed.Step();
        Assert.True(Groups.HasTints);

        // A failed play ends once its other branches gave the hand back.
        Steps(failed, 5);
        Assert.False(failed.IsPlaying);
        Assert.False(Groups.HasTints);

        CutsceneDirector replaced = Play(Sequence(Action(Red, 1f), Wait(10f)));
        replaced.Step();
        replaced.Play(new CutsceneAsset { Name = "day", RootAction = Sequence(Wait(0.1f), Action(Black, 0.5f), Wait(10f)) });
        Assert.False(Groups.HasTints);
        Steps(replaced, 2);
        Assert.Equal(new RenderGroupTint(Black, 0.5f), Tint);
    }

    [Fact]
    public void ARampInProgress_EndsWithThePlay_WhenAnotherBranchFails()
    {
        CutsceneDirector failed = Play(Parallel(
            Action(Red, 1f, seconds: 10f),
            Sequence(Wait(0.1f), new FadeEntityCutsceneActionData { EntityName = "Nobody", Opacity = 0f })));
        failed.Step();
        Assert.True(Groups.HasTints);
        Steps(failed, 5);
        Assert.False(failed.IsPlaying);
        Assert.False(Groups.HasTints);
    }

    [Fact]
    public void ACompletedPlay_GivesThePictureBack()
    {
        CutsceneDirector director = Play(Sequence(Action(Red, 1f), Wait(0.2f)));
        Steps(director, 5);
        Assert.False(director.IsPlaying);
        Assert.False(Groups.HasTints);
    }

    [Fact]
    public void AClearedWorld_HoldsNoTint()
    {
        CutsceneDirector director = Play(Sequence(Action(Red, 1f, seconds: 1f), Wait(10f)));
        Steps(director, 2);
        Groups.Clear();
        Steps(director, 2);
        Assert.False(Groups.HasTints);
        director.Stop();
        Assert.False(Groups.HasTints);
    }

    [Fact]
    public void OnARenderClock_TheTintIsDrawnWithTheStepOfThePoses_AndTheLastStepOfACompletedPlayToo()
    {
        const float interval = 1f / Rate;
        RenderInterpolationClock clock = _world.RuntimeSystems.CreateRenderInterpolationClock(interval);
        clock.AdvancesWithWorld = false;
        clock.Commit();
        CutsceneDirector director = Play(Action(Red, 1f, seconds: 0.3f), clock);
        Frame();
        Frame();
        Frame();
        Assert.Equal(2f / 3f, Tint.Amount, 5);
        Assert.Equal(1f / 3f, Drawn(), 5);

        // The play completes at this step, on the exact target: the picture before it is still to be drawn.
        Frame();
        for (int frame = 0; frame < 3 && director.IsPlaying; frame++)
        {
            Frame();
        }

        Assert.Equal(0f, Tint.Amount);
        Assert.Equal(1, director.DrawnEndedElementCount);
        Assert.True(Drawn() > 0.6f);
        Frame();
        Frame();
        Assert.Equal(0f, Drawn());
        Assert.False(Groups.HasTints);
        Assert.Equal(0, director.DrawnEndedElementCount);

        void Frame()
        {
            clock.Advance(interval);
            director.Step();
            clock.Commit();
        }

        float Drawn()
        {
            clock.OpenRenderScope();
            try
            {
                return Groups.GetDrawnTint(_floor).Amount;
            }
            finally
            {
                clock.CloseRenderScope();
            }
        }
    }

    [Fact]
    public void AGroupNobodyIsIn_IsNamedOnceByAWarning_AndThePlayGoesOn()
    {
        CutsceneDirector director = Play(Sequence(Action(Red, 1f, group: "nowhere"), Action(null, 0f, group: "nowhere"), Wait(1f)));
        Steps(director, 2);
        Assert.Contains("'nowhere'", Assert.Single(_logger.Warnings), StringComparison.Ordinal);
        Assert.True(director.IsPlaying);
    }

    [Fact]
    public void AStepOfARamp_AllocatesNothing()
    {
        CutsceneDirector director = Play(Sequence(Action(Red, 1f, seconds: 10f), Wait(1f)));
        Steps(director, 4);
        long before = AllocationWindow.Start();
        Steps(director, 8);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public List<string> Errors { get; } = new();

        public void Close() { }

        public void WriteTrace(string msg) { }

        public void WriteDebug(string msg) { }

        public void WriteInfo(string msg) { }

        public void WriteWarning(string msg) => Warnings.Add(msg);

        public void WriteError(string msg) => Errors.Add(msg);
    }
}
