using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The attach point sample of <c>Projects/SkinnedAnimationSample</c> (ADR-0354), written by
/// <c>Tools/generate-attach-points-sample.py</c>: its rig holds the empty node <c>tip_socket</c> under the arm bone and the clip
/// <c>Swing</c>, its catalog entries name files of the sample, and its effect and cutscene cite <c>tip_socket</c> by its name,
/// which the bone rows of the editor list as a point.
/// </summary>
public sealed class AttachPointSampleDataTests
{
    [Fact]
    public void TheRig_HoldsTheSocketAsAPointUnderTheArm_AndItsClipMovesIt()
    {
        var mesh = Rig();
        var joints = new List<PreviewJoint>();
        PreviewJointLookup.Collect(new Entity { Name = "AttachPointRig", RootComponent = mesh }, null, joints);

        // One top-level node in the file: the reader adds no root of its own (no "__GltfRoot__"), so the lists offer only
        // the nodes of the file.
        Assert.Equal(new[] { "arm", "body", "root", "tip_socket" }, joints.Select(joint => joint.Name).Order(StringComparer.Ordinal));
        Assert.Equal("root", Assert.Single(mesh.CurrentModelPose.Skeleton.Joints, joint => joint.ParentIndex < 0).Name);
        Assert.Contains(new PreviewJoint("root", joints.Single(joint => joint.Name == "root").Index, true), joints);
        Assert.Contains(joints, joint => joint is { Name: "arm", IsSkinBone: true });
        PreviewJoint socket = joints.Single(joint => joint.Name == "tip_socket");
        Assert.False(socket.IsSkinBone);
        Assert.Equal("tip_socket (point)", socket.Label);
        SkeletonJointDefinition definition = mesh.CurrentModelPose.Skeleton.Joints[socket.Index];
        Assert.Equal("arm", mesh.CurrentModelPose.Skeleton.Joints[definition.ParentIndex].Name);

        var before = mesh.CurrentModelPose.GetTransform(socket.Index).Translation;
        Assert.True(mesh.PlayAnimation("Swing", true));
        // At 0.5 s the swing passes through 0 degrees, the bind pose: a quarter of the way it is at -17.5 degrees.
        mesh.Update(0.25f);
        var after = mesh.CurrentModelPose.GetTransform(socket.Index).Translation;
        Assert.True(Vector3Distance(before, after) > 0.1f, $"The socket stayed at {before}.");
    }

    [Fact]
    public void TheCatalogEntries_NameFilesOfTheSample_AndTheAssetsCiteEachOther()
    {
        string sample = ProjectPath();
        var entries = ((JArray)JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")))["asset_infos"]!)
            .Cast<JObject>()
            .ToDictionary(entry => Guid.Parse((string)entry["id"]!), entry => (string)entry["file_name"]!);
        string[] files =
        [
            @"Models\AttachPoints\attach-point-rig.gltf", @"Models\AttachPoints\AttachPointRig.model", @"Entities\AttachPointRig.entity",
            @"Audio\attach-point-bip.wav", @"Audio\AttachPointBip.sound", @"Effects\AttachPointSpark.vfx", @"Cutscenes\AttachPoints.cutscene",
        ];
        foreach (string file in files)
        {
            Assert.Contains(file, entries.Values);
            Assert.True(File.Exists(Path.Combine(sample, file.Replace('\\', Path.DirectorySeparatorChar))), file);
        }

        Guid IdOf(string file) => entries.Single(entry => entry.Value == file).Key;
        JObject Read(string file) => JObject.Parse(File.ReadAllText(Path.Combine(sample, file.Replace('\\', Path.DirectorySeparatorChar))));

        // The model takes the clips of its glTF: no separate skeleton (SkinnedMesh.ApplySeparatedAnimationAssets).
        JObject model = Read(files[1]);
        Assert.Equal(IdOf(files[0]), Guid.Parse((string)model["geometry_asset_id"]!));
        Assert.Null(model["skeleton_asset_id"]);
        Assert.Equal(IdOf(files[1]), Guid.Parse((string)Read(files[2])["root_component"]!["skinned_mesh_id"]!));
        Assert.Equal(IdOf(files[3]), Guid.Parse((string)Read(files[4])["audio_file_asset_id"]!));

        JObject effect = Read(files[5]);
        foreach (var reference in new[] { (string)effect["elements"]![0]!["model"]!, (string)effect["elements"]![1]!["particle"]! })
        {
            Assert.True(entries.ContainsKey(Guid.Parse(reference)), reference);
        }

        string cutscene = File.ReadAllText(Path.Combine(sample, "Cutscenes", "AttachPoints.cutscene"));
        Assert.Contains(IdOf(files[5]).ToString(), cutscene);
        Assert.Contains(IdOf(files[4]).ToString(), cutscene);
    }

    [Fact]
    public void TheEffect_AnchorsBothElementsOnTheSocket_AndIsValid()
    {
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(Path.Combine(ProjectPath(), "Effects", "AttachPointSpark.vfx"), out VisualEffectAsset? effect, out string error), error);
        Assert.True(VisualEffectValidator.Validate(effect!).IsValid);
        Assert.Collection(effect!.Elements,
            element => Assert.Equal("tip_socket", Assert.IsType<VisualEffectMeshElement>(element).Anchor!.Bone),
            element => Assert.Equal("tip_socket", Assert.IsType<VisualEffectParticlesElement>(element).Anchor!.Bone));
        Assert.All(effect.Elements, element => Assert.True(((element as VisualEffectMeshElement)?.Anchor ?? ((VisualEffectParticlesElement)element).Anchor)!.InheritBoneRotation));
    }

