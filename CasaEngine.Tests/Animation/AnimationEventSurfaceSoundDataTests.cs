using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>Format, validation and copies of the <c>surfaces</c> of the sound of an animation event (ADR-0545).</summary>
public sealed class AnimationEventSurfaceSoundDataTests
{
    private static readonly Guid DefaultId = new("6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f60");
    private static readonly Guid WoodId = new("6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f61");
    private static readonly Guid GrassId = new("6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f62");

    private static AnimationEventSoundAsset SoundWithSurfaces(params AnimationEventSurfaceSoundAsset[] surfaces)
        => new(DefaultId, BoneName: "LeftFoot", Group: "feet") { Surfaces = surfaces };

    [Fact]
    public void EventSerializer_WritesTheSurfacesInTheirOrder_AndReadsThemBack()
    {
        var animationEvent = new AnimationEventAsset(0.25f, "Footstep")
        {
            Sound = SoundWithSurfaces(new AnimationEventSurfaceSoundAsset("wood", WoodId), new AnimationEventSurfaceSoundAsset("grass", GrassId)),
        };

        var node = AnimationEventAssetJsonWriter.Save(animationEvent);
        var surfaces = Assert.IsType<JArray>(node["sound"]!["surfaces"]);

        Assert.Equal(2, surfaces.Count);
        Assert.Equal("wood", surfaces[0]["surface"]!.Value<string>());
        Assert.Equal(WoodId.ToString(), surfaces[0]["sound_asset_id"]!.Value<string>());
        Assert.Equal("grass", surfaces[1]["surface"]!.Value<string>());

        var loaded = AnimationEventAssetJsonSerializer.Load(JObject.Parse(node.ToString()));
        Assert.Equal(animationEvent, loaded);
        Assert.Equal(new[] { "wood", "grass" }, loaded.Sound.Surfaces.Select(surface => surface.Surface));
    }

    [Fact]
    public void EventSerializer_DoesNotWriteEmptySurfaces()
    {
        var animationEvent = new AnimationEventAsset(0.25f, "Footstep") { Sound = SoundWithSurfaces() };

        var node = AnimationEventAssetJsonWriter.Save(animationEvent);

        Assert.Null(node["sound"]!["surfaces"]);
        Assert.Empty(AnimationEventAssetJsonSerializer.Load(node).Sound.Surfaces);
    }

    [Fact]
    public void ClipSerializer_RewritesAClipWithASoundWithoutSurfaces_Identically()
    {
        var document = JObject.Parse("""
            {
              "id": "0c0e7d1e-3f39-4a37-9d38-2a3c9b9b0d11",
              "name": "Walk",
              "skeleton_asset_id": "1d1e7d1e-3f39-4a37-9d38-2a3c9b9b0d12",
              "duration_seconds": 1.0,
              "loop_period_seconds": 0.0,
              "joint_tracks": [],
              "events": [
                { "time_seconds": 0.25, "event_name": "Footstep", "sound": { "sound_asset_id": "6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f60", "bone": "LeftFoot", "group": "feet" } }
              ]
            }
            """);
        var clipAsset = new AnimationClipAsset();
        clipAsset.Load(document);

        var rewritten = new JObject();
        AnimationClipAssetJsonWriter.Save(clipAsset, rewritten);

        Assert.True(JToken.DeepEquals(document["events"], rewritten["events"]), rewritten["events"]!.ToString());
        Assert.Empty(clipAsset.Events[0].Sound.Surfaces);
    }

    [Fact]
    public void ModelSerializer_RoundTripsTheSurfacesOfItsEvents()
    {
        var asset = new SkinnedMeshAsset { Name = "Hero" };
        var clipEvents = new SkinnedMeshClipEventsAsset("Walk");
        clipEvents.Events.Add(new AnimationEventAsset(0.25f, "Footstep") { Sound = SoundWithSurfaces(new AnimationEventSurfaceSoundAsset("wood", WoodId)) });
        asset.AnimationEvents.Add(clipEvents);

        var document = new JObject();
        SkinnedMeshAssetJsonWriter.Save(asset, document);
        var loaded = new SkinnedMeshAsset();
        loaded.Load(JObject.Parse(document.ToString()));

        Assert.Equal(clipEvents.Events[0], Assert.Single(Assert.Single(loaded.AnimationEvents).Events));
    }

