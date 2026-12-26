using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The exact text of the animation documents: skeleton, clip, skinned model and their events.</summary>
public sealed class AnimationJsonWriterTests
{
    private static readonly Guid SomeId = new("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void ASkeleton_IsWrittenAsTheReferenceText()
    {
        var skeleton = new SkeletonAsset { Name = "rig" };
        skeleton.Joints.Add(new SkeletonJointAsset
        {
            Name = "root",
            LocalBindTransform = new BoneTransform(new Vector3(1, 2, 3), new Quaternion(0.1f, 0.2f, 0.3f, 0.4f), new Vector3(2, 2, 2)),
            InverseBindMatrix = new Matrix(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16),
        });
        skeleton.Joints.Add(new SkeletonJointAsset { Name = "hand", ParentIndex = 0, SkinPaletteIndex = 1, IsDeclaredAttachPoint = true });

        var node = new JObject();
        SkeletonAssetJsonWriter.Save(skeleton, node);

        AssertWrittenAs("skeleton.json", node.ToString().Replace(skeleton.Id.ToString(), "<id>"));
    }

    [Fact]
    public void AClip_IsWrittenAsTheReferenceText()
    {
        var clip = new AnimationClipAsset { Name = "walk", SkeletonAssetId = SomeId, DurationSeconds = 1.5f, LoopPeriodSeconds = 1.25f };
        var stepped = new AnimationJointTrackAsset
        {
            JointName = "root",
            TranslationInterpolation = AnimationInterpolationMode.Step,
            RotationInterpolation = AnimationInterpolationMode.Step,
            ScaleInterpolation = AnimationInterpolationMode.Step,
        };
        stepped.TranslationKeyframes.Add(new Vector3AnimationKeyframeAsset(0.5f, new Vector3(1, 2, 3)));
        stepped.RotationKeyframes.Add(new QuaternionAnimationKeyframeAsset(0.5f, new Quaternion(0.1f, 0.2f, 0.3f, 0.4f)));
        stepped.ScaleKeyframes.Add(new Vector3AnimationKeyframeAsset(0.5f, new Vector3(2, 2, 2)));
        clip.JointTracks.Add(stepped);
        clip.JointTracks.Add(new AnimationJointTrackAsset { JointName = "linear" });
        clip.Events.AddRange(Events());

        var node = new JObject();
        AnimationClipAssetJsonWriter.Save(clip, node);
        var empty = new JObject();
        var bare = new AnimationClipAsset { Name = "bare" };
        AnimationClipAssetJsonWriter.Save(bare, empty);

        AssertWrittenAs("animation-clip.json", new JArray(node, empty).ToString()
            .Replace(clip.Id.ToString(), "<id>").Replace(bare.Id.ToString(), "<bare id>"));
    }

    [Fact]
    public void ASkinnedModel_IsWrittenAsTheReferenceText()
    {
        var model = new SkinnedMeshAsset { Name = "hero", SkeletonAssetId = SomeId, GeometryAssetId = SomeId, DefaultAnimationClipAssetId = SomeId };
        model.AnimationClipAssetIds.Add(SomeId);
        var clipEvents = new SkinnedMeshClipEventsAsset("walk");
        clipEvents.Events.AddRange(Events());
        model.AnimationEvents.Add(clipEvents);

        var node = new JObject();
        SkinnedMeshAssetJsonWriter.Save(model, node);
        var empty = new JObject();
        var bare = new SkinnedMeshAsset { Name = "bare" };
        SkinnedMeshAssetJsonWriter.Save(bare, empty);

        AssertWrittenAs("skinned-mesh.json", new JArray(node, empty).ToString()
            .Replace(model.Id.ToString(), "<id>").Replace(bare.Id.ToString(), "<bare id>"));
    }

    private static AnimationEventAsset[] Events() =>
    [
        new AnimationEventAsset(0.25f, "full", SomeId, "arm") { Sound = new AnimationEventSoundAsset(SomeId, 0.5f, "hand", true, "steps") },
        new AnimationEventAsset(0.5f, "bare sound") { Sound = new AnimationEventSoundAsset(SomeId) },
        new AnimationEventAsset(0.75f, "bare"),
    ];

    private static void AssertWrittenAs(string fixture, string actual)
    {
        string expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", fixture));
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));
    }
}
