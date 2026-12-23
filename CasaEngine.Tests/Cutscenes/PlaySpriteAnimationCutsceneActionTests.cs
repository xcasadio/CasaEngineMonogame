using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting.Coroutines;
using CasaEngine.Tests.Animation;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The PlaySpriteAnimation action and the TintSprite action on an animated sprite (ADR-0423). The sprite is not the root of its
/// entity. "wave" plays once in 1 s, "walk" loops in 1 s, "turn" is a directional animation that loops in 1 s.
/// </summary>
public sealed class PlaySpriteAnimationCutsceneActionTests
{
    // ---- JSON ----

    [Fact]
    public void SaveLoad_RoundTripsEveryField()
    {
        var action = new PlaySpriteAnimationCutsceneActionData
        {
            EntityName = "$hero", Animation = "walk", Wait = PlayClipWait.None, Loop = false, Speed = 1.5f, StartSeconds = 0.25f,
        };

        var node = Save(action);
        var loaded = Assert.IsType<PlaySpriteAnimationCutsceneActionData>(Load(node));

        Assert.Equal("PlaySpriteAnimation", node["type"]!.ToString());
        Assert.Equal("$hero", loaded.EntityName);
        Assert.Equal("walk", loaded.Animation);
        Assert.Equal(PlayClipWait.None, loaded.Wait);
        Assert.False(loaded.Loop);
        Assert.Equal(1.5f, loaded.Speed);
        Assert.Equal(0.25f, loaded.StartSeconds);
        Assert.Empty(loaded.FormatErrors);
        Assert.Equal("$hero", CutsceneRoles.GetEntityReference(loaded));
    }

    [Fact]
    public void AMissingLoop_StaysMissing_AndTheOtherFieldsHaveDefaults()
    {
        var loaded = Assert.IsType<PlaySpriteAnimationCutsceneActionData>(
            Load(JObject.Parse("{\"type\":\"PlaySpriteAnimation\",\"entity\":\"A\",\"animation\":\"walk\"}")));

        Assert.Null(loaded.Loop);
        Assert.Equal(PlayClipWait.End, loaded.Wait);
        Assert.Equal(1f, loaded.Speed);
        Assert.Equal(0f, loaded.StartSeconds);
        Assert.Null(Save(loaded)["loop"]);
        Assert.Empty(Messages(loaded));
    }

    // ---- Validator ----

