using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The row animation of a particle flipbook: version 6 format, defaults and validation (ADR-0384).</summary>
public sealed class ParticleFlipbookRowFormatTests
{
    private static ParticleEffectAsset AssetWithFlipbook(Action<FlipbookModule> configure)
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        emitter.Modules.Add(new FlipbookModule { Columns = 8, Rows = 2, FrameCount = 8, FramesPerSecond = 15f });
        configure(emitter.GetOrAddModule<FlipbookModule>());
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static JObject Save(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static string Flipbook(int version, string keys)
        => $"{{\"version\":{version},\"emitters\":[{{\"renderer\":{{\"flipbook\":{{\"columns\":8,\"rows\":2,\"frame_count\":8,{keys}}}}}}}]}}";

    [Fact]
    public void SingleRowRandom_RoundTripsAtVersion6()
    {
        ParticleEffectAsset asset = AssetWithFlipbook(flipbook =>
        {
            flipbook.Animation = ParticleFlipbookAnimation.SingleRow;
            flipbook.RowMode = ParticleFlipbookRowMode.Random;
        });
        Assert.Empty(asset.Validate());

        JObject saved = Save(asset);
        Assert.Equal(6, (int)saved["version"]!);
        Assert.Equal(6, (int)saved["schema_version"]!);
        var flipbookNode = (JObject)saved["emitters"]![0]!["renderer"]!["flipbook"]!;
        Assert.Equal("single_row", (string)flipbookNode["animation"]!);
        Assert.Equal("random", (string)flipbookNode["row_mode"]!);
        Assert.Null(flipbookNode["row"]);

        var loaded = new ParticleEffectAsset();
        loaded.Load(saved);
        FlipbookModule flipbook = loaded.Emitters[0].GetOrAddModule<FlipbookModule>();
        Assert.Equal(ParticleFlipbookAnimation.SingleRow, flipbook.Animation);
        Assert.Equal(ParticleFlipbookRowMode.Random, flipbook.RowMode);
        Assert.Equal(0, flipbook.Row);
        Assert.True(JToken.DeepEquals(saved, Save(loaded)));
    }

    [Fact]
    public void SingleRowFixed_WritesItsRow()
    {
        ParticleEffectAsset asset = AssetWithFlipbook(flipbook =>
        {
            flipbook.Animation = ParticleFlipbookAnimation.SingleRow;
            flipbook.Row = 1;
        });
        Assert.Empty(asset.Validate());

        JObject saved = Save(asset);
        var flipbookNode = (JObject)saved["emitters"]![0]!["renderer"]!["flipbook"]!;
        Assert.Null(flipbookNode["row_mode"]);
        Assert.Equal(1, (int)flipbookNode["row"]!);

        var loaded = new ParticleEffectAsset();
        loaded.Load(saved);
        Assert.Equal(1, loaded.Emitters[0].GetOrAddModule<FlipbookModule>().Row);
    }

    [Fact]
    public void WholeSheet_KeepsItsVersionAndWritesNoRowKey()
    {
        JObject saved = Save(AssetWithFlipbook(_ => { }));
        Assert.Equal(ParticleEffectAsset.LegacyWriteVersion, (int)saved["version"]!);
        var flipbookNode = (JObject)saved["emitters"]![0]!["renderer"]!["flipbook"]!;
        Assert.Null(flipbookNode["animation"]);
        Assert.Null(flipbookNode["row_mode"]);
        Assert.Null(flipbookNode["row"]);
    }

    [Theory]
    [InlineData("\"animation\":\"single_row\"", "animation")]
    [InlineData("\"row_mode\":\"random\"", "row_mode")]
    [InlineData("\"row\":1", "row")]
    public void RowKeys_AreRefusedUnderVersion5WithTheirPath(string keys, string key)
    {
        var error = Assert.Throws<JsonSerializationException>(
            () => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), JObject.Parse(Flipbook(5, keys))));
        Assert.Equal($"emitters[0].renderer.flipbook.{key}: requires particle version 6.", error.Message);
    }

    [Theory]
    [InlineData("\"animation\":\"rows\"", "emitters[0].renderer.flipbook.animation: must be whole_sheet or single_row")]
    [InlineData("\"animation\":1", "emitters[0].renderer.flipbook.animation: must be whole_sheet or single_row")]
    [InlineData("\"row_mode\":\"custom\"", "emitters[0].renderer.flipbook.row_mode: must be fixed or random")]
    [InlineData("\"row\":\"1\"", "emitters[0].renderer.flipbook.row: must be an integer")]
    [InlineData("\"row\":1.5", "emitters[0].renderer.flipbook.row: must be an integer")]
    public void InvalidRowKeys_AreRefusedWithTheirPath(string keys, string message)
    {
        var error = Assert.Throws<JsonSerializationException>(
            () => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), JObject.Parse(Flipbook(6, keys))));
        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void AVersionAfterTheCurrentOne_IsNewerThanTheReader()
    {
        const int newer = ParticleEffectAsset.CurrentVersion + 1;
        Assert.True(ParticleEffectAssetJsonSerializer.CanMigrate(6));
        Assert.True(ParticleEffectAssetJsonSerializer.CanMigrate(7));
        Assert.False(ParticleEffectAssetJsonSerializer.CanMigrate(newer));
        Assert.Contains($"supported version {ParticleEffectAsset.CurrentVersion}", Assert.Throws<InvalidOperationException>(
            () => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), new JObject { ["version"] = newer })).Message);
    }

    [Fact]
    public void SingleRow_CountsTheCellsOfARow()
    {
        var flipbook = new FlipbookModule { Columns = 4, Rows = 3, FrameCount = 12 };
        Assert.Equal(12, flipbook.EffectiveFrameCount);
        flipbook.Animation = ParticleFlipbookAnimation.SingleRow;
        Assert.Equal(4, flipbook.EffectiveFrameCount);
        flipbook.FrameCount = 3;
        Assert.Equal(3, flipbook.EffectiveFrameCount);
        Assert.False(flipbook.IsDefault);
    }

    [Theory]
    [InlineData(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Fixed, 9, 0, "single_row frame count (9) must not exceed the columns (8)")]
    [InlineData(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Fixed, 8, 2, "row (2) must be from 0 to rows - 1 (1)")]
    [InlineData(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Fixed, 8, -1, "row (-1) must be from 0 to rows - 1 (1)")]
    [InlineData(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Random, 8, 1, "row is only read with row_mode fixed")]
    [InlineData(ParticleFlipbookAnimation.WholeSheet, ParticleFlipbookRowMode.Random, 8, 0, "row_mode and row need animation single_row")]
    [InlineData(ParticleFlipbookAnimation.WholeSheet, ParticleFlipbookRowMode.Fixed, 8, 1, "row_mode and row need animation single_row")]
    [InlineData((ParticleFlipbookAnimation)5, ParticleFlipbookRowMode.Fixed, 8, 0, "animation 5 is not an animation")]
    [InlineData(ParticleFlipbookAnimation.SingleRow, (ParticleFlipbookRowMode)5, 8, 0, "row mode 5 is not a row mode")]
    public void InvalidRowSettings_AreReported(ParticleFlipbookAnimation animation, ParticleFlipbookRowMode rowMode, int frameCount, int row, string message)
    {
        ParticleEffectAsset asset = AssetWithFlipbook(flipbook =>
        {
            flipbook.Animation = animation;
            flipbook.RowMode = rowMode;
            flipbook.FrameCount = frameCount;
            flipbook.Row = row;
        });
        Assert.Contains(asset.Validate(), error => error.Contains(message, StringComparison.Ordinal));
    }
}
