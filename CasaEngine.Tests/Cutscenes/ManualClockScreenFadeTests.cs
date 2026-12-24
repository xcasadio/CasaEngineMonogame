using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// Screen fades on a director the game advances (ADR-0398). The world's director gives the reference: the values it draws
/// update by update are the values a game-driven director poses step by step.
/// </summary>
public sealed class ManualClockScreenFadeTests
{
    private const byte WitnessMarker = 9;

    // ---- The reference of the world's director (ADR-0340) ----

    public static TheoryData<int, bool> FadeShapes() => new()
    {
        { 0, false },
        { 1, false },
        { 3, false },
        { 4, false },
        { 0, true },
        { 1, true },
        { 3, true },
        { 4, true },
    };

    [Theory]
    [MemberData(nameof(FadeShapes))]
    public void TheWorldsDirector_DrawsKOverFOnTheKthUpdate_AndRunsTheNextActionAtFPlusOne(int frames, bool wipe)
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData fade = Fade(frames, wipe, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        IReadOnlyList<DrawnValue> drawn = harness.RecordWorld(WithWitness(fade), frames + 3);

        for (int update = 1; update <= drawn.Count; update++)
        {
            DrawnValue value = drawn[update - 1];
            int witnessUpdate = frames == 0 ? 1 : frames + 1;
            if (update >= witnessUpdate)
            {
                Assert.Equal(WitnessMarker, value.R);
                continue;
            }

            Assert.Equal(Expected(fade, update), value);
        }
    }

    [Fact]
    public void TheScreenEffectComponent_UpdatesAfterTheGameplayComponents()
    {
        // CasaEngineGame.Update runs GameManager.UpdateWorld before base.Update, which updates the game components in their
        // UpdateOrder, lower first (https://docs.monogame.net/api/Microsoft.Xna.Framework.GameComponent.html). A component of
        // the default order, or the world update, that steps a director therefore poses before the overlay is submitted.
        var harness = new Harness();

        Assert.Equal((int)ComponentUpdateOrder.ScreenEffects, harness.Component.UpdateOrder);
        Assert.True(ComponentUpdateOrder.ScreenEffects > ComponentUpdateOrder.Default);
        Assert.True(ComponentUpdateOrder.ScreenEffects > ComponentUpdateOrder.Audio);
    }

    // ---- A game-driven director (ADR-0398) ----

    public static TheoryData<int, bool> ShapesForSteps() => FadeShapes();

