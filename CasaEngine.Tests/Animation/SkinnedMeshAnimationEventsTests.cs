using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>The <c>animation_events</c> key of a <c>.model</c> adds events to the clips of the model (ADR-0445).</summary>
public sealed class SkinnedMeshAnimationEventsTests
{
    private static readonly Guid SoundId = new("b0000000-0000-0000-0000-000000000001");
    private static readonly Guid SkeletonId = new("b0000000-0000-0000-0000-000000000002");
    private static readonly Guid WalkId = new("b0000000-0000-0000-0000-000000000003");
    private static readonly Guid RunId = new("b0000000-0000-0000-0000-000000000004");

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

        var keyframe = Assert.Single(skinnedMesh.AnimationClips[0].EventTrack!.Keyframes);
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

        var names = skinnedMesh.AnimationClips[0].EventTrack!.Keyframes.Select(keyframe => keyframe.EventName);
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

        Assert.Equal("Footstep", Assert.Single(skinnedMesh.AnimationClips[0].EventTrack!.Keyframes).EventName);
    }

    [Theory]
    [InlineData("{ \"time_seconds\": -0.1, \"event_name\": \"Early\" }")]
    [InlineData("{ \"time_seconds\": 0.1, \"event_name\": \"\" }")]
    public void AnEventTheTrackRefuses_SkipsItsClip_WithoutFailingTheModel(string refusedEvent)
    {
        var skinnedMesh = LoadModel("{ \"Reach\": [ " + refusedEvent + " ] }");
        skinnedMesh.SetRiggedModel(AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel);

        skinnedMesh.Initialize(CreateManager(new SoundAsset()));

        Assert.Null(skinnedMesh.AnimationClips[0].EventTrack);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwoModelsOfTheSameGeometry_EachHaveTheirOwnEvents(bool secondLoadsFirst)
    {
        var riggedModel = AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel;
        var first = LoadModel("""{ "Reach": [ { "time_seconds": 0.4, "event_name": "First" } ] }""");
        var second = LoadModel("""{ "Reach": [ { "time_seconds": 0.6, "event_name": "Second" } ] }""");
        var plain = new SkinnedMesh();
        first.SetRiggedModel(riggedModel);
        second.SetRiggedModel(riggedModel);
        plain.SetRiggedModel(riggedModel);

        (secondLoadsFirst ? second : first).Initialize(CreateManager(new SoundAsset()));
        (secondLoadsFirst ? first : second).Initialize(CreateManager(new SoundAsset()));
        plain.Initialize(CreateManager(new SoundAsset()));

        Assert.Equal("First", Assert.Single(first.AnimationClips[0].EventTrack!.Keyframes).EventName);
        Assert.Equal("Second", Assert.Single(second.AnimationClips[0].EventTrack!.Keyframes).EventName);
        Assert.Null(plain.AnimationClips[0].EventTrack);
        Assert.Null(riggedModel.AnimationClips[0].EventTrack);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwoModelsOfTheSameGeometry_EachKeepTheirSeparatedClips(bool secondLoadsFirst)
    {
        var riggedModel = AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel;
        var manager = CreateSeparatedManager(riggedModel);
        var first = LoadSeparatedModel(WalkId);
        var second = LoadSeparatedModel(RunId);
        first.SetRiggedModel(riggedModel);
        second.SetRiggedModel(riggedModel);

        (secondLoadsFirst ? second : first).Initialize(manager);
        (secondLoadsFirst ? first : second).Initialize(manager);

        Assert.Equal("Walk", Assert.Single(first.AnimationClips).Name);
        Assert.Equal("Run", Assert.Single(second.AnimationClips).Name);
        Assert.Equal("Reach", Assert.Single(riggedModel.AnimationClips).Name);

        first.Dispose();
        manager.CollectUnreferenced();

        Assert.Equal("Run", Assert.Single(second.AnimationClips).Name);
    }

    [Fact]
    public void AModelWithoutOwnClips_ShowsTheClipsGivenToItsRiggedModel()
    {
        var skinnedMesh = AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>());
        var riggedModel = skinnedMesh.RiggedModel;
        var component = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
        var clip = new AnimationClip("Given", riggedModel.SkeletonDefinition, Array.Empty<JointAnimationTrack>(), 1f);

        riggedModel.OverrideRuntimeAnimationAssets(riggedModel.SkeletonDefinition, new[] { clip });
        component.Update(0f);

        Assert.Same(clip, Assert.Single(skinnedMesh.AnimationClips));
        Assert.Same(clip, Assert.Single(component.AnimationClips));
    }

    [Fact]
    public void ComponentsOfTwoModelsOfTheSameGeometry_PlayTheirOwnClips()
    {
        var riggedModel = AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel;
        var manager = CreateSeparatedManager(riggedModel);
        var first = LoadSeparatedModel(WalkId);
        var second = LoadSeparatedModel(RunId);
        first.SetRiggedModel(riggedModel);
        second.SetRiggedModel(riggedModel);
        first.Initialize(manager);
        second.Initialize(manager);

        var firstComponent = new SkinnedMeshComponent { SkinnedMesh = first };
        var secondComponent = new SkinnedMeshComponent { SkinnedMesh = second };

        Assert.Equal("Walk", Assert.Single(firstComponent.AnimationClips).Name);
        Assert.Equal("Run", Assert.Single(secondComponent.AnimationClips).Name);
    }

    private static SkinnedMesh LoadSeparatedModel(Guid clipId)
    {
        var asset = new SkinnedMeshAsset { Name = "Hero", SkeletonAssetId = SkeletonId, DefaultAnimationClipAssetId = clipId };
        var document = new JObject();
        SkinnedMeshAssetJsonWriter.Save(asset, document);
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.Load(document);
        return skinnedMesh;
    }

    // The separated skeleton has the joints of the geometry; the two clips are distinct assets on it.
    private static AssetContentManager CreateSeparatedManager(RiggedModel riggedModel)
    {
        var skeleton = riggedModel.SkeletonDefinition;
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [SkeletonId] = new AssetInfo(SkeletonId) { Name = "skeleton", FileName = "hero.skeleton" },
            [WalkId] = new AssetInfo(WalkId) { Name = "walk", FileName = "walk.skeletonAnim" },
            [RunId] = new AssetInfo(RunId) { Name = "run", FileName = "run.skeletonAnim" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };
        manager.RegisterAssetLoader(typeof(SkeletonDefinition), new FixedAssetLoader(skeleton));
        manager.RegisterAssetLoader(typeof(AnimationClip), new ClipLoader(skeleton));
        return manager;
    }

    private sealed class ClipLoader : IAssetLoader
    {
        private readonly SkeletonDefinition _skeleton;

        public ClipLoader(SkeletonDefinition skeleton) => _skeleton = skeleton;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var name = Path.GetFileName(fileName) == "walk.skeletonAnim" ? "Walk" : "Run";
            return new AnimationClip(name, _skeleton, Array.Empty<JointAnimationTrack>(), 1f);
        }

        public bool IsFileSupported(string fileName) => true;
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
        SkinnedMeshAssetJsonWriter.Save(asset, document);
        Assert.Null(document["animation_events"]);

        var clipEvents = new SkinnedMeshClipEventsAsset("Walk");
        clipEvents.Events.Add(new AnimationEventAsset(0.4f, "Footstep") { Sound = new AnimationEventSoundAsset(SoundId, BoneName: "LeftFoot", Group: "feet") });
        asset.AnimationEvents.Add(clipEvents);
        document = new JObject();
        SkinnedMeshAssetJsonWriter.Save(asset, document);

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
