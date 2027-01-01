using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// A <c>.skeletonAnim</c>, and a <c>.model</c> through its <c>animation_events</c>, hold the <c>.sound</c> assets of the
/// <c>surfaces</c> of their events and give them back with themselves, as they do for the default sound (ADR-0545).
/// </summary>
public sealed class AnimationEventSurfaceSoundLoaderTests : IDisposable
{
    private static readonly Guid SkeletonId = new("c0000000-0000-0000-0000-000000000001");
    private static readonly Guid ClipId = new("c0000000-0000-0000-0000-000000000002");
    private static readonly Guid DefaultSoundId = new("c0000000-0000-0000-0000-000000000003");
    private static readonly Guid WoodSoundId = new("c0000000-0000-0000-0000-000000000004");
    private static readonly Guid MissingSoundId = new("c0000000-0000-0000-0000-000000000005");

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
    private readonly SoundAsset _defaultSound = new() { Name = "step" };
    private readonly SoundAsset _woodSound = new() { Name = "step_wood" };

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void AClip_HoldsTheSoundsOfTheSurfaces_AndGivesThemBackWithItself()
    {
        var manager = CreateManager(Sound(new AnimationEventSurfaceSoundAsset("wood", WoodSoundId)));

        var clipHold = manager.Acquire<AnimationClip>(ClipId);
        var sound = clipHold.Asset.EventTrack!.GetKeyframe(0).Sound!;
        Assert.Same(_defaultSound, sound.SoundAsset);
        Assert.Same(_woodSound, Assert.Single(sound.Surfaces).SoundAsset);
        Assert.Equal(0, manager.CollectUnreferenced());

        clipHold.Dispose();
        var freedCount = manager.CollectUnreferenced();
        freedCount += manager.CollectUnreferenced();

        // The clip, then the skeleton, the default sound and the sound of the surface.
        Assert.Equal(4, freedCount);
    }

    [Fact]
    public void ASurfaceSoundCitedTwice_IsHeldOnce()
    {
        var manager = CreateManager(
            Sound(new AnimationEventSurfaceSoundAsset("wood", WoodSoundId)),
            Sound(new AnimationEventSurfaceSoundAsset("Planks", WoodSoundId)));

        var clipHold = manager.Acquire<AnimationClip>(ClipId);
        Assert.Same(_woodSound, clipHold.Asset.EventTrack!.GetKeyframe(1).Sound!.Surfaces[0].SoundAsset);

        clipHold.Dispose();
        var freedCount = manager.CollectUnreferenced();
        freedCount += manager.CollectUnreferenced();

        Assert.Equal(4, freedCount);
    }

    [Fact]
    public void ASurfaceSoundThatCannotBeLoaded_LeavesItsEntryWithoutSoundAsset_AndTheDefaultLoaded()
    {
        var manager = CreateManager(Sound(new AnimationEventSurfaceSoundAsset("wood", MissingSoundId)));

        using var clipHold = manager.Acquire<AnimationClip>(ClipId);
        var sound = clipHold.Asset.EventTrack!.GetKeyframe(0).Sound!;

        Assert.Same(_defaultSound, sound.SoundAsset);
        var surface = Assert.Single(sound.Surfaces);
        Assert.Equal(MissingSoundId, surface.SoundAssetId);
        Assert.Null(surface.SoundAsset);
    }