    [Theory]
    [InlineData("\"animation\":\"a\"", "PlaySpriteAnimation.entity is required.")]
    [InlineData("\"entity\":\"a\"", "PlaySpriteAnimation.animation is required.")]
    [InlineData("\"entity\":\"a\",\"animation\":\"a\",\"wait\":\"forever\"", "wait must be \"end\" or \"none\"")]
    [InlineData("\"entity\":\"a\",\"animation\":\"a\",\"loop\":1", "loop must be")]
    [InlineData("\"entity\":\"a\",\"animation\":\"a\",\"loop\":true", "would never end")]
    [InlineData("\"entity\":\"a\",\"animation\":\"a\",\"speed\":0", "speed must be a finite number greater than zero")]
    [InlineData("\"entity\":\"a\",\"animation\":\"a\",\"speed\":\"2\"", "speed must be a number")]
    [InlineData("\"entity\":\"a\",\"animation\":\"a\",\"start_seconds\":-1", "start_seconds must be a finite number greater than or equal to zero")]
    [InlineData("\"entity\":\"$ghost\",\"animation\":\"a\"", "is not a declared role")]
    public void AnInvalidField_IsRefused(string fields, string expected)
    {
        var error = Assert.Single(Messages(Load(JObject.Parse($"{{\"type\":\"PlaySpriteAnimation\",{fields}}}"))));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    // ---- Execution ----

    [Fact]
    public void AnAnimationPlayedOnce_HoldsTheSequenceUntilItsEnd()
    {
        var rig = new Rig();
        rig.Play(Animation("wave", speed: 2f), new EventCutsceneActionData { Name = "after" });

        rig.Frames(5, 0.1f);
        Assert.Equal("wave", rig.Sprite.CurrentAnimation.Animation2dData.Name);
        Assert.Equal(CutsceneRuntimeState.Playing, rig.State);
        rig.Frames(2, 0.1f);

        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
        Assert.True(rig.Sprite.IsCurrentAnimationFinished);
    }

    [Fact]
    public void WaitNone_GoesOnInTheSameUpdate_AndTheAnimationPlaysOn()
    {
        var rig = new Rig();
        rig.Play(Animation("walk", PlayClipWait.None));

        rig.Frames(1, 0.25f);

        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
        rig.Frames(1, 0.25f);
        Assert.Equal(0.5f, rig.Sprite.CurrentAnimationTimeSeconds, 4);
    }

    [Fact]
    public void ADirectionalAnimation_IsPlayedByItsName()
    {
        var rig = new Rig();
        rig.Play(Animation("turn", loop: false));

        rig.Frames(5, 0.25f);

        Assert.Equal("turn", rig.Sprite.CurrentDirectionalAnimation.DirectionalAnimation2dData.Name);
        rig.Frames(1, 0.25f);
        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
    }

    [Fact]
    public void AnotherPlaybackOnTheComponent_EndsTheWait()
    {
        var rig = new Rig();
        rig.Play(Animation("wave"));
        rig.Frames(2, 0.1f);

        rig.Sprite.SetCurrentAnimation("walk", true);
        rig.Frames(1, 0.1f);

        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
        Assert.Equal("walk", rig.Sprite.CurrentAnimation.Animation2dData.Name);
    }

    [Fact]
    public void AnEntityThatLeavesTheWorld_FailsAWaitingPlay()
    {
        var rig = new Rig();
        rig.Play(Animation("wave"));
        rig.Frames(2, 0.1f);

        rig.World.Entities.Remove(rig.Sprite.Owner);
        rig.Step(0.1f);

        rig.AssertFailed("'Hero' left the world", "'wave'");
    }

    [Fact]
    public void AStoppedPlay_LeavesTheAnimationRunning()
    {
        var rig = new Rig();
        rig.Play(Animation("wave", speed: 0.5f));
        rig.Frames(2, 0.1f);

        rig.World.CutsceneDirector.Stop();
        rig.Frames(2, 0.1f);

        Assert.Equal(CutsceneRuntimeState.Stopped, rig.State);
        Assert.Equal(0.2f, rig.Sprite.CurrentAnimationTimeSeconds, 4);
    }

    [Theory]
    [InlineData("Ghost", "wave", "was not found in the world")]
    [InlineData("Plain", "wave", "has no AnimatedSpriteComponent")]
    [InlineData("Hero", "swim", "has no animation 'swim'")]
    [InlineData("Hero", "walk", "would never end")]
    public void AnActionThatCannotStart_FailsThePlay_AndChangesNothing(string entity, string animation, string expected)
    {
        var rig = new Rig();
        rig.World.Entities.Add(new CasaEngine.Framework.Scene.Entities.Entity { Name = "Plain", RootComponent = new StaticSpriteComponent() });
        var generation = rig.Sprite.AnimationPlayGeneration;

        rig.Play(new PlaySpriteAnimationCutsceneActionData { EntityName = entity, Animation = animation });
        rig.Step(0.1f);

        rig.AssertFailed("PlaySpriteAnimation", $"'{entity}'", expected);
        Assert.Equal(generation, rig.Sprite.AnimationPlayGeneration);
    }

    [Fact]
    public void ASpriteOnTheLogicalClock_RefusesTheOptions()
    {
        var rig = new Rig();
        rig.Sprite.SetLogicalTickRate(50);

        rig.Play(Animation("wave", speed: 2f));
        rig.Step(0.1f);

        rig.AssertFailed("logical tick clock");
    }

    [Fact]
    public void TintSprite_TintsTheAnimatedSprite_AndTheSequenceGoesOn()
    {
        var rig = new Rig();
        rig.Sprite.Color = new Color(0, 0, 0, 0);
        rig.Play(new TintSpriteCutsceneActionData { EntityName = "Hero", Color = new Color(200, 100, 50, 255), Duration = 1f });

        rig.Frames(1, 0.5f);

        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
        Assert.Equal(new Color(100, 50, 25, 128), rig.Sprite.Color);
        rig.Frames(1, 0.5f);
        Assert.Equal(new Color(200, 100, 50, 255), rig.Sprite.Color);
    }

    // ---- Cadence ----

    [Fact]
    public void TheSceneIsTheSame_AtThirtySixtyAndOneHundredFortyFourUpdatesPerSecond()
    {
        var expected = Trace(30, out var expectedEnd);

        foreach (int rate in new[] { 60, 144 })
        {
            var actual = Trace(rate, out var end);
            Assert.Equal(expected.Count, actual.Count);
            for (int index = 0; index < expected.Count; index++)
            {
                Assert.Equal(expected[index].Name, actual[index].Name);
                Assert.Equal(expected[index].Time, actual[index].Time, 3);
                Assert.InRange(Math.Abs(expected[index].Color.R - actual[index].Color.R), 0, 1);
            }

            Assert.Equal(expectedEnd, end);
        }
    }

    // Two animations placed by At blocks, with a tint across them; read every sixth of a second, a whole number of updates.
    private static List<(string Name, float Time, Color Color)> Trace(int rate, out (string, bool, Color, CutsceneRuntimeState) end)
    {
        var rig = new Rig();
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(At(0f, Animation("wave", speed: 0.7f), Animation("turn", PlayClipWait.None, loop: false, speed: 1.3f)));
        parallel.Actions.Add(At(0f, new TintSpriteCutsceneActionData { EntityName = "Hero", Color = Color.Black, Duration = 1.1f }));
        rig.Play(parallel);
        var trace = new List<(string, float, Color)>();
        for (int update = 1; update <= rate * 3; update++)
        {
            rig.Frames(1, 1f / rate);

            // The second animation starts at most one update after the end of the first: only the first is compared on the way.
            if (update % (rate / 6) == 0 && update <= rate * 4 / 3)
            {
                trace.Add((rig.Sprite.CurrentAnimation.Animation2dData.Name, rig.Sprite.CurrentAnimationTimeSeconds, rig.Sprite.Color));
            }
        }

        end = (rig.Sprite.CurrentAnimation.Animation2dData.Name, rig.Sprite.IsCurrentAnimationFinished, rig.Sprite.Color, rig.State);
        return trace;
    }

    // ---- Editor ----

    [Fact]
    public void TheReadOnlyDocument_ShowsTheFields()
    {
        var node = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { RootAction = Animation("wave", loop: false, speed: 2f) }).RootAction;

        Assert.Equal(
            ["entity=Hero", "animation=wave", "wait=end", "loop=false", "speed=2", "start_seconds=0"],
            node.Properties.Select(property => $"{property.Name}={property.Value}".ToLowerInvariant().Replace("hero", "Hero")));
    }

