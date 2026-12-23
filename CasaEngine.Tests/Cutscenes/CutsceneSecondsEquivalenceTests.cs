using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// A version 1 file upgraded on load against the version 2 file an author writes by hand (ADR-0392): the same steps, the
/// same values, the same update on which the next action starts. On a director on a game-driven clock (ADR-0304), WaitFrames
/// N of a file at R frames per second against Wait N / R; on the director of the world at a fixed step, WaitFrames N against
/// Wait N / 60 and FadeScreenFrames N against the explicit FadeScreen of N / 60 seconds, update by update. The updates the
/// seconds actions end on are those measured before the frame actions were removed (T0.2 of the plan); where they differ
/// from the contract of the removed frame actions (the next action at update N + 1, the fade over at update N), it is a
/// difference that the exact steps and the double accumulation of the seconds durations remove (T1.4, T1.5).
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
    public void OnADrivenDirector_AnUpgradedWaitFramesN_AndAWaitOfNOverR_EndOnStepN(int rate)
    {
        foreach (int frames in new[] { 0, 1, 2, 59, 60, 61, 3600 })
        {
            CutsceneAsset upgraded = Load(Version1(rate, $"{{ \"type\": \"WaitFrames\", \"frames\": {frames} }}"));
            CutsceneAsset written = Load(Version2($"{{ \"type\": \"Wait\", \"seconds\": {Seconds(frames, rate)} }}"));

            Assert.Equal(1, upgraded.UpgradedFrom);
            Assert.Equal(frames, RunManualWait(upgraded, rate, frames + 10));
            Assert.Equal(frames, RunManualWait(written, rate, frames + 10));
        }
    }

    /// <summary>
    /// Above the bound that <see cref="CutsceneDirector.StepsFor"/> had before the tolerance of ADR-0392 D7 (25 613 steps at
    /// 25 and 50 per second, where a Wait lasted one step more), a Wait of 25 614 steps lasts 25 614 steps at every rate, as
    /// the removed WaitFrames did, upgraded or written by hand alike.
    /// </summary>
    [Theory]
    [InlineData(15)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(30)]
    [InlineData(50)]
    [InlineData(60)]
    public void OnADrivenDirector_AWaitOf25614Steps_Lasts25614StepsAtEveryRate(int rate)
    {
        const long eventStep = 25614;
        CutsceneAsset upgraded = Load(Version1(rate, "{ \"type\": \"WaitFrames\", \"frames\": 25614 }"));
        CutsceneAsset written = Load(Version2($"{{ \"type\": \"Wait\", \"seconds\": {Seconds(25614, rate)} }}"));

        Assert.Equal(eventStep, RunManualWait(upgraded, rate, 25700));
        Assert.Equal(eventStep, RunManualWait(written, rate, 25700));
    }

    // ---- The director of the world at a fixed step ----

    /// <summary>
    /// The update, counted from 1, on which the action after the wait or the fade runs, and the update after which the fade is
    /// over, at the real fixed step (166 667 ticks) or at the float 1/60, for the upgraded file and the file written by hand
    /// alike, with the same alpha at every update. Their alpha differs from the one of the removed frame ramp (k / N at the
    /// k-th update, recomputed here) by one step of the 8-bit alpha at some updates, never more, because the delta is not
    /// exactly 1/60 and the two ramps round differently; the sum of these differences is the one measured in T0.2.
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
    public void OnTheWorldDirector_UpgradedAndWrittenSecondsActions_EndOnTheseUpdates(
        bool tickDelta, int frames, int waitNext, int fadeEnd, int fadeNext, int alphaDifferences)
    {
        float delta = tickDelta ? TickDelta : FloatDelta;
        string seconds = Seconds(frames, 60);

        Assert.Equal(waitNext, RunWorldWait(Load(Version1(null, $"{{ \"type\": \"WaitFrames\", \"frames\": {frames} }}")), delta, frames + 10));
        Assert.Equal(waitNext, RunWorldWait(Load(Version2($"{{ \"type\": \"Wait\", \"seconds\": {seconds} }}")), delta, frames + 10));

        var upgradedFade = RunWorldFade(Load(Version1(null, FramesFade(frames, string.Empty))), delta, frames + 10);
        var writtenFade = RunWorldFade(Load(Version2(SecondsFade(seconds, string.Empty))), delta, frames + 10);
        Assert.Equal(fadeEnd, upgradedFade.EndUpdate);
        Assert.Equal(fadeNext, upgradedFade.NextUpdate);
        Assert.Equal(fadeEnd, writtenFade.EndUpdate);
        Assert.Equal(fadeNext, writtenFade.NextUpdate);
        Assert.Equal(writtenFade.Alphas, upgradedFade.Alphas);

        int differences = 0;
        for (int index = 0; index < upgradedFade.Alphas.Count; index++)
        {
            byte frameRamp = FrameRampAlpha(index + 1, frames);
            int difference = Math.Abs(frameRamp - upgradedFade.Alphas[index]);
            Assert.True(difference <= 1, $"update {index + 1}: alpha {frameRamp} of the frame ramp against {upgradedFade.Alphas[index]}");
            differences += difference;
        }

        Assert.Equal(alphaDifferences, differences);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(45)]
    public void OnTheWorldDirector_AnUpgradedWipe_CoversTheViewLikeTheWipeWrittenInSeconds(int frames)
    {
        const string wipe = ", \"wipe_edge\": \"Right\", \"wipe_from\": 0.25, \"wipe_to\": 0.75";
        var upgraded = RunWorldFade(Load(Version1(null, FramesFade(frames, wipe))), TickDelta, frames + 10);
        var written = RunWorldFade(Load(Version2(SecondsFade(Seconds(frames, 60), wipe))), TickDelta, frames + 10);

        Assert.Equal(written.Coverages, upgraded.Coverages);
        Assert.Equal(written.Alphas, upgraded.Alphas);
        Assert.Equal(written.NextUpdate, upgraded.NextUpdate);
        Assert.Equal(0.75f, upgraded.Coverages[^1]);
    }

    [Fact]
    public void WithoutAScreenEffectService_AnUpgradedFadeEndsAtOnce_LikeTheFadeWrittenInSeconds()
    {
        Assert.Equal(1, RunWorldWait(Load(Version1(null, FramesFade(30, string.Empty))), TickDelta, 40));
        Assert.Equal(1, RunWorldWait(Load(Version2(SecondsFade(Seconds(30, 60), string.Empty))), TickDelta, 40));
    }

    [Fact]
    public void TheRealFixedStep_And_TheFloatOneSixtieth_AreBothAboveOneSixtieth()
    {
        Assert.Equal(166667L, DisplayRateSettings.ToTicks(60d));
        Assert.True((double)TickDelta > 1d / 60d);
        Assert.True((double)FloatDelta > 1d / 60d);
    }

    // ---- Helpers ----

    // A file of a sequence of the action and an event, at the rate of its frames (version 1) or in seconds (version 2).
    private static string Version1(int? rate, string action)
    {
        string rateKey = rate == null ? string.Empty : $", \"frames_per_second\": {rate.Value}";
        return $$"""{ "id": "6f8a1f8e-1a2b-4c3d-9e0f-000000000010", "name": "Old", "type": "CutsceneAsset", "version": 1{{rateKey}}, "root_action": { "type": "Sequence", "actions": [ {{action}}, { "type": "Event", "name": "next" } ] } }""";
    }

    private static string Version2(string action)
        => $$"""{ "id": "6f8a1f8e-1a2b-4c3d-9e0f-000000000011", "name": "New", "type": "CutsceneAsset", "version": 2, "root_action": { "type": "Sequence", "actions": [ {{action}}, { "type": "Event", "name": "next" } ] } }""";

    private static CutsceneAsset Load(string json)
    {
        var asset = new CutsceneAsset();
        asset.Load(JObject.Parse(json));
        Assert.True(asset.Validate().IsValid);
        return asset;
    }

    // N / R as an author writes it: the shortest decimal of the double.
    private static string Seconds(int frames, int rate) => (frames / (double)rate).ToString("R", CultureInfo.InvariantCulture);

    private static string FramesFade(int frames, string wipe)
        => $"{{ \"type\": \"FadeScreenFrames\", \"from\": [0, 0, 0, 255], \"to\": [0, 0, 0, 0], \"frames\": {frames}, \"layer\": \"AboveUI\", \"blend_mode\": \"AlphaBlend\"{wipe} }}";

    private static string SecondsFade(string seconds, string wipe)
        => $"{{ \"type\": \"FadeScreen\", \"from\": [0, 0, 0, 255], \"to\": [0, 0, 0, 0], \"duration_seconds\": {seconds}, \"layer\": \"AboveUI\", \"blend_mode\": \"AlphaBlend\"{wipe} }}";

    // The alpha of the removed frame ramp from 255 to 0 over N updates after its k-th update: k / N, rounded like the
    // service rounds, the target from the N-th update on, and the target at once for N = 0.
    private static byte FrameRampAlpha(int update, int frames)
        => frames <= 0 ? (byte)0 : (byte)Math.Clamp(MathF.Round(255 + ((0 - 255) * (Math.Min(update, frames) / (float)frames))), 0f, 255f);

    private static long RunManualWait(CutsceneAsset asset, int rate, int maxSteps)
    {
        CutsceneDirector director = new World().RuntimeSystems.CreateCutsceneDirector(rate);
        long eventStep = -1;
        director.EventRaised += (in CutsceneEventNotification notification) => eventStep = notification.ElapsedFrames;
        director.Play(asset);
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

    /// <summary>
    /// Plays <paramref name="asset"/> on the director of the world, without a screen effect service, one coroutine update per
    /// game update of <paramref name="delta"/> seconds. Returns the update, counted from 1, on which its event runs; 0 if it
    /// never runs.
    /// </summary>
    private static int RunWorldWait(CutsceneAsset asset, float delta, int maxUpdates)
    {
        var world = new World();
        int eventUpdate = 0;
        int update = 0;
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification _) => eventUpdate = update;
        world.CutsceneDirector.Play(asset);

        for (update = 1; update <= maxUpdates && eventUpdate == 0; update++)
        {
            world.CoroutineManager.Update(new CoroutineUpdateContext(delta, delta, 1f, update));
        }

        return eventUpdate;
    }

    /// <summary>
    /// Plays <paramref name="asset"/> on the director of the world over a screen effect service, as a game update does: the
    /// coroutines, then the service, each update of <paramref name="delta"/> seconds.
    /// </summary>
    private static FadeRun RunWorldFade(CutsceneAsset asset, float delta, int updates)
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
        harness.World.CutsceneDirector.Play(asset);

        for (update = 1; update <= updates; update++)
        {
            harness.World.CoroutineManager.Update(new CoroutineUpdateContext(delta, delta, 1f, update));
            harness.Service.Update(delta);
            run.Alphas.Add(harness.Service.A);
            run.Coverages.Add(harness.Service.Coverage);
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

        public List<float> Coverages { get; } = new();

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
