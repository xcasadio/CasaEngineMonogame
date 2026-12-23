using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The direction an animated sprite shows in each view, and what the camera must never change: time, events, turns and ends.
/// </summary>
public class AnimatedSpriteDirectionalViewTests
{
    private const float Radius = 200f;

    /// <summary>The camera at an angle around the entity: 0 in front (-Z), 90 on its left (-X).</summary>
    private static RenderFrame Frame(float angleDegrees)
    {
        var angle = MathHelper.ToRadians(angleDegrees);
        var camera = new Vector3(-MathF.Sin(angle), 0.4f, -MathF.Cos(angle)) * Radius;
        return new RenderFrame(Matrix.CreateLookAt(camera, Vector3.Zero, Vector3.Up), Matrix.CreatePerspectiveFieldOfView(0.8f, 1f, 1f, 5000f),
            camera, new Rectangle(0, 0, 64, 64));
    }

    private static Animation2dCompositionRuntimeState Displayed(AnimatedSpriteComponent component, World world, float angleDegrees)
    {
        world.SetCurrentRenderFrame(Frame(angleDegrees));
        var state = component.SampleDisplayedState(out _);
        world.SetCurrentRenderFrame(null);
        return state;
    }

    /// <summary>Two parts whose sprite changes at each time given; the ids name the animation and the step.</summary>
    private static Animation2dData Steps(string name, byte family, AnimationType type, float duration, bool hiddenEnd = false, params float[] times)
    {
        var data = new Animation2dData { Name = name, AnimationType = type };
        foreach (var part in new[] { "a", "b" })
        {
            data.Parts.Add(new Animation2dPartData { Id = part, DefaultDrawOrder = part == "a" ? 2 : 1 });
            var sprites = new Animation2dTrackData { TargetPartId = part, Property = Animation2dTrackProperty.Sprite };
            for (var index = 0; index < times.Length; index++)
            {
                sprites.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(times[index], StepId(family, index)));
            }

            data.Tracks.Add(sprites);
            var visible = new Animation2dTrackData { TargetPartId = part, Property = Animation2dTrackProperty.Visible };
            visible.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(0f, true));
            visible.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(duration, !hiddenEnd));
            data.Tracks.Add(visible);
        }

        return data;
    }

    private static Guid StepId(byte family, int step) => new(family, (short)step, 0, new byte[8]);

    private static AnimatedSpriteComponent Play(DirectionalAnimation2d set, out World world)
    {
        var component = AnimatedSpriteClockTestHost.Create(out world, out _);
        component.AddDirectionalAnimation(set);
        component.SetCurrentAnimation(set, true);
        return component;
    }

    private static DirectionalAnimation2d FourWays(AnimationType type)
    {
        var animations = new Animation2dData[4];
        for (byte index = 0; index < 4; index++)
        {
            animations[index] = Steps("way" + index, index, type, 2f, false, 0f, 0.5f, 1f, 1.5f);
            //  Every direction has its events: only those of the first one may be heard.
            animations[index].Events.Add(new AnimationEventAsset(0.3f, "step" + index));
            animations[index].Events.Add(new AnimationEventAsset(1.7f, "land" + index));
        }

        return AnimatedSpriteDirectionalAnimationTests.Set("walk", animations);
    }

    private static List<string> Record(AnimatedSpriteComponent component, Action<int> afterUpdate, float step = 0.05f, int updates = 90)
    {
        var log = new List<string>();
        var update = 0;
        component.AnimationEventTriggered += (_, animationEvent) => log.Add($"{update} {animationEvent.EventName}");
        component.AnimationLooped += (_, _) => log.Add($"{update} turn");
        component.AnimationFinished += (_, _) => log.Add($"{update} end");
        for (update = 1; update <= updates; update++)
        {
            component.Update(step);
            afterUpdate(update);
            log.Add($"{update} {component.CurrentAnimationTimeSeconds:R}");
        }

        return log;
    }

    [Theory]
    [InlineData(AnimationType.Loop)]
    [InlineData(AnimationType.Once)]
    public void ACameraThatTurns_ChangesNoTimeNoEventNoTurnAndNoEnd(AnimationType type)
    {
        var alone = Play(FourWays(type), out _);
        var seen = Play(FourWays(type), out var world);
        var directionsSeen = new HashSet<int>();

        var expected = Record(alone, _ => { });
        var actual = Record(seen, update =>
        {
            var part = Displayed(seen, world, update * 9f).Parts[0];
            var direction = part.SpriteId.ToByteArray()[0];
            directionsSeen.Add(direction);
            Assert.Equal(StepId(direction, Math.Min(3, (int)(seen.CurrentAnimationTimeSeconds / 0.5f))), part.SpriteId);
        });

        Assert.Equal(expected, actual);
        Assert.Equal(4, directionsSeen.Count);
        Assert.Contains(actual, line => line.EndsWith(type == AnimationType.Loop ? "turn" : "end", StringComparison.Ordinal));
        Assert.Contains(actual, line => line.EndsWith("step0", StringComparison.Ordinal));
        Assert.DoesNotContain(actual, line => line.EndsWith("step1", StringComparison.Ordinal));
    }

    [Fact]
    public void TheLogicalClock_IsTheOneOfTheFirstDirection_WhateverIsShown()
    {
        var set = AnimatedSpriteDirectionalAnimationTests.Set("walk",
            Steps("front", 0, AnimationType.Once, 0.48f, false, 0f), Steps("back", 1, AnimationType.Once, 0.2f, false, 0f));
        var component = Play(set, out var world);
        component.SetLogicalTickRate(50);
        var ends = 0;
        component.AnimationFinished += (_, _) => ends++;

        Assert.Equal(24, component.LogicalDurationTicks);
        for (var tick = 1; tick <= 24; tick++)
        {
            Assert.Equal(0, ends);
            Displayed(component, world, 180f);
            component.AdvanceLogicalTicks(1);
            Displayed(component, world, 0f);
            Assert.Equal(tick, component.LogicalTick);
        }

        Assert.Equal(1, ends);
    }

    [Fact]
    public void TwoViewsOfTheSameImage_EachQueueTheirOwnDirection_AtTheSameTime()
    {
        var harness = new WorldVideoHarness(null);
        var probe = new SpriteRendererQueueProbe(harness.Renderer);
        var rig = new AnimatedSpriteRig(harness.World, harness.Renderer);
        var sprites = (Dictionary<Guid, Sprite>)SpriteRendererQueueProbe.Field(rig.Sprite, "_spriteById");
        for (byte family = 0; family < 2; family++)
        {
            for (var step = 0; step < 2; step++)
            {
                sprites.Add(StepId(family, step), SpriteRendererQueueProbe.CreateSprite(new Rectangle(family * 16, step * 16, 8, 8), Point.Zero));
            }
        }

        var set = AnimatedSpriteDirectionalAnimationTests.Set("walk",
            Steps("front", 0, AnimationType.Loop, 1f, false, 0f, 0.5f), Steps("back", 1, AnimationType.Loop, 1f, false, 0f, 0.5f));
        rig.Sprite.AddDirectionalAnimation(set);
        rig.Sprite.SetCurrentAnimation(set, true);
        rig.Sprite.OrientationMode = SpriteOrientationMode.FaceCamera;
        rig.Sprite.SeekCurrentAnimation(0.75f);

        foreach (var angle in new[] { 0f, 180f })
        {
            harness.World.SetCurrentRenderFrame(Frame(angle));
            rig.Sprite.SubmitOriented(Rectangle.Empty);
            harness.World.SetCurrentRenderFrame(null);
        }

        Assert.Equal(4, probe.Queue.Count);
        //  Two parts by view, all at the second step (texture row 16): the front is in the column 0, the back in the column 16.
        Assert.Equal(new[] { 0f, 0f, 16f, 16f }, Enumerable.Range(0, 4).Select(index => probe[index].Vertices().Min(vertex => vertex.Texel.X)));
        Assert.All(Enumerable.Range(0, 4), index => Assert.Equal(16f, probe[index].Vertices().Min(vertex => vertex.Texel.Y)));
    }

    [Theory]
    [InlineData(AnimationType.Loop, true)]
    [InlineData(AnimationType.Loop, false)]
    [InlineData(AnimationType.Once, false)]
    public void AShorterDirection_StaysOnItsLastImage(AnimationType type, bool hiddenEnd)
    {
        //  A loop hides its parts at its duration, which it never shows: the last image is the one before.
        var set = AnimatedSpriteDirectionalAnimationTests.Set("walk",
            Steps("front", 0, type, 1f, hiddenEnd, 0f, 0.5f), Steps("back", 1, type, 0.8f, hiddenEnd, 0f, 0.4f));
        var component = Play(set, out var world);

        foreach (var (time, step) in new[] { (0.1f, 0), (0.6f, 1), (0.8f, 1), (0.85f, 1), (0.99f, 1), (0.2f, 0) })
        {
            component.SeekCurrentAnimation(time);
            var part = Displayed(component, world, 180f).Parts[0];
            Assert.Equal(StepId(1, step), part.SpriteId);
            Assert.True(part.Visible, $"hidden at {time}");
        }
    }

    [Fact]
    public void ALongerDirection_IsCutWhenTheFirstOneStartsAgain()
    {
        var set = AnimatedSpriteDirectionalAnimationTests.Set("walk",
            Steps("front", 0, AnimationType.Loop, 1f, false, 0f), Steps("back", 1, AnimationType.Loop, 2f, false, 0f, 0.5f, 1.5f));
        var component = Play(set, out var world);

        component.Update(0.9f);
        Assert.Equal(StepId(1, 1), Displayed(component, world, 180f).Parts[0].SpriteId);
        component.Update(0.2f);
        Assert.Equal(StepId(1, 0), Displayed(component, world, 180f).Parts[0].SpriteId);
    }

    [Fact]
    public void DifferentTimings_AreReportedOnceForEachDirection_AndEqualOnesAreNot()
    {
        var set = AnimatedSpriteDirectionalAnimationTests.Set("timings-walk",
            Steps("front", 0, AnimationType.Loop, 1f, false, 0f),
            Steps("left", 1, AnimationType.Loop, 0.8f, false, 0f),
            Steps("back", 2, AnimationType.Loop, 1f, false, 0f),
            Steps("right", 3, AnimationType.Once, 1f, false, 0f));
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            var component = Play(set, out var world);
            component.InitializeWithWorld(world);
            Play(set, out _);
            Displayed(component, world, 90f);
        }
        finally
        {
            Logs.Close();
        }

        var warnings = logger.Warnings.Where(warning => warning.Contains("'timings-walk'", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, warnings.Count);
        Assert.Contains("direction 2", warnings[0]);
        Assert.Contains("direction 4", warnings[1]);
    }

    [Fact]
    public void WithoutAView_TheFirstDirectionIsShown()
    {
        var component = Play(FourWays(AnimationType.Loop), out _);
        component.SeekCurrentAnimation(0.6f);

        Assert.Same(component.CurrentCompositionState, component.SampleDisplayedState(out _));
    }

    [Fact]
    public void AnEntityThatTurnsUnderItsParent_ShowsItsOtherSides()
    {
        //  The sprite is a child: its forward is the one of its root.
        var component = Play(FourWays(AnimationType.Loop), out var world);
        component.Parent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(90f));

        Assert.Equal(StepId(3, 0), Displayed(component, world, 0f).Parts[0].SpriteId);
        Assert.Equal(StepId(0, 0), Displayed(component, world, 90f).Parts[0].SpriteId);
    }

    [Fact]
    public void ChoosingAndSampling_AllocateNothing()
    {
        var component = Play(FourWays(AnimationType.Loop), out var world);
        var frames = Enumerable.Range(0, 8).Select(index => (RenderFrame?)Frame(index * 45f)).ToArray();
        void Turn(int count)
        {
            for (var index = 0; index < count; index++)
            {
                component.Update(0.03f);
                world.SetCurrentRenderFrame(frames[index % frames.Length]);
                component.SampleDisplayedState(out _);
            }
        }

        Turn(200);
        long before = AllocationWindow.Start();
        Turn(200);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg) => Warnings.Add(msg);

        public void WriteError(string msg)
        {
        }
    }
}
