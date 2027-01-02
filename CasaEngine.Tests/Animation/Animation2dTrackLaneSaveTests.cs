using System;
using System.Linq;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>The lane of a track is saved when it is not the one of its part (ADR-0529).</summary>
public sealed class Animation2dTrackLaneSaveTests
{
    private static Animation2dData Animation(string laneId)
    {
        var data = new Animation2dData { Name = "move" };
        data.Tracks.Add(new Animation2dTrackData { LaneId = laneId, TargetPartId = "body", Property = Animation2dTrackProperty.Position });
        return data;
    }

    private static JObject Save(Animation2dData data)
    {
        Assert.True(EditorAssetWriterService.TrySerializeAsset(data, out var saved));
        return saved;
    }

    [Fact]
    public void ALaneThatDiffersFromThePart_ComesBack()
    {
        var saved = Save(Animation("shadow"));

        var loaded = new Animation2dData();
        loaded.Load(saved);

        Assert.Equal("shadow", (string?)saved["tracks"]![0]!["lane_id"]);
        Assert.Equal("shadow", Assert.Single(loaded.Tracks).LaneId);
        Assert.Equal(saved.ToString(), Save(loaded).ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("body")]
    public void TheLaneOfThePart_IsNotWritten(string laneId)
    {
        var saved = Save(Animation(laneId));

        Assert.False(((JObject)saved["tracks"]![0]!).ContainsKey("lane_id"));
    }

    [Fact]
    public void KeyframesOfEveryType_AreWrittenWithTheSameText()
    {
        var spriteId = new Guid("11111111-2222-3333-4444-555555555555");
        var track = new Animation2dTrackData { TargetPartId = "body", Property = Animation2dTrackProperty.Position };
        track.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(0.5f, spriteId));
        track.PositionKeyframes.Add(new Animation2dVector2KeyframeData(0.25f, new Vector2(1.5f, -2f)));
        track.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(0f, true));
        track.DrawOrderKeyframes.Add(new Animation2dIntKeyframeData(1f, 3));
        track.FlipKeyframes.Add(new Animation2dBoolKeyframeData(0.1f, false));
        track.RotationKeyframes.Add(new Animation2dFloatKeyframeData(0.75f, 90.5f));
        var data = new Animation2dData { Name = "move" };
        data.Tracks.Add(track);

        var saved = (JObject)Save(data)["tracks"]![0]!;

        const string expected = "{\"time_seconds\":0.5,\"value\":\"11111111-2222-3333-4444-555555555555\"}|"
            + "{\"time_seconds\":0.25,\"value\":{\"x\":1.5,\"y\":-2.0}}|"
            + "{\"time_seconds\":0.0,\"value\":true}|"
            + "{\"time_seconds\":1.0,\"value\":3}|"
            + "{\"time_seconds\":0.1,\"value\":false}|"
            + "{\"time_seconds\":0.75,\"value\":90.5}";
        var written = string.Join("|", new[] { "sprite", "position", "visible", "draw_order", "flip", "rotation" }
            .Select(kind => Assert.Single((JArray)saved[kind + "_keyframes"]!).ToString(Formatting.None)));
        Assert.Equal(expected, written);
    }
}
