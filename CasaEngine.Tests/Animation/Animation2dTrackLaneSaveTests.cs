using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets.Animations;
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
}
