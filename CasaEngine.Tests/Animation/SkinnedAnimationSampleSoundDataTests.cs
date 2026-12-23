using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Rendering.Models;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The footsteps of <c>Projects/SkinnedAnimationSample</c> (ADR-0408, ADR-0409): the events of <c>Soldier_Walk</c> and the
/// <c>animation_events</c> of <c>Soldier_GltfClips.model</c> load through the engine loaders, each on a foot of the soldier,
/// with the <c>.sound</c> of the sample and its two audio files.
/// </summary>
public sealed class SkinnedAnimationSampleSoundDataTests
{
    private static readonly Guid WalkClipId = Guid.Parse("55fed703-904e-4056-9563-76647a95f926");
    private static readonly Guid FootstepSoundId = Guid.Parse("c3f1a7e2-5b14-4d6a-9e21-7f0a4b8c1d03");
    private static readonly Guid GltfClipsModelId = Guid.Parse("c3f1a7e2-5b14-4d6a-9e21-7f0a4b8c1d04");

    [Fact]
    public void TheWalkClip_PlaysTheFootstepOnEachFoot()
    {
        var manager = CreateManager();

        using var clipHold = manager.Acquire<AnimationClip>(WalkClipId);
        var keyframes = clipHold.Asset.EventTrack!.Keyframes;

        Assert.Equal(new[] { "FootstepLeft", "FootstepRight" }, keyframes.Select(keyframe => keyframe.EventName));
        AssertFootstep(keyframes[0], "mixamorig:LeftFoot");
        AssertFootstep(keyframes[1], "mixamorig:RightFoot");
    }

    [Fact]
    public void TheFootstepSound_HasTwoAudioFilesAndAPitchRange()
    {
        var manager = CreateManager();

        using var soundHold = manager.Acquire<SoundAsset>(FootstepSoundId);
        var sound = soundHold.Asset;

        Assert.Single(sound.VariationAudioFileAssetIds);
        Assert.True(sound.VariationPitchMin < 0f && sound.VariationPitchMax > 0f);
        Assert.True(File.Exists(Path.Combine(ProjectPath(), "Audio", "footstep_a.wav")));
        Assert.True(File.Exists(Path.Combine(ProjectPath(), "Audio", "footstep_b.wav")));
    }

    [Fact]
    public void TheModelOfTheGltfClips_AddsTheFootstepsToItsWalkClip()
    {
        var manager = CreateManager();

        var skinnedMesh = manager.LoadCopy<SkinnedMesh>(GltfClipsModelId);
        skinnedMesh.Initialize(manager);

        var walk = skinnedMesh.RiggedModel.AnimationClips.Single(clip => clip.Name == "Walk");
        var keyframes = walk.EventTrack!.Keyframes;
        Assert.Equal(new[] { "FootstepLeft", "FootstepRight" }, keyframes.Select(keyframe => keyframe.EventName));
        AssertFootstep(keyframes[0], "mixamorig:LeftFoot");
        AssertFootstep(keyframes[1], "mixamorig:RightFoot");
        skinnedMesh.Dispose();
    }

    private static void AssertFootstep(AnimationEventKeyframe keyframe, string bone)
    {
        Assert.NotNull(keyframe.Sound);
        Assert.Equal(bone, keyframe.Sound!.BoneName);
        Assert.True(keyframe.Sound.JointIndex >= 0);
        Assert.Equal("feet", keyframe.Sound.Group);
        Assert.NotNull(keyframe.Sound.SoundAsset);
        Assert.Equal(FootstepSoundId, keyframe.Sound.SoundAssetId);
    }

    private static AssetContentManager CreateManager()
    {
        var infos = new Dictionary<Guid, AssetInfo>();
        var catalog = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "AssetInfos.json")));
        foreach (var entry in catalog["asset_infos"]!)
        {
            var id = Guid.Parse((string)entry["id"]!);
            infos[id] = new AssetInfo(id)
            {
                Name = (string)entry["name"],
                FileName = ((string)entry["file_name"]!).Replace('\\', Path.DirectorySeparatorChar),
                AssetType = (string)entry["asset_type"],
            };
        }

        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, ProjectPath(), id => infos.GetValueOrDefault(id)),
        };
        manager.RegisterAssetLoader(typeof(SkeletonDefinition), new SkeletonDefinitionLoader());
        manager.RegisterAssetLoader(typeof(AnimationClip), new AnimationClipLoader());
        manager.RegisterAssetLoader(typeof(SoundAsset), new SoundAssetLoader());
        manager.RegisterAssetLoader(typeof(SkinnedMesh), new AssetLoader<SkinnedMesh>());
        manager.RegisterAssetLoader(typeof(RiggedModel), new GltfOnlyLoader());
        return manager;
    }

    /// <summary>Reads the glTF on the CPU only, as <see cref="SoldierGlbRegressionTests"/> does: no graphics device.</summary>
    private sealed class GltfOnlyLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
            => new GltfRiggedModelReader().LoadAsset(fileName);

        public bool IsFileSupported(string fileName) => true;
    }

    private static string ProjectPath() => Path.Combine(FindRepositoryRoot(), "Projects", "SkinnedAnimationSample");

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }
}