    [Fact]
    public void TheCutscene_IsValid_AndItsBoneRowsListTheSocketOfTheBoundRig()
    {
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(Path.Combine(ProjectPath(), "Cutscenes", "AttachPoints.cutscene"), out var session));
        CutsceneAsset asset = session!.Asset;
        Assert.True(asset.Validate().IsValid);
        Assert.Equal(["target"], asset.Roles);

        var world = new World();
        var rig = new Entity { Name = "AttachPointRig", RootComponent = Rig() };
        world.Entities.Add(rig);
        var binding = CutscenePreviewBinding.None with { IsBound = true, Roles = new Dictionary<string, Entity>(StringComparer.Ordinal) { ["target"] = rig } };

        var cited = new List<string>();
        foreach (CutsceneActionData action in Walk(asset.RootAction!))
        {
            foreach (var property in CutsceneActionPropertyEditor.GetProperties(action))
            {
                if (property.Semantic != CutsceneActionPropertySemantic.Joint || property.GetText(action).Length == 0)
                {
                    continue;
                }

                var joints = new List<PreviewJoint>();
                CutsceneJointChoices.Collect(world, binding, action, property, joints);
                Assert.Contains(joints, joint => joint.Label == "tip_socket (point)");
                Assert.True(CutsceneJointChoices.TryFindCited(world, binding, action, property, out var mesh, out _));
                Assert.Same(rig.RootComponent, mesh);
                cited.Add($"{action.Type}.{property.Key}");
            }
        }

        Assert.Equal(["CameraShot.focus.bone", "PlayEffect.bone", "PlaySound.bone"], cited.Order());
    }

    private static IEnumerable<CutsceneActionData> Walk(CutsceneActionData action)
    {
        yield return action;
        IEnumerable<CutsceneActionData> children = action switch
        {
            SequenceCutsceneActionData sequence => sequence.Actions,
            ParallelCutsceneActionData parallel => parallel.Actions,
            _ => [],
        };
        foreach (CutsceneActionData child in children)
        {
            foreach (CutsceneActionData descendant in Walk(child))
            {
                yield return descendant;
            }
        }
    }

    private static SkinnedMeshComponent Rig()
    {
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(Path.Combine(ProjectPath(), "Models", "AttachPoints", "attach-point-rig.gltf"));
        Assert.NotNull(model);
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(model);
        return new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
    }

    private static float Vector3Distance(Microsoft.Xna.Framework.Vector3 a, Microsoft.Xna.Framework.Vector3 b) => Microsoft.Xna.Framework.Vector3.Distance(a, b);

    private static string ProjectPath() => Path.Combine(LegacyCameraEntityDataTests.FindRepositoryRoot(), "Projects", "SkinnedAnimationSample");
}
