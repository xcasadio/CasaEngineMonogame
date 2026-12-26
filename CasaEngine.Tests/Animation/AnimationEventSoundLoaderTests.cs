using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Audio;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>A <c>.skeletonAnim</c> holds the <c>.sound</c> assets its events cite, and gives them back with itself (ADR-0444).</summary>
public sealed class AnimationEventSoundLoaderTests : IDisposable
{
    private static readonly Guid SkeletonId = new("a0000000-0000-0000-0000-000000000001");
    private static readonly Guid ClipId = new("a0000000-0000-0000-0000-000000000002");
    private static readonly Guid SoundId = new("a0000000-0000-0000-0000-000000000003");
    private static readonly Guid MissingSoundId = new("a0000000-0000-0000-0000-000000000004");

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
    private readonly SoundAsset _sound = new() { Name = "step" };

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void AClip_HoldsTheSoundOfItsEvents_AndGivesItBackWithItself()
    {
        var manager = CreateManager(new AnimationEventSoundAsset(SoundId, BoneName: "Foot"));

        var clipHold = manager.Acquire<AnimationClip>(ClipId);
        var sound = clipHold.Asset.EventTrack!.GetKeyframe(0).Sound!;
        Assert.Same(_sound, sound.SoundAsset);
        Assert.Equal(1, sound.JointIndex);

        // Held by the clip: nothing is pending.
        Assert.Equal(0, manager.CollectUnreferenced());

        clipHold.Dispose();
        var freedCount = manager.CollectUnreferenced();
        freedCount += manager.CollectUnreferenced();

        // The clip, then the skeleton and the sound it held.
        Assert.Equal(3, freedCount);
    }

    [Fact]
    public void ASoundThatCannotBeLoaded_LeavesTheEventWithoutSoundAsset()
    {
        var manager = CreateManager(new AnimationEventSoundAsset(MissingSoundId));

        using var clipHold = manager.Acquire<AnimationClip>(ClipId);
        var keyframe = clipHold.Asset.EventTrack!.GetKeyframe(0);

        Assert.Equal("Footstep", keyframe.EventName);
        Assert.Equal(MissingSoundId, keyframe.Sound!.SoundAssetId);
        Assert.Null(keyframe.Sound.SoundAsset);
    }

    [Fact]
    public void AClipRefusedForAnUnknownBone_GivesTheSoundBack()
    {
        var manager = CreateManager(new AnimationEventSoundAsset(SoundId, BoneName: "Tail"));

        Assert.Throws<InvalidOperationException>(() => manager.Acquire<AnimationClip>(ClipId));

        var freedCount = manager.CollectUnreferenced();
        freedCount += manager.CollectUnreferenced();
        // The skeleton and the sound acquired for the refused clip.
        Assert.Equal(2, freedCount);
    }

    private AssetContentManager CreateManager(AnimationEventSoundAsset eventSound)
    {
        Directory.CreateDirectory(_directory);
        var clipAsset = new AnimationClipAsset { Name = "Walk", SkeletonAssetId = SkeletonId, DurationSeconds = 1f };
        clipAsset.Events.Add(new AnimationEventAsset(0.25f, "Footstep") { Sound = eventSound });
        var clipDocument = new JObject();
        AnimationClipAssetJsonWriter.Save(clipAsset, clipDocument);
        clipDocument["id"] = ClipId.ToString();
        File.WriteAllText(Path.Combine(_directory, "Walk.skeletonAnim"), clipDocument.ToString());

        var infos = new Dictionary<Guid, AssetInfo>
        {
            [SkeletonId] = new AssetInfo(SkeletonId) { Name = "Skeleton", FileName = "Hero.skeleton" },
            [ClipId] = new AssetInfo(ClipId) { Name = "Walk", FileName = "Walk.skeletonAnim" },
            [SoundId] = new AssetInfo(SoundId) { Name = "step", FileName = "step.sound" },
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
        manager.RegisterAssetLoader(typeof(SkeletonDefinition), new FixedAssetLoader(skeleton));
        manager.RegisterAssetLoader(typeof(SoundAsset), new FixedAssetLoader(_sound));
        manager.RegisterAssetLoader(typeof(AnimationClip), new AnimationClipLoader());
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
