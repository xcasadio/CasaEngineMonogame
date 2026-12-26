using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The <c>PlayEffect</c> action (ADR-0351 P7): its file format and its validation.</summary>
public sealed class PlayEffectSerializationTests
{
    private static readonly Guid EffectId = Guid.Parse("aaaaaaaa-1111-2222-3333-444444444444");

    [Fact]
    public void MinimalAction_IsWrittenWithoutDefaults_AndRoundTrips()
    {
        JObject node = Save(new PlayEffectCutsceneActionData { EffectAssetId = EffectId });

        var action = (JObject)node["root_action"]!;
        Assert.Equal(["type", "effect"], action.Properties().Select(property => property.Name).ToArray());

        PlayEffectCutsceneActionData loaded = Load(node);
        Assert.Equal(EffectId, loaded.EffectAssetId);
        Assert.Null(loaded.EntityName);
        Assert.Null(loaded.Bone);
        Assert.Equal(Vector3.Zero, loaded.Offset);
        Assert.True(loaded.Follow);
        Assert.True(loaded.Wait);
        Assert.Empty(loaded.FormatErrors);
    }

    [Fact]
    public void FullAction_RoundTripsAndSavesTheSameText()
    {
        var action = new PlayEffectCutsceneActionData
        {
            EffectAssetId = EffectId,
            EntityName = "$hero",
            Bone = "Hand",
            Offset = new Vector3(0f, 1f, 2f),
            Follow = false,
            Wait = false,
        };

        JObject first = Save(action);
        PlayEffectCutsceneActionData loaded = Load(first);
        JObject second = Save(loaded);

        Assert.Equal("$hero", loaded.EntityName);
        Assert.Equal("Hand", loaded.Bone);
        Assert.Equal(new Vector3(0f, 1f, 2f), loaded.Offset);
        Assert.False(loaded.Follow);
        Assert.False(loaded.Wait);
        Assert.True(JToken.DeepEquals(first["root_action"], second["root_action"]));
    }

    [Fact]
    public void AMalformedField_IsReportedByTheValidator_WithItsKey()
    {
        var node = new JObject
        {
            ["root_action"] = new JObject { ["type"] = "PlayEffect", ["effect"] = EffectId.ToString(), ["wait"] = "yes", ["offset"] = "near" },
        };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);

        CutsceneValidationResult result = asset.Validate();

        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, error => error.Message.Contains("wait"));
        Assert.Contains(result.Messages, error => error.Message.Contains("offset"));
    }

    [Fact]
    public void TheValidator_RequiresTheEffect_AndABoneNeedsAnEntity()
    {
        var withoutEffect = new CutsceneAsset { RootAction = new PlayEffectCutsceneActionData() };
        var boneWithoutEntity = new CutsceneAsset { RootAction = new PlayEffectCutsceneActionData { EffectAssetId = EffectId, Bone = "Hand" } };
        var fine = new CutsceneAsset { RootAction = new PlayEffectCutsceneActionData { EffectAssetId = EffectId, Bone = "Hand", EntityName = "Hero" } };

        Assert.Contains(withoutEffect.Validate().Messages, error => error.Message.Contains("PlayEffect.effect is required"));
        Assert.Contains(boneWithoutEntity.Validate().Messages, error => error.Message.Contains("PlayEffect.bone needs an entity"));
        Assert.True(fine.Validate().IsValid);
    }

    [Fact]
    public void TheValidator_RefusesARoleTheCutsceneDoesNotDeclare()
    {
        var asset = new CutsceneAsset { RootAction = new PlayEffectCutsceneActionData { EffectAssetId = EffectId, EntityName = "$ghost" } };

        Assert.Contains(asset.Validate().Messages, error => error.Message.Contains("$ghost"));
    }

    private static JObject Save(PlayEffectCutsceneActionData action)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = action }, node);
        return node;
    }

    private static PlayEffectCutsceneActionData Load(JObject node)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return Assert.IsType<PlayEffectCutsceneActionData>(asset.RootAction);
    }
}
