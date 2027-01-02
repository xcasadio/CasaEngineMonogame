using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>ADR-0638: the smooth curve of the tracks, allowed in a cutscene and refused in a visual effect.</summary>
public sealed class EffectTrackSmoothTests
{
    [Fact]
    public void BetweenTwoKeys_TheValueStaysBetweenThem_AndIsExactOnEach()
    {
        EffectTrack track = Numbers((0, 1f), (1, 10f), (1.2, 10.5f), (3, 0.1f), (4, 0.1f));

        foreach (EffectTrackKey key in track.Keys)
        {
            Assert.Equal(key.Value.X, track.EvaluateNumber(key.Time));
        }

        for (int index = 0; index < track.KeyCount - 1; index++)
        {
            EffectTrackKey a = track.Keys[index];
            EffectTrackKey b = track.Keys[index + 1];
            for (int step = 0; step <= 100; step++)
            {
                float value = track.EvaluateNumber(a.Time + (b.Time - a.Time) * step / 100.0);

                Assert.InRange(value, MathF.Min(a.Value.X, b.Value.X), MathF.Max(a.Value.X, b.Value.X));
                Assert.True(value > 0f, "a scale with positive keys stays positive");
            }
        }
    }

    [Fact]
    public void ThroughTheKeys_TheSpeedDoesNotJump()
    {
        EffectTrack track = Numbers((0, 0f), (1, 1f), (1.5, 5f), (4, 6f));

        const double step = 1e-4;
        foreach (double key in new[] { 1.0, 1.5 })
        {
            double before = (track.EvaluateNumber(key) - track.EvaluateNumber(key - step)) / step;
            double after = (track.EvaluateNumber(key + step) - track.EvaluateNumber(key)) / step;

            Assert.Equal(before, after, 0.05);
        }
    }

    [Fact]
    public void TwoTurnsWithTwoKeys_AreMadeAtAConstantSpeed()
    {
        EffectTrack track = Numbers((0, 0f), (2, 720f));

        for (int step = 0; step <= 20; step++)
        {
            Assert.Equal(36f * step, track.EvaluateNumber(step / 10.0), 2);
        }
    }

    [Fact]
    public void ASegmentOfAnotherCurve_DoesNotCount_AtTheEdgeOfARunOfSmoothSegments()
    {
        var track = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Smooth);
        track.AddKey(0, Vector4.Zero, EffectTrackInterpolation.Step);
        track.AddKey(1, new Vector4(100f, 0f, 0f, 0f));
        track.AddKey(2, new Vector4(101f, 0f, 0f, 0f), EffectTrackInterpolation.Linear);
        track.AddKey(3, new Vector4(0f, 0f, 0f, 0f));

        // The only smooth segment is straight: the step before it and the line after it change nothing.
        Assert.Equal(0f, track.EvaluateNumber(0.5));
        Assert.Equal(100.25f, track.EvaluateNumber(1.25), 3);
        Assert.Equal(50.5f, track.EvaluateNumber(2.5), 3);
    }

    [Fact]
    public void ReadAtASteppedClock_ItGivesTheValueOfTheTime_AndAllocatesNothing()
    {
        EffectTrack track = Numbers((0, 0f), (0.5, 2f), (1.5, 3f), (2, 9f));
        for (int step = 0; step <= 120; step++)
        {
            Assert.Equal(track.Evaluate(step / 60.0), track.EvaluateAtStep(step, 60));
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step <= 120; step++)
        {
            track.Evaluate(step / 60.0);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void ACutscene_ReadsAndWritesTheSmoothCurve_OfATrackAndOfAKey()
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, Cutscene("smooth", "smooth"));
        var action = Assert.IsType<AnimateTransformCutsceneActionData>(asset.RootAction);

        Assert.True(asset.Validate().IsValid);
        Assert.Equal(EffectTrackInterpolation.Smooth, action.Tracks[0].Track.Interpolation);
        Assert.Equal(EffectTrackInterpolation.Smooth, action.Tracks[0].Track.Keys[0].Interpolation);
        var saved = new JObject();
        CutsceneAssetJsonWriter.Save(asset, saved);
        var track = saved["root_action"]!["tracks"]!["position"]!;
        Assert.Equal("smooth", (string)track["interpolation"]!);
        Assert.Equal("smooth", (string)track["keys"]![0]!["interpolation"]!);
    }

    [Fact]
    public void ACutscene_ListsTheSmoothCurve_InTheMessageOfAWrongOne()
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, Cutscene("round", "linear"));

        Assert.Contains(asset.Validate().Messages, message => message.Message.Contains("decelerate, smooth"));
    }

    [Fact]
    public void AVisualEffect_RefusesATrackBuiltByCode_AndTheEditingOfAnElement()
    {
        var asset = new VisualEffectAsset();
        var element = new VisualEffectParticlesElement { Name = "p" };
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear)));
        element.Tracks[0].Track.AddKey(0, Vector4.Zero, EffectTrackInterpolation.Smooth);
        asset.Elements.Add(element);

        Assert.Contains(VisualEffectValidator.Validate(asset).Errors, message => message.Message.Contains("\"smooth\""));
        Assert.False(VisualEffectAssetEditing.TrySetInterpolation(element, VisualEffectProperty.Position, EffectTrackInterpolation.Smooth));
    }

    private static JObject Cutscene(string trackCurve, string keyCurve) => new()
    {
        ["version"] = 2,
        ["root_action"] = JObject.Parse($$"""
            {
              "type": "AnimateTransform", "entity": "hero",
              "tracks": {
                "position": {
                  "interpolation": "{{trackCurve}}",
                  "keys": [
                    { "t": 0, "v": { "x": 0, "y": 0, "z": 0 }, "interpolation": "{{keyCurve}}" },
                    { "t": 1, "v": { "x": 1, "y": 0, "z": 0 } }
                  ]
                }
              }
            }
            """),
    };

    private static EffectTrack Numbers(params (double Time, float Value)[] keys)
    {
        var track = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Smooth);
        foreach ((double time, float value) in keys)
        {
            track.AddNumberKey(time, value);
        }

        return track;
    }
}