    [Fact]
    public void ModelSerializer_RewritesEventsWithASoundWithoutSurfaces_Identically()
    {
        var document = JObject.Parse("""
            {
              "id": "0c0e7d1e-3f39-4a37-9d38-2a3c9b9b0d21",
              "name": "Hero",
              "animation_events": {
                "Walk": [
                  { "time_seconds": 0.25, "event_name": "Footstep", "sound": { "sound_asset_id": "6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f60", "bone": "LeftFoot", "group": "feet" } }
                ]
              }
            }
            """);
        var asset = new SkinnedMeshAsset();
        asset.Load(document);

        var rewritten = new JObject();
        SkinnedMeshAssetJsonWriter.Save(asset, rewritten);

        Assert.True(JToken.DeepEquals(document["animation_events"], rewritten["animation_events"]), rewritten["animation_events"]!.ToString());
        Assert.Empty(Assert.Single(Assert.Single(asset.AnimationEvents).Events).Sound.Surfaces);
    }

    [Fact]
    public void TheRuntimeSound_ComparesItsSurfacesEntryByEntry()
    {
        var sound = new AnimationEventSound(DefaultId, Group: "feet")
        {
            Surfaces = new List<AnimationEventSurfaceSound> { new("wood", WoodId), new("grass", GrassId) },
        };
        var sameEntries = sound with { Surfaces = new[] { new AnimationEventSurfaceSound("wood", WoodId), new AnimationEventSurfaceSound("grass", GrassId) } };
        var otherOrder = sound with { Surfaces = new[] { new AnimationEventSurfaceSound("grass", GrassId), new AnimationEventSurfaceSound("wood", WoodId) } };
        var fewerEntries = sound with { Surfaces = new[] { new AnimationEventSurfaceSound("wood", WoodId) } };

        Assert.Equal(sound, sameEntries);
        Assert.Equal(sound.GetHashCode(), sameEntries.GetHashCode());
        Assert.NotEqual(sound, otherOrder);
        Assert.NotEqual(sound, fewerEntries);
        Assert.NotEqual(sound, sound with { JointIndex = 3 });
        Assert.Equal(new AnimationEventSound(DefaultId), new AnimationEventSound(DefaultId));
    }

    [Fact]
    public void TheEditorSerializerOfA2dAnimation_KeepsTheSurfaces()
    {
        var animation = new Animation2dData { Name = "Run" };
        var animationEvent = new AnimationEventAsset(0.25f, "Footstep")
        {
            Sound = new AnimationEventSoundAsset(DefaultId) { Surfaces = new[] { new AnimationEventSurfaceSoundAsset("wood", WoodId) } },
        };
        animation.Events.Add(animationEvent);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(animation, out var document));
        var loaded = new Animation2dData();
        loaded.Load(document);

