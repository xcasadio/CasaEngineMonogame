using CasaEngine.EditorServices.Animations;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.Cutscenes;
using CasaEngine.Tests.Scene;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The <c>attach_point</c> of a <c>.skeleton</c> joint (ADR-0395): kept by the import, absent from a file that declares nothing,
/// and refused when it disagrees with the model the skeleton is put on. The probe is the one of <see cref="GltfAttachPointMarkTests"/>.
/// <see cref="ProjectEnvironmentCollection"/> keeps the class alone on the process-global <see cref="Logs"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SkeletonAttachPointMarkTests
{
    private const string Prop = GltfAttachPointMarkTests.Prop;

    [Fact]
    public void TheImportedSkeleton_KeepsTheMark_AndReadsItBack()
    {
        SkeletonDefinition skeleton = Load(marked: true).SkeletonDefinition;

        JObject document = Save(skeleton);

        JObject[] declared = document["joints"]!.Cast<JObject>().Where(joint => joint.ContainsKey("attach_point")).ToArray();
        Assert.Equal(Prop, (string)Assert.Single(declared)["name"]!);
        Assert.Equal(JTokenType.Boolean, declared[0]["attach_point"]!.Type);
        Assert.True((bool)declared[0]["attach_point"]!);
        Assert.Equal(skeleton.Joints, Read(document).Joints);
    }

    /// <summary>The <c>.skeleton</c> of the sample was written before the key existed: it is written back with the same text.</summary>
    [Fact]
    public void ASkeletonWithoutAMark_KeepsItsBytes()
    {
        string file = Path.Combine(LegacyCameraEntityDataTests.FindRepositoryRoot(), "Projects", "SkinnedAnimationSample", "Models", "Soldier.skeleton");
        string before = File.ReadAllText(file);
        JObject source = JObject.Parse(before);
        var asset = new SkeletonAsset();
        asset.Load(source);

        // The envelope keys of the file stay in their place: only what the serializer of the joints writes is replaced.
        var written = (JObject)source.DeepClone();
        SkeletonAssetJsonWriter.Save(asset, written);

        Assert.DoesNotContain("attach_point", before);
        Assert.Equal(before.ReplaceLineEndings("\n").TrimEnd(), written.ToString(Formatting.Indented).ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("\"yes\"")]
    [InlineData("1")]
    [InlineData("null")]
    public void AValueThatIsNotABoolean_IsRefused_NamingTheAssetAndTheJoint(string value)
    {
        JObject document = Save(Load(marked: false).SkeletonDefinition);
        document["name"] = "HeroSkeleton";
        document["joints"]!.Single(joint => (string)joint["name"]! == Prop)["attach_point"] = JToken.Parse(value);

        var exception = Assert.Throws<InvalidDataException>(() => new SkeletonAsset().Load(document));

        Assert.Contains("'HeroSkeleton'", exception.Message);
        Assert.Contains($"joint '{Prop}'", exception.Message);
    }

    [Fact]
    public void TheLoader_LogsTheRefusal_WithTheFileAndTheJoint()
    {
        JObject document = Save(Load(marked: false).SkeletonDefinition);
        document["joints"]!.Single(joint => (string)joint["name"]! == Prop)["attach_point"] = "yes";
        string file = Path.Combine(Path.GetTempPath(), $"casa-attach-point-{Guid.NewGuid():N}.skeleton");
        File.WriteAllText(file, document.ToString());
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.Null(new SkeletonDefinitionLoader().LoadAsset(file, null!));
        }
        finally
        {
            Logs.RemoveLogger(logger);
            File.Delete(file);
        }

        string error = Assert.Single(logger.Errors);
        Assert.Contains(Path.GetFileName(file), error);
        Assert.Contains($"joint '{Prop}'", error);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASkeletonThatDisagreesWithItsModel_IsRefused_NamingTheJointAndBothValues(bool modelMarked)
    {
        RiggedModel model = Load(modelMarked);
        SkeletonDefinition kept = model.SkeletonDefinition;
        SkeletonDefinition other = Read(Save(Load(!modelMarked).SkeletonDefinition));

        var exception = Assert.Throws<InvalidOperationException>(() => model.OverrideRuntimeAnimationAssets(other, Array.Empty<AnimationClip>()));

        Assert.Contains($"'{Prop}' has attach_point {!modelMarked}", exception.Message);
        Assert.Contains($"node has attach_point {modelMarked}", exception.Message);
        Assert.Same(kept, model.SkeletonDefinition);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASkeletonThatAgreesWithItsModel_ReplacesItsSkeleton_WithTheSameBones(bool marked)
    {
        RiggedModel model = Load(marked);
        SkeletonDefinition imported = Read(Save(model.SkeletonDefinition));

        model.OverrideRuntimeAnimationAssets(imported, Array.Empty<AnimationClip>());

        Assert.Same(imported, model.SkeletonDefinition);
        string[] expected = marked ? ["root", "arm"] : ["root", "arm", Prop];
        Assert.Equal(expected, imported.Joints.Where(joint => joint.IsSkeletonBone).Select(joint => joint.Name));
    }

    private static JObject Save(SkeletonDefinition skeleton)
    {
        var document = new JObject();
        SkeletonAssetJsonWriter.Save(AnimationAssetDataConverter.CreateSkeletonAsset(skeleton), document);
        return document;
    }

    private static SkeletonDefinition Read(JObject document)
    {
        var asset = new SkeletonAsset();
        asset.Load(document);
        return AnimationAssetDataConverter.CreateSkeletonDefinition(asset);
    }

    private static RiggedModel Load(bool marked)
    {
        string path = marked ? GltfAttachPointMarkTests.CreateProbe((Prop, true)) : GltfAttachPointMarkTests.CreateProbe();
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
