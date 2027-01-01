using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.Cutscenes;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The <c>extras.attach_point</c> of a glTF node (ADR-0395): it classifies the joint and changes nothing else. The probe is the
/// attach point rig of <see cref="AttachPointJointTests"/> with one joint more in its skin, "prop", a node beside "root": the
/// palettes are root 1, arm 2, prop 3, and "tip_socket" and "body" have none.
/// <see cref="ProjectEnvironmentCollection"/> keeps the class alone on the process-global <see cref="Logs"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GltfAttachPointMarkTests
{
    internal const string Prop = "prop";

    [Fact]
    public void AMarkedPaletteJoint_IsAnAttachPoint_AndKeepsItsPaletteAndItsName()
    {
        SkeletonDefinition skeleton = Load((Prop, true)).SkeletonDefinition;

        Assert.True(skeleton.TryGetJointIndex(Prop, out int index));
        SkeletonJointDefinition prop = skeleton.GetJoint(index);
        Assert.Equal(3, prop.SkinPaletteIndex);
        Assert.True(prop.IsDeclaredAttachPoint);
        Assert.True(prop.IsAttachPoint);
        Assert.False(prop.IsSkeletonBone);

        Assert.Equal(["root", "arm"], skeleton.Joints.Where(joint => joint.IsSkeletonBone).Select(joint => joint.Name));
        Assert.Equal([Prop], skeleton.Joints.Where(joint => joint.IsDeclaredAttachPoint).Select(joint => joint.Name));
    }

    [Fact]
    public void TheMark_ChangesNeitherTheSkinNorTheAnimation()
    {
        RiggedModel plain = Load();
        RiggedModel marked = Load((Prop, true), ("arm", true));
        Assert.Equal(plain.FlatListToBoneNodes.Select(node => node.Name), marked.FlatListToBoneNodes.Select(node => node.Name));

        var plainRuntime = new SkinnedMeshAnimationRuntime(plain);
        var markedRuntime = new SkinnedMeshAnimationRuntime(marked);
        Assert.Equal(plainRuntime.SkinningPalette, markedRuntime.SkinningPalette);
        var bind = plainRuntime.SkinningPalette.ToArray();

        Assert.True(plainRuntime.PlayAnimation("Swing", false));
        Assert.True(markedRuntime.PlayAnimation("Swing", false));
        plainRuntime.Update(0.5f);
        markedRuntime.Update(0.5f);
        Assert.NotEqual(bind, plainRuntime.SkinningPalette);
        Assert.Equal(plainRuntime.SkinningPalette, markedRuntime.SkinningPalette);
    }

    [Theory]
    [InlineData("\"yes\"")]
    [InlineData("1")]
    [InlineData("null")]
    [InlineData("{ \"value\": true }")]
    public void AValueThatIsNotABoolean_RefusesTheModel_NamingTheFileAndTheNode(string value)
    {
        string path = CreateProbe((Prop, JToken.Parse(value)));
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.Null(new GltfRiggedModelReader().LoadAsset(path));
        }
        finally
        {
            Logs.RemoveLogger(logger);
            AttachPointJointTests.DeleteProbeDirectory(path);
        }

        string error = Assert.Single(logger.Errors);
        Assert.Contains(Path.GetFileName(path), error);
        Assert.Contains($"node '{Prop}'", error);
        Assert.Contains("extras.attach_point", error);
    }

    [Fact]
    public void False_DeclaresNothing_InTheSkinAndOutOfIt()
    {
        SkeletonDefinition skeleton = Load((Prop, false), ("tip_socket", false)).SkeletonDefinition;

        Assert.Equal(Load().SkeletonDefinition.Joints, skeleton.Joints);
        Assert.True(skeleton.TryGetJointIndex(Prop, out int prop));
        Assert.True(skeleton.GetJoint(prop).IsSkeletonBone);
        Assert.True(skeleton.TryGetJointIndex("tip_socket", out int socket));
        Assert.True(skeleton.GetJoint(socket).IsAttachPoint);
        Assert.False(skeleton.GetJoint(socket).IsDeclaredAttachPoint);
    }

    /// <summary>Files of the repository, none with the key: every joint is a bone exactly when it has a palette index.</summary>
    [Theory]
    [InlineData("CasaEngine.Demos/Content/SkinnedMesh/Soldier.glb", 49)]
    [InlineData("Projects/SkinnedAnimationSample/Models/AttachPoints/attach-point-rig.gltf", 2)]
    public void AFileWithoutTheKey_KeepsTheRuleOfThePalette(string file, int boneCount)
    {
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(Path.Combine(CasaEngine.Tests.Scene.LegacyCameraEntityDataTests.FindRepositoryRoot(), file));
        Assert.NotNull(model);

        Assert.Equal(boneCount, model.SkeletonDefinition.Joints.Count(joint => joint.IsSkeletonBone));
        for (int index = 0; index < model.SkeletonDefinition.Count; index++)
        {
            SkeletonJointDefinition joint = model.SkeletonDefinition.GetJoint(index);
            RiggedModel.RiggedModelNode node = model.FlatListToAllNodes[index];
            Assert.False(joint.IsDeclaredAttachPoint);
            Assert.Equal(joint.SkinPaletteIndex >= 0, joint.IsSkeletonBone);

            // The five fields of before, as the constructor without the mark gives them.
            Assert.Equal(new SkeletonJointDefinition(node.Name, node.Parent?.SkeletonJointIndex ?? -1, BoneTransform.FromMatrix(node.BindLocalTransformMg),
                joint.InverseBindMatrix, node.IsThisARealBone ? node.BoneShaderFinalTransformIndex : -1), joint);
        }
    }

    private static RiggedModel Load(params (string Node, JToken Mark)[] marks)
    {
        string path = CreateProbe(marks);
        try
        {
            RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
            Assert.NotNull(model);
            return model;
        }
        finally
        {
            AttachPointJointTests.DeleteProbeDirectory(path);
        }
    }

    /// <summary>Writes the probe with these <c>extras.attach_point</c>; delete it with <see cref="AttachPointJointTests.DeleteProbeDirectory"/>.</summary>
    internal static string CreateProbe(params (string Node, JToken Mark)[] marks)
    {
        string path = AttachPointJointTests.CreateAttachPointGltfProbe();
        JObject gltf = JObject.Parse(File.ReadAllText(path));
        var nodes = (JArray)gltf["nodes"]!;
        nodes.Add(new JObject { ["name"] = Prop, ["translation"] = new JArray(0.0, 0.0, 1.0) });
        gltf["scenes"]![0]!["nodes"] = new JArray(0, 4, 3);
        var skin = (JObject)gltf["skins"]![0]!;
        skin["joints"] = new JArray(0, 1, 4);

        // The accessor holds two matrices for three joints: without it the inverse binds are identities.
        skin.Remove("inverseBindMatrices");
        foreach ((string name, JToken mark) in marks)
        {
            nodes.Single(node => (string)node["name"]! == name)["extras"] = new JObject { ["attach_point"] = mark };
        }

        File.WriteAllText(path, gltf.ToString());
        return path;
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Errors { get; } = [];

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg)
        {
        }

        public void WriteError(string msg) => Errors.Add(msg);
    }
}