        Assert.Equal(animationEvent, Assert.Single(loaded.Events));
    }

    [Theory]
    [InlineData("\"surfaces\": 3", "'sound.surfaces' must be an array")]
    [InlineData("\"surfaces\": [ 3 ]", "'sound.surfaces[0]' must be an object")]
    [InlineData("\"surfaces\": [ { \"surface\": 4, \"sound_asset_id\": \"6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f61\" } ]", "'sound.surfaces[0].surface' must be a string")]
    [InlineData("\"surfaces\": [ { \"surface\": \"wood\", \"sound_asset_id\": \"not-a-guid\" } ]", "'sound.surfaces[0].sound_asset_id' is not a valid asset id")]
    [InlineData("\"surfaces\": [ { \"surface\": \"wood\", \"sound_asset_id\": \"6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f61\", \"volume\": 0.5 } ]", "'sound.surfaces[0].volume' is not a key of a surface entry")]
    public void ClipSerializer_RefusesMalformedSurfaces_NamingClipEventAndKey(string surfacesJson, string expectedMessage)
    {
        var eventNode = JObject.Parse("{ \"sound\": { \"sound_asset_id\": \"6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f60\", " + surfacesJson + " } }");
        eventNode["time_seconds"] = 0.25f;
        eventNode["event_name"] = "Footstep";
        var document = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Walk",
            ["events"] = new JArray { eventNode },
        };

        var exception = Assert.Throws<FormatException>(() => new AnimationClipAsset().Load(document));

        Assert.Contains("Animation clip 'Walk'", exception.Message);
        Assert.Contains("event 'Footstep'", exception.Message);
        Assert.Contains(expectedMessage, exception.Message);
    }

    [Fact]
    public void Converter_GivesTheSurfacesToTheRuntimeSound_AndBackToTheAsset()
    {
        var clipAsset = CreateClipAsset(SoundWithSurfaces(new AnimationEventSurfaceSoundAsset("wood", WoodId), new AnimationEventSurfaceSoundAsset("grass", GrassId)));

        var clip = AnimationAssetDataConverter.CreateAnimationClip(clipAsset, CreateSkeleton());
        var sound = clip.EventTrack!.GetKeyframe(0).Sound!;

        Assert.Equal(DefaultId, sound.SoundAssetId);
        Assert.Equal(2, sound.Surfaces.Count);
        Assert.Equal("wood", sound.Surfaces[0].Surface);
        Assert.Equal(WoodId, sound.Surfaces[0].SoundAssetId);
        Assert.Equal("grass", sound.Surfaces[1].Surface);
        Assert.Null(sound.Surfaces[0].SoundAsset);

        var backToAsset = AnimationAssetDataConverter.CreateAnimationClipAsset(clip, Guid.NewGuid());
        Assert.Equal(clipAsset.Events[0], backToAsset.Events[0]);
    }

    [Fact]
    public void Converter_GivesAnEventWithoutSurfacesAnEmptyList()
    {
        var clip = AnimationAssetDataConverter.CreateAnimationClip(CreateClipAsset(new AnimationEventSoundAsset(DefaultId)), CreateSkeleton());

        Assert.Empty(clip.EventTrack!.GetKeyframe(0).Sound!.Surfaces);
    }

    [Theory]
    [InlineData("", "6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f61", "'sound.surfaces[0].surface' is empty")]
    [InlineData("  ", "6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f61", "'sound.surfaces[0].surface' is empty")]
    [InlineData("wood", "00000000-0000-0000-0000-000000000000", "'sound.surfaces[0].sound_asset_id' is missing or empty")]
    public void Converter_RefusesAnInvalidSurface_NamingClipEventAndKey(string surface, string soundAssetId, string expectedMessage)
    {
        var clipAsset = CreateClipAsset(SoundWithSurfaces(new AnimationEventSurfaceSoundAsset(surface, Guid.Parse(soundAssetId))));

        var exception = Assert.Throws<InvalidOperationException>(() => AnimationAssetDataConverter.CreateAnimationClip(clipAsset, CreateSkeleton()));

        Assert.Contains("Animation clip 'Walk'", exception.Message);
        Assert.Contains("event 'Footstep'", exception.Message);
        Assert.Contains(expectedMessage, exception.Message);
    }

    [Fact]
    public void Converter_RefusesTwoSurfacesThatDifferOnlyByCase()
    {
        var clipAsset = CreateClipAsset(SoundWithSurfaces(new AnimationEventSurfaceSoundAsset("Wood", WoodId), new AnimationEventSurfaceSoundAsset("wood", GrassId)));

        var exception = Assert.Throws<InvalidOperationException>(() => AnimationAssetDataConverter.CreateAnimationClip(clipAsset, CreateSkeleton()));

        Assert.Contains("Animation clip 'Walk'", exception.Message);
        Assert.Contains("event 'Footstep'", exception.Message);
        Assert.Contains("'sound.surfaces'", exception.Message);
        Assert.Contains("'wood'", exception.Message);
    }

    [Fact]
    public void Retarget_KeepsTheSurfaces()
    {
        var source = CreateSkeleton();
        var target = new SkeletonDefinition(new[]
        {
            new SkeletonJointDefinition("Pelvis", -1, BoneTransform.Identity, Matrix.Identity, 0),
            new SkeletonJointDefinition("Foot_L", 0, BoneTransform.Identity, Matrix.Identity, 1),
        });
        var profile = new RetargetProfile(
            source,
            target,
            new[]
            {
                new RetargetJointMapping(source, target, "Root", 0, "Pelvis", 0, 1f),
                new RetargetJointMapping(source, target, "LeftFoot", 1, "Foot_L", 1, 1f),
            });
        var clip = AnimationAssetDataConverter.CreateAnimationClip(CreateClipAsset(SoundWithSurfaces(new AnimationEventSurfaceSoundAsset("wood", WoodId))), source);

        var retargeted = RetargetProcessor.RetargetClip(clip, profile);

        Assert.Same(clip.EventTrack!.GetKeyframe(0).Sound!.Surfaces, retargeted.EventTrack!.GetKeyframe(0).Sound!.Surfaces);
    }

    private static SkeletonDefinition CreateSkeleton()
    {
        return new SkeletonDefinition(new[]
        {
            new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
            new SkeletonJointDefinition("LeftFoot", 0, new BoneTransform(new Vector3(0.2f, 0f, 0f), Quaternion.Identity, Vector3.One), Matrix.Identity, 1),
        });
    }

    private static AnimationClipAsset CreateClipAsset(AnimationEventSoundAsset sound)
    {
        var clipAsset = new AnimationClipAsset
        {
            Name = "Walk",
            DurationSeconds = 1f,
        };
        clipAsset.Events.Add(new AnimationEventAsset(0.25f, "Footstep") { Sound = sound });
        return clipAsset;
    }
}