    [Fact]
    public void AModel_HoldsTheSoundsOfTheSurfacesOfItsEvents_AndGivesThemBackWhenDisposed()
    {
        var manager = CreateManager();
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Hero",
            ["animation_events"] = JToken.Parse($$"""
                { "Reach": [ { "time_seconds": 0.4, "event_name": "Footstep", "sound": { "sound_asset_id": "{{DefaultSoundId}}", "surfaces": [ { "surface": "wood", "sound_asset_id": "{{WoodSoundId}}" } ] } } ] }
                """),
        });
        skinnedMesh.SetRiggedModel(AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel);
        skinnedMesh.Initialize(manager);

        var reach = skinnedMesh.AnimationClips.Single(clip => clip.Name == "Reach");
        Assert.Same(_woodSound, Assert.Single(reach.EventTrack!.GetKeyframe(0).Sound!.Surfaces).SoundAsset);
        Assert.Equal(0, manager.CollectUnreferenced());

        skinnedMesh.Dispose();

        Assert.Equal(2, manager.CollectUnreferenced());
    }

    [Fact]
    public void AModelWhoseSurfaceSoundCannotBeLoaded_SaysThatOnlyThatSoundIsMissing()
    {
        var manager = CreateManager();
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "SurfaceMessageHero",
            ["animation_events"] = JToken.Parse($$"""
                { "Reach": [ { "time_seconds": 0.4, "event_name": "Footstep", "sound": { "sound_asset_id": "{{DefaultSoundId}}", "surfaces": [ { "surface": "wood", "sound_asset_id": "{{MissingSoundId}}" } ] } } ] }
                """),
        });
        skinnedMesh.SetRiggedModel(AnimationEventSoundPlaybackTests.CreateSkinnedMesh(Array.Empty<AnimationEventKeyframe>()).RiggedModel);
        var logger = new ErrorLogger("[SkinnedMesh] Model 'SurfaceMessageHero'");
        Logs.AddLogger(logger);
        try
        {
            skinnedMesh.Initialize(manager);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            skinnedMesh.Dispose();
        }

        var error = Assert.Single(logger.Errors);
        Assert.Contains($"'{MissingSoundId}'", error);
        Assert.Contains("play nothing where they would play it", error);
        Assert.DoesNotContain("play no sound", error);
    }

    private static AnimationEventSoundAsset Sound(params AnimationEventSurfaceSoundAsset[] surfaces)
        => new(DefaultSoundId, BoneName: "Foot") { Surfaces = surfaces };

    private AssetContentManager CreateManager(params AnimationEventSoundAsset[] eventSounds)
    {
        Directory.CreateDirectory(_directory);
        var clipAsset = new AnimationClipAsset { Name = "Walk", SkeletonAssetId = SkeletonId, DurationSeconds = 1f };
        for (var index = 0; index < eventSounds.Length; index++)
        {
            clipAsset.Events.Add(new AnimationEventAsset(0.25f + (0.5f * index), "Footstep") { Sound = eventSounds[index] });
        }

        var clipDocument = new JObject();
        AnimationClipAssetJsonWriter.Save(clipAsset, clipDocument);
        clipDocument["id"] = ClipId.ToString();
        File.WriteAllText(Path.Combine(_directory, "Walk.skeletonAnim"), clipDocument.ToString());

        var infos = new Dictionary<Guid, AssetInfo>
        {
            [SkeletonId] = new AssetInfo(SkeletonId) { Name = "Skeleton", FileName = "Hero.skeleton" },
            [ClipId] = new AssetInfo(ClipId) { Name = "Walk", FileName = "Walk.skeletonAnim" },
            [DefaultSoundId] = new AssetInfo(DefaultSoundId) { Name = "step", FileName = "step.sound" },
            [WoodSoundId] = new AssetInfo(WoodSoundId) { Name = "step_wood", FileName = "step_wood.sound" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _directory, id => infos.GetValueOrDefault(id)),
        };
        var skeleton = new SkeletonDefinition(new[]
        {
            new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
            new SkeletonJointDefinition("Foot", 0, BoneTransform.Identity, Matrix.Identity, 1),
        });
        manager.RegisterAssetLoader(typeof(SkeletonDefinition), new FixedAssetLoader(_ => skeleton));
        manager.RegisterAssetLoader(
            typeof(SoundAsset),
            new FixedAssetLoader(fileName => Path.GetFileName(fileName) == "step_wood.sound" ? _woodSound : _defaultSound));
        manager.RegisterAssetLoader(typeof(AnimationClip), new AnimationClipLoader());
        return manager;
    }

    /// <summary>Keeps the errors that start with a prefix, so that the errors of other tests are not counted.</summary>
    private sealed class ErrorLogger : ILogger
    {
        private readonly string _prefix;

        public ErrorLogger(string prefix) => _prefix = prefix;

        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }

        public void WriteError(string msg)
        {
            if (msg.StartsWith(_prefix, StringComparison.Ordinal))
            {
                lock (Errors)
                {
                    Errors.Add(msg);
                }
            }
        }
    }

    private sealed class FixedAssetLoader : IAssetLoader
    {
        private readonly Func<string, object> _asset;

        public FixedAssetLoader(Func<string, object> asset) => _asset = asset;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _asset(fileName);

        public bool IsFileSupported(string fileName) => true;
    }
}