    [Theory]
    [InlineData("wave", null, 0.5f, 1.0)]
    [InlineData("turn", false, 0f, 2.0)]
    [InlineData("missing", null, 0f, 1.0)]
    public void TheTimelineBar_IsTheLengthOfTheAnimationOverItsSpeed(string name, bool? loop, float start, double expected)
    {
        var rig = new Rig();
        var action = Animation(name, loop: loop, speed: 0.5f, start: start);
        var root = new SequenceCutsceneActionData { Actions = { action } };

        var layout = CutsceneTimelineProjection.Build(root, null, (entity, animation) => CutsceneClipDurations.Find(rig.World, entity, animation));

        var bar = Assert.Single(layout.Items);
        Assert.Equal(name == "missing", bar.IsEstimated);
        Assert.Equal(name == "missing" ? CutsceneTimelineProjection.UnknownDurationSeconds : expected, bar.DurationSeconds, 5);
        Assert.Equal(name, bar.Label);
        Assert.True(CutsceneTimelineProjection.UsesMeasuredDuration(action));
    }

    // ---- Helpers ----

    private static PlaySpriteAnimationCutsceneActionData Animation(string name, PlayClipWait wait = PlayClipWait.End, bool? loop = null, float speed = 1f, float start = 0f)
        => new() { EntityName = "Hero", Animation = name, Wait = wait, Loop = loop, Speed = speed, StartSeconds = start };

    private static AtCutsceneActionData At(float seconds, params CutsceneActionData[] actions)
    {
        var at = new AtCutsceneActionData { Seconds = seconds };
        at.Actions.AddRange(actions);
        return at;
    }

    private static JObject Save(CutsceneActionData action)
    {
        var node = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { RootAction = action }, node);
        return (JObject)node["root_action"]!;
    }

    private static CutsceneActionData Load(JObject action)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = action });
        return asset.RootAction;
    }

    private static IReadOnlyList<CutsceneValidationMessage> Messages(CutsceneActionData action)
        => new CutsceneAsset { RootAction = action }.Validate().Messages;

    private sealed class Rig
    {
        private long _update;

        public Rig()
        {
            Sprite = AnimatedSpriteClockTestHost.Create(out var world, out _);
            World = world;
            Sprite.Owner.Name = "Hero";
            Sprite.AddAnimation(new Animation2d(AnimatedSpriteDirectionalAnimationTests.Animation("wave", type: AnimationType.Once)));
            Sprite.AddAnimation(new Animation2d(AnimatedSpriteDirectionalAnimationTests.Animation("walk")));
            Sprite.AddDirectionalAnimation(AnimatedSpriteDirectionalAnimationTests.Set("turn",
                AnimatedSpriteDirectionalAnimationTests.Animation("turn_front"), AnimatedSpriteDirectionalAnimationTests.Animation("turn_back")));
            world.Entities.Add(Sprite.Owner);
        }

        public World World { get; }

        public AnimatedSpriteComponent Sprite { get; }

        public CutsceneRuntimeState State => World.CutsceneDirector.GetDebugSnapshot().State;

        public void Play(params CutsceneActionData[] actions)
        {
            var root = new SequenceCutsceneActionData();
            root.Actions.AddRange(actions);
            World.CutsceneDirector.Play(new CutsceneAsset { Name = "Sprites", RootAction = root });
        }

        public void Step(float elapsed)
            => World.CoroutineManager.Update(new CoroutineUpdateContext(elapsed, elapsed, 1f, ++_update));

        /// <summary>Frames in the order of World.Update: the coroutines first, then the sprite.</summary>
        public void Frames(int count, float elapsed)
        {
            for (int index = 0; index < count; index++)
            {
                Step(elapsed);
                Sprite.Update(elapsed);
            }
        }

        public void AssertFailed(params string[] parts)
        {
            var snapshot = World.CutsceneDirector.GetDebugSnapshot();
            Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
            Assert.All(parts, part => Assert.Contains(part, snapshot.ActiveActionStopReason, StringComparison.Ordinal));
        }
    }
}
