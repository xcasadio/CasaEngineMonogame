using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The skin walk sample of <c>Projects/SkinnedAnimationSample</c> (ADR-0395), written by <c>Tools/generate-skin-walk-sample.py</c>:
/// a rig whose skin holds a column of three bones and the declared attach point <c>prop</c>, and an effect that walks over the
/// skin. The bones it draws are pinned by <c>VisualEffectRuntimeTests.SkinWalkSample_NeverDrawsTheDeclaredAttachPoint</c>.
/// </summary>
public sealed class SkinWalkSampleDataTests
{
    [Fact]
    public void TheRig_HoldsThePropInItsSkin_AsADeclaredAttachPoint()
    {
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(Path.Combine(ProjectPath(), "Models", "SkinWalk", "skin-walk-rig.gltf"));
        Assert.NotNull(model);
        SkeletonDefinition skeleton = model.SkeletonDefinition;

        // The palettes follow the order of the skin, after the palette 0 the reader reserves.
        Assert.Equal(
            [("lower", 1, true), ("middle", 2, true), ("upper", 3, true), ("prop", 4, false)],
            skeleton.Joints.Where(joint => joint.SkinPaletteIndex >= 0).OrderBy(joint => joint.SkinPaletteIndex).Select(joint => (joint.Name, joint.SkinPaletteIndex, joint.IsSkeletonBone)));
        Assert.Equal("prop", Assert.Single(skeleton.Joints, joint => joint.IsDeclaredAttachPoint).Name);
        Assert.Equal("rig", Assert.Single(skeleton.Joints, joint => joint.ParentIndex < 0).Name);

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(model);
        var joints = new List<PreviewJoint>();
        PreviewJointLookup.Collect(new Entity { Name = "SkinWalkRig", RootComponent = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh } }, null, joints);
        Assert.Equal(["body (point)", "lower", "middle", "prop (point)", "rig (point)", "upper"], joints.Select(joint => joint.Label).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheEffect_WalksOverTheSkin_WithThreeSparks_AndIsValid()
    {
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(Path.Combine(ProjectPath(), "Effects", "SkinWalkSparks.vfx"), out VisualEffectAsset? effect, out string error), error);
        Assert.True(VisualEffectValidator.Validate(effect!).IsValid);

        VisualEffectBoneWalk walk = Assert.Single(effect!.BoneWalks);
        Assert.Equal((VisualEffectBoneWalkLaw.Uniform, "$actor"), (walk.Law, walk.Target));
        Assert.Null(walk.Bones);
        Assert.Equal([0.0, 0.4, 0.8], effect.Elements.Select(element => element.StartSeconds));
        Assert.All(effect.Elements, element => Assert.Equal(walk.Name, Assert.IsType<VisualEffectParticlesElement>(element).Anchor!.BoneWalk));
    }

    [Fact]
    public void TheCatalogEntries_NameFilesOfTheSample_AndTheAssetsCiteEachOther()
    {
        string sample = ProjectPath();
        var entries = ((JArray)JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")))["asset_infos"]!)
            .Cast<JObject>()
            .ToDictionary(entry => Guid.Parse((string)entry["id"]!), entry => (string)entry["file_name"]!);
        string[] files = [@"Models\SkinWalk\skin-walk-rig.gltf", @"Models\SkinWalk\SkinWalkRig.model", @"Entities\SkinWalkRig.entity", @"Effects\SkinWalkSparks.vfx"];
        Guid IdOf(string file) => entries.Single(entry => entry.Value == file).Key;
        JObject Read(string file) => JObject.Parse(File.ReadAllText(Path.Combine(sample, file.Replace('\\', Path.DirectorySeparatorChar))));

        Assert.Equal(IdOf(files[0]), Guid.Parse((string)Read(files[1])["geometry_asset_id"]!));
        Assert.Null(Read(files[1])["skeleton_asset_id"]);
        Assert.Equal(IdOf(files[1]), Guid.Parse((string)Read(files[2])["root_component"]!["skinned_mesh_id"]!));
        JObject effect = Read(files[3]);
        Assert.Equal(IdOf(files[3]), Guid.Parse((string)effect["id"]!));
        Assert.All(effect["elements"]!, element => Assert.True(entries.ContainsKey(Guid.Parse((string)element["particle"]!))));
    }

    private static string ProjectPath() => Path.Combine(LegacyCameraEntityDataTests.FindRepositoryRoot(), "Projects", "SkinnedAnimationSample");
}