    [Theory]
    [MemberData(nameof(ShapesForSteps))]
    public void AGameDrivenDirector_PosesStepByStepWhatTheWorldsDirectorDrawsUpdateByUpdate(int frames, bool wipe)
    {
        FadeScreenCutsceneActionData fade = Fade(frames, wipe, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        IReadOnlyList<DrawnValue> world = new Harness().RecordWorld(WithWitness(fade), frames + 3);
        IReadOnlyList<DrawnValue> stepped = new Harness().RecordSteps(WithWitness(fade), frames + 3);

        Assert.Equal(world, stepped);
    }

    public static TheoryData<ScreenEffectLayer, SpriteBlendMode> LayersAndBlends()
    {
        var data = new TheoryData<ScreenEffectLayer, SpriteBlendMode>();
        foreach (ScreenEffectLayer layer in new[] { ScreenEffectLayer.BelowUI, ScreenEffectLayer.AboveUI })
        {
            foreach (SpriteBlendMode blend in new[] { SpriteBlendMode.Opaque, SpriteBlendMode.AlphaBlend, SpriteBlendMode.Additive, SpriteBlendMode.Subtractive })
            {
                data.Add(layer, blend);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(LayersAndBlends))]
    public void EveryLayerAndBlend_StepsAsOnTheWorldsDirector(ScreenEffectLayer layer, SpriteBlendMode blend)
    {
        FadeScreenCutsceneActionData fade = Fade(3, false, layer, blend);
        IReadOnlyList<DrawnValue> stepped = new Harness().RecordSteps(fade, 3);

        for (int step = 1; step <= 3; step++)
        {
            Assert.Equal(Expected(fade, step), stepped[step - 1]);
        }
    }

    [Fact]
    public void AStepHeldByTheGame_ChangesNothing_WhateverTheFramesAndTheirDeltas()
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData fade = Fade(4, true, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        CutsceneDirector director = harness.PlaySteps(fade);

        for (int step = 1; step <= 4; step++)
        {
            director.Step();
            DrawnValue posed = harness.Read();
            Assert.Equal(Expected(fade, step), posed);

            // Frames of the game without a step (a held step, a pause): the component updates the service each frame.
            for (int frame = 1; frame <= step * 3; frame++)
            {
                harness.Service.Update(frame * 0.37f);
                Assert.Equal(posed, harness.Read());
                Assert.False(harness.Service.IsFading);
            }
        }
    }

    [Fact]
    public void SeveralStepsInOneFrame_ShowTheValueOfTheLastOne()
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData fade = Fade(6, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.AlphaBlend);
        CutsceneDirector director = harness.PlaySteps(fade);

        director.Step();
        director.Step();
        director.Step();
        harness.Service.Update(0.05f);

        Assert.Equal(Expected(fade, 3), harness.Read());
    }

    [Fact]
    public void ANewPlayAdvancedNSteps_PosesWhatTheContinuousPlayPosedAtStepN()
    {
        FadeScreenCutsceneActionData fade = Fade(5, true, ScreenEffectLayer.AboveUI, SpriteBlendMode.Subtractive);
        IReadOnlyList<DrawnValue> continuous = new Harness().RecordSteps(WithWitness(fade), 8);

        for (int steps = 1; steps <= 8; steps++)
        {
            var harness = new Harness();
            CutsceneDirector director = harness.PlaySteps(WithWitness(fade));
            for (int step = 0; step < steps; step++)
            {
                director.Step();
            }

            Assert.Equal(continuous[steps - 1], harness.Read());
        }
    }

    [Fact]
    public void TwoPlaysOfTheSameAsset_PoseTheSameValues()
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData fade = Fade(4, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        IReadOnlyList<DrawnValue> first = harness.RecordSteps(fade, 6);
        IReadOnlyList<DrawnValue> second = harness.RecordSteps(fade, 6);

        Assert.Equal(first, second);
    }

    [Fact]
    public void InAParallel_TheFadeStepsAsInASequence_AndAnAtFiresOnItsStep()
    {
        FadeScreenCutsceneActionData fade = Fade(4, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        var alone = new Harness();
        IReadOnlyList<DrawnValue> sequence = alone.RecordSteps(new SequenceCutsceneActionData { Actions = { fade } }, 4);

        var timed = new Harness();
        long atAlone = timed.StepOfEvent(new SequenceCutsceneActionData { Actions = { At(2, "mark") } }, 6);

        var harness = new Harness();
        var parallel = new ParallelCutsceneActionData { Actions = { fade, At(2, "mark") } };
        IReadOnlyList<DrawnValue> inParallel = harness.RecordSteps(parallel, 4);
        long atInParallel = new Harness().StepOfEvent(parallel, 6);

        Assert.Equal(sequence, inParallel);
        Assert.Equal(atAlone, atInParallel);
        Assert.True(atAlone > 0);
    }

    [Fact]
    public void AStopBeforeTheEnd_PosesTheTargetAtOnce_WithoutAFurtherStep()
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData fade = Fade(6, true, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        CutsceneDirector director = harness.PlaySteps(fade);
        director.Step();
        director.Step();
        Assert.Equal(Expected(fade, 2), harness.Read());

        director.Stop();

        Assert.Equal(Expected(fade, 6), harness.Read());
        Assert.False(director.IsPlaying);

        // The stopped play poses nothing more when the game steps the director again.
        director.Step();
        director.Step();
        harness.Service.Update(0.1f);
        Assert.Equal(Expected(fade, 6), harness.Read());
    }

    [Fact]
    public void AFadeThatReachedItsTarget_IsNotPosedAgain_ByItsLastWaitNorByAStop()
    {
        var harness = new Harness();
        CutsceneDirector director = harness.PlaySteps(new SequenceCutsceneActionData
        {
            Actions = { Fade(2, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive), new WaitCutsceneActionData { Seconds = 1f } },
        });
        director.Step();
        director.Step();

        // Another writer of the overlay, a game for example, keeps what it sets once the fade is over.
        harness.Service.Clear();
        director.Step();
        Assert.False(harness.Service.Active);
        director.Stop();
        Assert.False(harness.Service.Active);
    }

    [Fact]
    public void ReleasingTheDirector_PosesTheTargetOfAnUnfinishedFade()
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData fade = Fade(6, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        CutsceneDirector director = harness.PlaySteps(fade);
        director.Step();

        harness.World.RuntimeSystems.ReleaseCutsceneDirector(director);

        Assert.Equal(Expected(fade, 6), harness.Read());
    }

    [Fact]
    public void TheExplicitForm_SetsItsOrder_NullWithoutOne()
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData fade = Fade(2, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        fade.SortOrder = 150;
        harness.PlaySteps(fade).Step();
        Assert.Equal(150, harness.Service.SortOrder);

        harness.PlaySteps(Fade(2, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive)).Step();
        Assert.Null(harness.Service.SortOrder);
    }

    [Fact]
    public void AReplacingPlay_PosesTheOldTargetFirst_ThenItsOwnSteps()
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData oldFade = Fade(6, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        var newFade = new FadeScreenCutsceneActionData
        {
            From = new Color(255, 255, 255, 255),
            To = new Color(0, 0, 0, 0),
            DurationSeconds = 4 * StepSeconds,
            Layer = ScreenEffectLayer.AboveUI,
            BlendMode = SpriteBlendMode.Additive,
        };

        CutsceneDirector director = harness.PlaySteps(oldFade);
        director.Step();
        director.Step();

        director.Play(new CutsceneAsset { Name = "Replacing", RootAction = newFade });
        Assert.Equal(Expected(oldFade, 6), harness.Read());

        for (int step = 1; step <= 5; step++)
        {
            director.Step();
            harness.Service.Update(0.1f);
            Assert.Equal(Expected(newFade, step), harness.Read());
        }
    }

    [Fact]
    public void ClearingTheWorld_PosesTheTargetOfAnUnfinishedFade()
    {
        // A world of its own, without the stand-in game of the harness, which World.Clear cannot take apart: the service is
        // given by an effect host.
        var world = new World();
        var service = new ScreenEffectService();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.EffectHost = new Host { ScreenEffects = service };
        FadeScreenCutsceneActionData fade = Fade(6, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        director.Play(new CutsceneAsset { Name = "Cleared", RootAction = fade });
        director.Step();
        Assert.Equal(Expected(fade, 1).R, service.R);

        world.Clear();

        Assert.False(director.IsPlaying);
        DrawnValue target = Expected(fade, 6);
        Assert.Equal((target.R, target.G, target.B, target.A), (service.R, service.G, service.B, service.A));
    }

    [Fact]
    public void AFailedSiblingBranch_PosesTheTargetOfAnUnfinishedFade()
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData fade = Fade(8, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        // The failing branch comes first: the Parallel waits for its branches in order, and unwinds once the first one ends
        // on a failed play, while the fade is still running.
        var root = new ParallelCutsceneActionData
        {
            Actions =
            {
                new SequenceCutsceneActionData
                {
                    Actions =
                    {
                        new WaitCutsceneActionData { Seconds = 2 * StepSeconds },
                        new SetVisibleCutsceneActionData { EntityName = "Missing", Visible = true },
                    },
                },
                fade,
            },
        };

        CutsceneDirector director = harness.PlaySteps(root);
        CutsceneRuntimeState? ended = null;
        director.Ended += (_, args) => ended = args.State;
        int steps = 0;
        while (steps < 8 && ended == null)
        {
            director.Step();
            steps++;
        }

        Assert.Equal(CutsceneRuntimeState.Failed, ended);
        Assert.True(steps < 8, $"The play failed on step {steps}, after the fade had ended.");
        Assert.Equal(Expected(fade, 8), harness.Read());
        director.Step();
        Assert.Equal(Expected(fade, 8), harness.Read());
    }

    [Fact]
    public void WithAnEffectHost_ThePosesGoToItsService()
    {
        var harness = new Harness();
        var hostService = new ScreenEffectService();
        FadeScreenCutsceneActionData fade = Fade(3, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        CutsceneDirector director = harness.World.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.EffectHost = new Host { ScreenEffects = hostService };
        director.Play(new CutsceneAsset { Name = "Hosted", RootAction = fade });

        director.Step();
        director.Step();

        Assert.Equal(Expected(fade, 2).R, hostService.R);
        Assert.Equal(Expected(fade, 2).A, hostService.A);
        Assert.False(harness.Service.Active);
    }

    [Fact]
    public void WithoutAService_TheFadeStillLastsItsSteps()
    {
        var harness = new Harness();
        CutsceneDirector director = harness.World.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.EffectHost = new Host();
        long eventStep = 0;
        long steps = 0;
        director.EventRaised += (in CutsceneEventNotification _) => eventStep = steps;
        var root = new SequenceCutsceneActionData
        {
            Actions =
            {
                Fade(3, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive),
                new EventCutsceneActionData { Name = "after" },
            },
        };

        director.Play(new CutsceneAsset { Name = "NoService", RootAction = root });
        for (steps = 1; steps <= 6; steps++)
        {
            director.Step();
        }

        // As with a service: the fade poses on steps 1 to 3, the next action runs on step 4.
        Assert.Equal(4, eventStep);
    }

    [Fact]
    public void AFadeInProgress_AllocatesNothingPerStep()
    {
        var harness = new Harness();
        FadeScreenCutsceneActionData fade = Fade(200, true, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive);
        CutsceneDirector director = harness.PlaySteps(fade);
        director.Step();
        director.Step();

        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            director.Step();
            harness.Service.Update(0.016f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(Expected(fade, 102), harness.Read());
    }

    [Fact]
    public void TheGameDrivenDirector_AcceptsAScreenFade()
    {
        var harness = new Harness();
        CutsceneDirector director = harness.PlaySteps(Fade(2, false, ScreenEffectLayer.BelowUI, SpriteBlendMode.Additive));

        Assert.True(director.IsPlaying);
        Assert.Equal(CutsceneRuntimeState.Playing, director.GetDebugSnapshot().State);
    }

    // ---- The colour-only form on a game-driven clock (ADR-0398 D1) ----

    [Theory]
    [InlineData(0.5f, 4)]
    [InlineData(0.01f, 1)]
    [InlineData(0.3f, 3)]
    public void AColourOnlyFade_LastsItsStepsFromTheColourOfItsFirstStep(float seconds, int steps)
    {
        var harness = new Harness();
        harness.Service.SetOverlay(10, 20, 30, 77, SpriteBlendMode.Opaque);
        var fade = new FadeScreenCutsceneActionData { R = 200, G = 100, B = 0, DurationSeconds = seconds, BlendMode = SpriteBlendMode.Additive };
        FadeScreenCutsceneActionData equivalent = SecondsEquivalent(steps);

        IReadOnlyList<DrawnValue> stepped = harness.RecordSteps(WithWitness(fade), steps + 2);

        for (int step = 1; step <= steps; step++)
        {
            Assert.Equal(Expected(equivalent, step), stepped[step - 1]);
        }

        Assert.Equal(WitnessMarker, stepped[steps].R);
    }

    [Fact]
    public void AColourOnlyFadeOfNoDuration_PosesItsTargetAndTheNextActionRunsOnTheSameStep()
    {
        var harness = new Harness();
        var fade = new FadeScreenCutsceneActionData { R = 200, G = 100, B = 0, DurationSeconds = 0f, BlendMode = SpriteBlendMode.Additive };
        var root = new SequenceCutsceneActionData { Actions = { fade, new EventCutsceneActionData { Name = "after" } } };

        Assert.Equal(1, harness.StepOfEvent(root, 3));
        Assert.Equal((200, 100, 0, 255), (harness.Service.R, harness.Service.G, harness.Service.B, harness.Service.A));
    }

    [Fact]
    public void AColourOnlyFade_HoldsBetweenSteps_AndAStopPosesItsTarget()
    {
        var harness = new Harness();
        harness.Service.SetOverlay(10, 20, 30, SpriteBlendMode.Opaque);
        var fade = new FadeScreenCutsceneActionData { R = 200, G = 100, B = 0, DurationSeconds = 0.5f, BlendMode = SpriteBlendMode.Additive };
        FadeScreenCutsceneActionData equivalent = SecondsEquivalent(4);
        CutsceneDirector director = harness.PlaySteps(fade);

        director.Step();
        director.Step();
        for (int frame = 0; frame < 5; frame++)
        {
            harness.Service.Update(0.2f);
            Assert.Equal(Expected(equivalent, 2), harness.Read());
        }

        director.Stop();
        Assert.Equal(Expected(equivalent, 4), harness.Read());
    }

    [Fact]
    public void AColourOnlyFadeInProgress_AllocatesNothingPerStep()
    {
        var harness = new Harness();
        CutsceneDirector director = harness.PlaySteps(new FadeScreenCutsceneActionData { R = 255, G = 255, B = 255, DurationSeconds = 20f, BlendMode = SpriteBlendMode.Additive });
        director.Step();
        director.Step();

        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            director.Step();
            harness.Service.Update(0.016f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // The explicit form that poses what a colour-only fade of that many steps poses: from the colour of the service at full
    // opacity (SetOverlay(10, 20, 30, ...)), to the target at full opacity, below the UI as the service's default layer.
    private static FadeScreenCutsceneActionData SecondsEquivalent(int steps)
        => new()
        {
            From = new Color(10, 20, 30, 255),
            To = new Color(200, 100, 0, 255),
            DurationSeconds = steps * StepSeconds,
            Layer = ScreenEffectLayer.BelowUI,
            BlendMode = SpriteBlendMode.Additive,
        };

    // ---- Helpers ----

    // An eighth of a second is exact in binary: the ramp of the world's director and the steps meet on the same values.
    private const int Rate = 8;
    private const float StepSeconds = 1f / Rate;

    private static AtCutsceneActionData At(int steps, string eventName)
        => new() { Seconds = steps / (float)Rate, Actions = { new EventCutsceneActionData { Name = eventName } } };

    private sealed class Host : ICutsceneEffectHost
    {
        public AudioService Audio => null;

        public ScreenEffectService ScreenEffects { get; set; }

        public bool AllowGameRequest(CutsceneActionData action) => false;
    }

    /// <summary>What the overlay shows after an update: the values the component submits.</summary>
    internal readonly record struct DrawnValue(byte R, byte G, byte B, byte A, float Coverage, ScreenEffectLayer Layer, SpriteBlendMode Blend, bool Active);

    /// <summary>
    /// The value the k-th update of a fade draws, computed as ScreenEffectService.Update does: k / F of the way, the exact
    /// target from k = F.
    /// </summary>
    internal static DrawnValue Expected(FadeScreenCutsceneActionData fade, int k)
    {
        Color from = fade.From!.Value;
        Color to = fade.To!.Value;
        int frames = (int)MathF.Round(fade.DurationSeconds * Rate);
        float progress = frames <= 0 || k >= frames ? 1f : k / (float)frames;
        float fromCoverage = fade.WipeEdge.HasValue ? fade.WipeFrom!.Value : 1f;
        float toCoverage = fade.WipeEdge.HasValue ? fade.WipeTo!.Value : 1f;
        float coverage = progress >= 1f ? toCoverage : fromCoverage + ((toCoverage - fromCoverage) * progress);
        return new DrawnValue(
            Lerp(from.R, to.R, progress),
            Lerp(from.G, to.G, progress),
            Lerp(from.B, to.B, progress),
            Lerp(from.A, to.A, progress),
            coverage,
            fade.Layer!.Value,
            fade.BlendMode,
            true);
    }

    internal static FadeScreenCutsceneActionData Fade(int frames, bool wipe, ScreenEffectLayer layer, SpriteBlendMode blend)
    {
        var fade = new FadeScreenCutsceneActionData
        {
            From = new Color(0, 40, 200, 255),
            To = new Color(250, 120, 20, 30),
            DurationSeconds = frames * StepSeconds,
            Layer = layer,
            BlendMode = blend,
        };

        if (wipe)
        {
            fade.WipeEdge = ScreenWipeEdge.Top;
            fade.WipeFrom = 0.2f;
            fade.WipeTo = 0.9f;
        }

        return fade;
    }

    /// <summary>The fade, then an instant fade that paints the red channel with a marker: it shows the update it ran in.</summary>
    internal static SequenceCutsceneActionData WithWitness(CutsceneActionData action)
        => new()
        {
            Actions =
            {
                action,
                new FadeScreenCutsceneActionData
                {
                    From = new Color((int)WitnessMarker, 0, 0, 0),
                    To = new Color((int)WitnessMarker, 0, 0, 0),
                    Layer = ScreenEffectLayer.AboveUI,
                    BlendMode = SpriteBlendMode.AlphaBlend,
                },
            },
        };

    private static byte Lerp(byte from, byte to, float progress)
    {
        var value = from + ((to - from) * progress);
        return (byte)Math.Clamp(MathF.Round(value), 0f, 255f);
    }

    internal sealed class Harness
    {
        public Harness()
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(componentsField);
            componentsField!.SetValue(game, new GameComponentCollection());

            Component = new ScreenEffectComponent(game);
            SetBackingField(game, nameof(CasaEngineGame.ScreenEffectComponent), Component);

            World = new World();
            SetBackingField(World, nameof(World.Game), game);
        }

        public World World { get; }

        public ScreenEffectComponent Component { get; }

        public ScreenEffectService Service => Component.Service;

        private CutsceneDirector _director;

        public DrawnValue Read()
            => new(Service.R, Service.G, Service.B, Service.A, Service.Coverage, Service.Layer, Service.Blend, Service.Active);

        /// <summary>Plays <paramref name="root"/> on the world's director and reads the overlay after each of <paramref name="updates"/> game updates.</summary>
        public IReadOnlyList<DrawnValue> RecordWorld(CutsceneActionData root, int updates)
        {
            World.CutsceneDirector.Play(new CutsceneAsset { Name = "WorldFade", RootAction = root });
            Assert.True(World.CutsceneDirector.IsPlaying);

            var drawn = new List<DrawnValue>();
            for (int update = 1; update <= updates; update++)
            {
                World.CoroutineManager.Update(new CoroutineUpdateContext(StepSeconds, StepSeconds, 1f, update));
                Service.Update(StepSeconds);
                drawn.Add(Read());
            }

            return drawn;
        }

        /// <summary>Plays <paramref name="root"/> on a new director on a game-driven clock; the caller steps it.</summary>
        public CutsceneDirector PlaySteps(CutsceneActionData root)
        {
            _director ??= World.RuntimeSystems.CreateCutsceneDirector(Rate);
            _director.Play(new CutsceneAsset { Name = "SteppedFade", RootAction = root });
            Assert.True(_director.IsPlaying, string.Join(" | ", _director.GetDebugSnapshot().ValidationMessages.Select(message => message.Message)));
            return _director;
        }

        /// <summary>Plays <paramref name="root"/> on a game-driven director and reads the overlay after each of <paramref name="steps"/> steps, one per game frame.</summary>
        public IReadOnlyList<DrawnValue> RecordSteps(CutsceneActionData root, int steps)
        {
            CutsceneDirector director = PlaySteps(root);
            var drawn = new List<DrawnValue>();
            for (int step = 1; step <= steps; step++)
            {
                director.Step();
                Service.Update(0.1f);
                drawn.Add(Read());
            }

            return drawn;
        }

        /// <summary>The step, from 1, on which <paramref name="root"/> raises its first event on a game-driven director; 0 when it raises none.</summary>
        public long StepOfEvent(CutsceneActionData root, int steps)
        {
            CutsceneDirector director = PlaySteps(root);
            long raised = 0;
            long current = 0;
            CutsceneEventHandler handler = (in CutsceneEventNotification _) =>
            {
                if (raised == 0)
                {
                    raised = current;
                }
            };
            director.EventRaised += handler;
            for (current = 1; current <= steps; current++)
            {
                director.Step();
            }

            director.EventRaised -= handler;
            return raised;
        }

        private static void SetBackingField(object instance, string propertyName, object value)
        {
            var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            field!.SetValue(instance, value);
        }
    }
}
