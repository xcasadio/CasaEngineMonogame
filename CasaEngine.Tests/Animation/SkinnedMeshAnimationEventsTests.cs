using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Rendering.Models;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>The <c>animation_events</c> key of a <c>.model</c> adds events to the clips of the model (ADR-0409).</summary>
public sealed class SkinnedMeshAnimationEventsTests
{
    private static readonly Guid SoundId = new("b0000000-0000-0000-0000-000000000001");

    [Fact]
    public void TheEventsOfTheModel_AreAddedToItsClip_WithTheirSound()
    {
        var sound = new SoundAsset { Name = "step" };
        var manager = CreateManager(sound);
        var skinnedMesh = LoadModel("""
            { "Reach": [ { "time_seconds": 0.4, "event_name": "Footstep",
                           "sound": { "sound_asset_id": "b0000000-0000-0000-0000-000000000001", "bone": "Hand" } } ] }
            """);
        skinnedMesh.SetRiggedModel(AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel);

        skinnedMesh.Initialize(manager);

        var keyframe = Assert.Single(skinnedMesh.RiggedModel.AnimationClips[0].EventTrack!.Keyframes);
        Assert.Equal(0.4f, keyframe.TimeSeconds);
        Assert.Equal("Footstep", keyframe.EventName);
        Assert.Same(sound, keyframe.Sound!.SoundAsset);
        Assert.Equal(1, keyframe.Sound.JointIndex);
    }

    [Fact]
    public void TheEventsOfTheModel_FollowTheOwnEventsOfTheClip_AtTheSameTime()
    {
        var skinnedMesh = LoadModel("""
            { "Reach": [ { "time_seconds": 0.75, "event_name": "Late" }, { "time_seconds": 0.5, "event_name": "Added" } ] }
            """);
        skinnedMesh.SetRiggedModel(AnimationEventSoundPlaybackTests.CreateSkinnedMesh(new[]
        {
            new AnimationEventKeyframe(0.25f, "OwnEarly"),
            new AnimationEventKeyframe(0.5f, "Own"),
        }).RiggedModel);

        skinnedMesh.Initialize(CreateManager(new SoundAsset()));

        var names = skinnedMesh.RiggedModel.AnimationClips[0].EventTrack!.Keyframes.Select(keyframe => keyframe.EventName);
        Assert.Equal(new[] { "OwnEarly", "Own", "Added", "Late" }, names);
    }

    [Fact]
    public void AnUnknownClip_IsSkipped_AndTheOtherClipsGetTheirEvents()
    {
        var skinnedMesh = LoadModel("""
            { "Missing": [ { "time_seconds": 0.1, "event_name": "Lost" } ], "Reach": [ { "time_seconds": 0.4, "event_name": "Footstep" } ] }
            """);
        skinnedMesh.SetRiggedModel(AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel);

        skinnedMesh.Initialize(CreateManager(new SoundAsset()));

        Assert.Equal("Footstep", Assert.Single(skinnedMesh.RiggedModel.AnimationClips[0].EventTrack!.Keyframes).EventName);
    }

    [Theory]
    [InlineData("{ \"time_seconds\": -0.1, \"event_name\": \"Early\" }")]
    [InlineData("{ \"time_seconds\": 0.1, \"event_name\": \"\" }")]
    public void AnEventTheTrackRefuses_SkipsItsClip_WithoutFailingTheModel(string refusedEvent)
    {
        var skinnedMesh = LoadModel("{ \"Reach\": [ " + refusedEvent + " ] }");
        skinnedMesh.SetRiggedModel(AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel);

        skinnedMesh.Initialize(CreateManager(new SoundAsset()));

        Assert.Null(skinnedMesh.RiggedModel.AnimationClips[0].EventTrack);
    }

    [Fact]
    public void TwoModelsOfTheSameGeometry_DoNotStackTheirEvents()
    {
        var riggedModel = AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel;
        var first = LoadModel("""{ "Reach": [ { "time_seconds": 0.4, "event_name": "First" } ] }""");
        var second = LoadModel("""{ "Reach": [ { "time_seconds": 0.6, "event_name": "Second" } ] }""");
        first.SetRiggedModel(riggedModel);
        second.SetRiggedModel(riggedModel);

        first.Initialize(CreateManager(new SoundAsset()));
        second.Initialize(CreateManager(new SoundAsset()));

        // The clips are shared by both models: the last one wins, as for separated clips.
        Assert.Equal("Second", Assert.Single(riggedModel.AnimationClips[0].EventTrack!.Keyframes).EventName);
    }

    [Fact]
    public void TheModel_GivesTheSoundsOfItsEventsBack_WhenItIsDisposed()
    {
        var manager = CreateManager(new SoundAsset());
        var skinnedMesh = LoadModel("""
            { "Reach": [ { "time_seconds": 0.4, "event_name": "Footstep", "sound": { "sound_asset_id": "b0000000-0000-0000-0000-000000000001" } } ] }
            """);
        skinnedMesh.SetRiggedModel(AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel);
        skinnedMesh.Initialize(manager);
        Assert.Equal(0, manager.CollectUnreferenced());

        skinnedMesh.Dispose();

        Assert.Equal(1, manager.CollectUnreferenced());
    }

    [Fact]
    public void TheKey_RoundTrips_AndIsNotWrittenWhenEmpty()
    {
        var asset = new SkinnedMeshAsset { Name = "Hero" };
        var document = new JObject();
        SkinnedMeshAssetJsonSerializer.Save(asset, document);
        Assert.Null(document["animation_events"]);

        var clipEvents = new SkinnedMeshClipEventsAsset("Walk");
        clipEvents.Events.Add(new AnimationEventAsset(0.4f, "Footstep") { Sound = new AnimationEventSoundAsset(SoundId, BoneName: "LeftFoot", Group: "feet") });
        asset.AnimationEvents.Add(clipEvents);
        document = new JObject();
        SkinnedMeshAssetJsonSerializer.Save(asset, document);

        var loaded = new SkinnedMeshAsset();
        loaded.Load(JObject.Parse(document.ToString()));

        var loadedClip = Assert.Single(loaded.AnimationEvents);
        Assert.Equal("Walk", loadedClip.ClipName);
        Assert.Equal(clipEvents.Events[0], Assert.Single(loadedClip.Events));
    }

    [Fact]
    public void AMalformedKey_FailsTheRead_NamingTheModel()
    {
        var document = CreateDocument("""{ "Walk": 3 }""");

        var exception = Assert.Throws<FormatException>(() => new SkinnedMeshAsset().Load(document));

        Assert.Contains("Model 'Hero'", exception.Message);
        Assert.Contains("'Walk'", exception.Message);
    }

    private static SkinnedMesh LoadModel(string animationEventsJson)
    {
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.Load(CreateDocument(animationEventsJson));
        return skinnedMesh;
    }

    private static JObject CreateDocument(string animationEventsJson)
    {
        return new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Hero",
            ["animation_events"] = JToken.Parse(animationEventsJson),
        };
    }

    private static AssetContentManager CreateManager(SoundAsset sound)
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [SoundId] = new AssetInfo(SoundId) { Name = "step", FileName = "step.sound" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };
        manager.RegisterAssetLoader(typeof(SoundAsset), new FixedAssetLoader(sound));
        return manager;
    }

    private sealed class FixedAssetLoader : IAssetLoader
    {
        private readonly object _asset;

        public FixedAssetLoader(object asset) => _asset = asset;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _asset;

        public bool IsFileSupported(string fileName) => true;
    }
}
