using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

#pragma warning disable CS0618 // Characterization of the deprecated frame actions (ADR-0341) against their seconds replacements.

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// Characterization, before the seconds-only durations, of what the frame-counted actions give against the seconds actions
/// that replace them: on a director on a game-driven clock (ADR-0304), WaitFrames N against Wait N / R; on the director of
/// the world at a fixed step, WaitFrames N against Wait N / 60 and FadeScreenFrames N against the explicit FadeScreen of N / 60
/// seconds, update by update. The cases where the two differ today are marked as such.
/// </summary>
public sealed class CutsceneSecondsEquivalenceTests
{
    // ---- A director on a game-driven clock ----

    [Theory]
    [InlineData(15)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(30)]
    [InlineData(50)]
    [InlineData(60)]
    public void OnADrivenDirector_WaitFramesN_AndWaitOfNOverR_EndOnTheSameStep(int rate)
    {
        foreach (int frames in new[] { 0, 1, 2, 59, 60, 61, 3600 })
        {
            Assert.Equal(frames, RunManualWait(new WaitFramesCutsceneActionData { Frames = frames }, rate, frames + 10));
            Assert.Equal(frames, RunManualWait(new WaitCutsceneActionData { Seconds = (float)frames / rate }, rate, frames + 10));
        }
    }

    /// <summary>
    /// Above the bound of <see cref="CutsceneDirector.StepsFor"/> for its rate (25 613 steps at 25 and 50 per second), the Wait
    /// of today lasts one step more than WaitFrames: a difference of today, which the seconds-only durations remove.
    /// </summary>
    [Theory]
    [InlineData(15, 25614)]
    [InlineData(24, 25614)]
    [InlineData(25, 25615)]
    [InlineData(30, 25614)]
    [InlineData(50, 25615)]
    [InlineData(60, 25614)]
    public void OnADrivenDirector_AWaitOf25614Steps_EndsOnTheStepOfItsRate(int rate, long secondsEventStep)
    {
        Assert.Equal(25614, RunManualWait(new WaitFramesCutsceneActionData { Frames = 25614 }, rate, 25700));
        Assert.Equal(secondsEventStep, RunManualWait(new WaitCutsceneActionData { Seconds = 25614f / rate }, rate, 25700));
    }

    // ---- The director of the world at a fixed step ----

    /// <summary>
    /// The update, counted from 1, on which the action after the wait or the fade runs, and the update after which the fade is
    /// over, at the real fixed step (166 667 ticks) or at the float 1/60. WaitFrames N and FadeScreenFrames N keep their
    /// contract: the next action at update N + 1, the fade over at update N (1 for N = 0). The seconds actions of today
    /// accumulate float deltas: where their numbers differ from those, it is a difference of today (for example N = 692 with
    /// either delta, N = 60 with the float delta), which the double accumulation of the seconds-only durations removes. The
    /// value of the fade differs at some updates by one step of the 8-bit alpha, never more, because the delta is not exactly
    /// 1/60 and the two ramps round differently; the sum of these differences is pinned.
    /// </summary>
    [Theory]
    [InlineData(true, 0, 1, 1, 1, 0)]
    [InlineData(true, 1, 2, 1, 2, 0)]
    [InlineData(true, 2, 3, 2, 3, 1)]
    [InlineData(true, 30, 31, 30, 31, 7)]
    [InlineData(true, 60, 61, 60, 61, 7)]
    [InlineData(true, 109, 110, 109, 110, 0)]
    [InlineData(true, 241, 242, 242, 243, 0)]
    [InlineData(true, 482, 483, 482, 483, 0)]
    [InlineData(true, 497, 498, 497, 498, 0)]
    [InlineData(true, 600, 601, 600, 601, 6)]
    [InlineData(true, 692, 694, 693, 694, 1)]
    [InlineData(true, 964, 966, 965, 966, 1)]
    [InlineData(true, 3600, 3602, 3601, 3602, 7)]
    [InlineData(false, 0, 1, 1, 1, 0)]
    [InlineData(false, 1, 2, 1, 2, 0)]
    [InlineData(false, 2, 3, 2, 3, 0)]
    [InlineData(false, 30, 31, 30, 31, 3)]
    [InlineData(false, 60, 61, 61, 62, 5)]
    [InlineData(false, 109, 111, 110, 111, 0)]
    [InlineData(false, 241, 243, 242, 243, 0)]
    [InlineData(false, 482, 483, 482, 483, 0)]
    [InlineData(false, 497, 498, 497, 498, 0)]
    [InlineData(false, 600, 601, 600, 601, 6)]
    [InlineData(false, 692, 694, 693, 694, 1)]
    [InlineData(false, 964, 966, 965, 966, 1)]
    [InlineData(false, 3600, 3602, 3601, 3602, 7)]
    public void OnTheWorldDirector_FramesAndSecondsActions_EndOnTheseUpdates(
        bool tickDelta, int frames, int waitNext, int fadeEnd, int fadeNext, int alphaDifferences)
    {
        float delta = tickDelta ? TickDelta : FloatDelta;

        Assert.Equal(frames + 1, RunWorldWait(new WaitFramesCutsceneActionData { Frames = frames }, delta, frames + 10));
        Assert.Equal(waitNext, RunWorldWait(new WaitCutsceneActionData { Seconds = frames / 60f }, delta, frames + 10));

        var framesFade = RunWorldFade(FramesFade(frames), delta, frames + 10);
        var secondsFade = RunWorldFade(SecondsFade(frames), delta, frames + 10);
        Assert.Equal(Math.Max(frames, 1), framesFade.EndUpdate);
        Assert.Equal(frames + 1, framesFade.NextUpdate);
        Assert.Equal(fadeEnd, secondsFade.EndUpdate);
        Assert.Equal(fadeNext, secondsFade.NextUpdate);

        int differences = 0;
        for (int index = 0; index < framesFade.Alphas.Count; index++)
        {
            int difference = Math.Abs(framesFade.Alphas[index] - secondsFade.Alphas[index]);
            Assert.True(difference <= 1, $"update {index + 1}: alpha {framesFade.Alphas[index]} against {secondsFade.Alphas[index]}");
            differences += difference;
        }

        Assert.Equal(alphaDifferences, differences);
    }

