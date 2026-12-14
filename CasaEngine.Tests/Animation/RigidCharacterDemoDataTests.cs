using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The content of the rigid-part character demo (<c>CasaEngine.Demos/Content/SkinnedMesh/rigid_character.gltf</c>): what
/// the demo relies on is true of the file, read by the engine's own reader. The demo itself needs a window and is not run here.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class RigidCharacterDemoDataTests
{
    private static readonly string[] BoneNames = { "Hips", "Torso", "Head", "ArmL", "ArmR", "LegL", "LegR" };

    [Fact]
    public void TheModelAssetAndItsGltfFile_AreCataloguedAndCopiedWithTheDemoContent()
    {
        string content = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content");
        var catalog = JObject.Parse(File.ReadAllText(Path.Combine(content, "AssetInfos.json")))["asset_infos"]!;
        var model = JObject.Parse(File.ReadAllText(Path.Combine(content, "SkinnedMesh", "rigid_character.model")));

        string FileOf(string id) => (string)catalog.Single(entry => (string)entry["id"]! == id)["file_name"]!;

        Assert.Equal("SkinnedMesh\\rigid_character.model", FileOf((string)model["id"]!));
        Assert.Equal("SkinnedMesh\\rigid_character.gltf", FileOf((string)model["rigged_model_asset_id"]!));
        Assert.True(File.Exists(Path.Combine(content, "SkinnedMesh", "rigid_character.gltf")));

        string mgcb = File.ReadAllText(Path.Combine(content, "Content.mgcb"));
        Assert.Contains("/copy:SkinnedMesh/rigid_character.gltf", mgcb);
        Assert.Contains("/copy:SkinnedMesh/rigid_character.model", mgcb);
    }

    [Fact]
    public void TheCharacter_IsSevenUntexturedBoxes_EachOnOneBoneWithItsOwnVertexColour()
    {
        RiggedModel model = Load();

        var mesh = Assert.Single(model.Meshes);
        Assert.Null(mesh.Texture);
        Assert.True(mesh.HasVertexColors);
        Assert.Equal(7 * 24, mesh.Vertices.Length);

        var paletteIndices = new HashSet<int>();
        var coloursByBone = new Dictionary<int, HashSet<Vector4>>();
        foreach (var vertex in mesh.Vertices)
        {
            Assert.Equal(new Vector4(1f, 0f, 0f, 0f), vertex.BlendWeights);
            Assert.Equal(1f, vertex.Color.W);
            paletteIndices.Add((int)vertex.BlendIndices.X);
            if (!coloursByBone.TryGetValue((int)vertex.BlendIndices.X, out var colours))
            {
                colours = new HashSet<Vector4>();
                coloursByBone[(int)vertex.BlendIndices.X] = colours;
            }

            colours.Add(vertex.Color);
        }

        Assert.Equal(BoneNames.Length, paletteIndices.Count);
        foreach (string boneName in BoneNames)
        {
            int paletteIndex = model.FlatListToBoneNodes.Single(bone => bone.Name == boneName).BoneShaderFinalTransformIndex;
            Assert.Contains(paletteIndex, paletteIndices);
            // Each box has a light and a dark colour (its upper and lower vertices): they are vertex colours, not one constant.
            Assert.Equal(2, coloursByBone[paletteIndex].Count);
        }
    }

    [Fact]
    public void TheAnimations_AreSwayLinearAndLoopingThenPosesByStep()
    {
        RiggedModel model = Load();

        Assert.Equal(2, model.AnimationClips.Count);
        AnimationClip sway = model.AnimationClips[0];
        AnimationClip poses = model.AnimationClips[1];
        Assert.Equal("Sway", sway.Name);
        Assert.Equal("Poses", poses.Name);
        Assert.Equal(1f, sway.DurationSeconds);
        Assert.Equal(1f, sway.LoopPeriodSeconds);
        Assert.Equal(2f, poses.DurationSeconds);

        // The channels the file animates, each with its five keys. The other channels of a joint hold the rest pose.
        foreach (string bone in new[] { "LegL", "LegR", "ArmL", "ArmR" })
        {
            var rotation = Track(model, sway, bone).RotationTrack;
            Assert.Equal(AnimationInterpolationMode.Linear, rotation.InterpolationMode);
            Assert.Equal(5, rotation.Keyframes.Count);
        }

        var swayHips = Track(model, sway, "Hips").TranslationTrack;
        Assert.Equal(AnimationInterpolationMode.Linear, swayHips.InterpolationMode);
        Assert.Equal(5, swayHips.Keyframes.Count);

        foreach (string bone in new[] { "Head", "ArmL", "ArmR" })
        {
            var rotation = Track(model, poses, bone).RotationTrack;
            Assert.Equal(AnimationInterpolationMode.Step, rotation.InterpolationMode);
            Assert.Equal(5, rotation.Keyframes.Count);
        }

        var posesHips = Track(model, poses, "Hips").TranslationTrack;
        Assert.Equal(AnimationInterpolationMode.Step, posesHips.InterpolationMode);
        Assert.Equal(5, posesHips.Keyframes.Count);
    }

    [Fact]
    public void TheLoopSignalsOncePerSecond_AndTheStepAnimationFinishesOnceAtTwoSeconds()
    {
        RiggedModel model = Load();
        var controller = new AnimationController(model.SkeletonDefinition!);
        var loops = 0;
        var finished = 0;
        controller.AnimationLooped += _ => loops++;
        controller.AnimationFinished += _ => finished++;

        controller.Play(model.AnimationClips[0], loop: true);
        for (var frame = 0; frame < 320; frame++)
        {
            controller.Update(1f / 60f);
        }

        Assert.Equal(5, loops);
        Assert.Equal(0, finished);

        controller.Play(model.AnimationClips[1], loop: false);
        for (var frame = 0; frame < 110; frame++)
        {
            controller.Update(1f / 60f);
        }

        Assert.Equal(0, finished);

        for (var frame = 0; frame < 20; frame++)
        {
            controller.Update(1f / 60f);
        }

        Assert.Equal(1, finished);
    }

    private static JointAnimationTrack Track(RiggedModel model, AnimationClip clip, string boneName)
    {
        Assert.True(model.SkeletonDefinition!.TryGetJointIndex(boneName, out int jointIndex));
        Assert.True(clip.TryGetJointTrack(jointIndex, out JointAnimationTrack track));
        return track;
    }

    private static RiggedModel Load()
    {
        string path = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "rigid_character.gltf");
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
        Assert.NotNull(model);
        return model;
    }
}