    [Fact]
    public void TheRealFixedStep_And_TheFloatOneSixtieth_AreBothAboveOneSixtieth()
    {
        Assert.Equal(166667L, DisplayRateSettings.ToTicks(60d));
        Assert.True((double)TickDelta > 1d / 60d);
        Assert.True((double)FloatDelta > 1d / 60d);
    }

    // ---- Helpers ----

    private static long RunManualWait(CutsceneActionData wait, int rate, int maxSteps)
    {
        CutsceneDirector director = new World().RuntimeSystems.CreateCutsceneDirector(rate);
        long eventStep = -1;
        director.EventRaised += (in CutsceneEventNotification notification) => eventStep = notification.ElapsedFrames;
        director.Play(new CutsceneAsset
        {
            Name = "Wait",
            RootAction = new SequenceCutsceneActionData { Actions = { wait, new EventCutsceneActionData { Name = "next" } } },
        });
        for (int step = 0; step < maxSteps && eventStep < 0; step++)
        {
            director.Step();
        }

        return eventStep;
    }

    /// <summary>The delta of one update at the fixed step of the display settings, 166 667 ticks (DisplayRateSettings.ToTicks).</summary>
    private static readonly float TickDelta = (float)TimeSpan.FromTicks(DisplayRateSettings.ToTicks(60d)).TotalSeconds;

    /// <summary>The delta 1/60 written as a float.</summary>
    private static readonly float FloatDelta = 1f / 60f;

    private static FadeScreenFramesCutsceneActionData FramesFade(int frames)
        => new()
        {
            From = new Color(0, 0, 0, 255),
            To = new Color(0, 0, 0, 0),
            Frames = frames,
            Layer = ScreenEffectLayer.AboveUI,
            BlendMode = SpriteBlendMode.AlphaBlend,
        };

    private static FadeScreenCutsceneActionData SecondsFade(int frames)
        => new()
        {
            From = new Color(0, 0, 0, 255),
            To = new Color(0, 0, 0, 0),
            DurationSeconds = frames / 60f,
            Layer = ScreenEffectLayer.AboveUI,
            BlendMode = SpriteBlendMode.AlphaBlend,
        };

    /// <summary>
    /// Plays <paramref name="wait"/> then an event on the director of the world, one coroutine update per game update of
    /// <paramref name="delta"/> seconds. Returns the update, counted from 1, on which the event runs; 0 if it never runs.
    /// </summary>
    private static int RunWorldWait(CutsceneActionData wait, float delta, int maxUpdates)
    {
        var world = new World();
        int eventUpdate = 0;
        int update = 0;
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification _) => eventUpdate = update;
        world.CutsceneDirector.Play(new CutsceneAsset
        {
            Name = "Wait",
            RootAction = new SequenceCutsceneActionData { Actions = { wait, new EventCutsceneActionData { Name = "next" } } },
        });

        for (update = 1; update <= maxUpdates && eventUpdate == 0; update++)
        {
            world.CoroutineManager.Update(new CoroutineUpdateContext(delta, delta, 1f, update));
        }

        return eventUpdate;
    }

    /// <summary>
    /// Plays <paramref name="fade"/> then an event on the director of the world over a screen effect service, as a game
    /// update does: the coroutines, then the service, each update of <paramref name="delta"/> seconds.
    /// </summary>
    private static FadeRun RunWorldFade(CutsceneActionData fade, float delta, int updates)
    {
        var harness = new Harness();
        var run = new FadeRun();
        int update = 0;
        harness.World.CutsceneDirector.EventRaised += (in CutsceneEventNotification _) =>
        {
            if (run.NextUpdate == 0)
            {
                run.NextUpdate = update;
            }
        };
        harness.World.CutsceneDirector.Play(new CutsceneAsset
        {
            Name = "Fade",
            RootAction = new SequenceCutsceneActionData { Actions = { fade, new EventCutsceneActionData { Name = "next" } } },
        });

        for (update = 1; update <= updates; update++)
        {
            harness.World.CoroutineManager.Update(new CoroutineUpdateContext(delta, delta, 1f, update));
            harness.Service.Update(delta);
            run.Alphas.Add(harness.Service.A);
            if (run.EndUpdate == 0 && !harness.Service.IsFading)
            {
                run.EndUpdate = update;
            }
        }

        return run;
    }

    private sealed class FadeRun
    {
        public List<byte> Alphas { get; } = new();

        /// <summary>The first update after which the service no longer fades.</summary>
        public int EndUpdate { get; set; }

        /// <summary>The update on which the action after the fade runs.</summary>
        public int NextUpdate { get; set; }
    }

    private sealed class Harness
    {
        public Harness()
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(componentsField);
            componentsField!.SetValue(game, new GameComponentCollection());

            var component = new ScreenEffectComponent(game);
            SetBackingField(game, nameof(CasaEngineGame.ScreenEffectComponent), component);

            World = new World();
            SetBackingField(World, nameof(World.Game), game);
            Service = component.Service;
        }

        public World World { get; }

        public ScreenEffectService Service { get; }

        private static void SetBackingField(object instance, string propertyName, object value)
        {
            var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            field!.SetValue(instance, value);
        }
    }
}
