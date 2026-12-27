using CasaEngine.EditorServices.Animations;
using CasaEngine.EditorServices.StaticModels;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Effects;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The exact text of the morph data of a static model and of the texture flipbooks of a skinned mesh component.</summary>
public sealed class ModelJsonWriterTests
{
    [Fact]
    public void TheMorphsOfAStaticModel_AreWrittenAsTheReferenceText()
    {
        var model = MorphModels.Create();
        var mesh = model.Meshes[0];
        mesh.SetMorphTargets(
        [
            new StaticMorphTarget("part", [0, 2], [new Vector3(0.1f, -2f, 3f), new Vector3(4f, 5f, 6.25f)],
                [new StaticMorphColorDelta(1, -2, 3, -4), new StaticMorphColorDelta(5, 6, 7, 8)]),
            new StaticMorphTarget("colors only", null, null, [default, default, default, default]),
        ]);
        model.RootNode.MorphWeights = new StaticMorphWeights([0, 1], [0.25f, 0.75f]);

        var meshNode = new JObject();
        StaticMorphJsonWriter.SaveMesh(mesh, meshNode);
        var rootNode = new JObject();
        StaticMorphJsonWriter.SaveNode(model.RootNode, rootNode);
        var modelNode = new JObject();
        StaticMorphJsonWriter.SaveClips(model, modelNode);
        var empty = new JObject();
        StaticMorphJsonWriter.SaveMesh(new StaticModelMesh(), empty);
        StaticMorphJsonWriter.SaveNode(new StaticModelNode(), empty);
        StaticMorphJsonWriter.SaveClips(new StaticModel(), empty);

        AssertWrittenAs("static-morphs.json", new JArray(meshNode, rootNode, modelNode, empty).ToString());
    }

    [Fact]
    public void TheTextureFlipbooks_AreWrittenAsTheReferenceText()
    {
        var component = new SkinnedMeshComponent { TextureFlipbookSeed = 7 };
        component.AddTextureFlipbook(new SkinnedMeshTextureFlipbook("face", new Rectangle(1, 2, 3, 4),
            [new TextureFlipbookFrame(new Point(5, 6), 0.5f), new TextureFlipbookFrame(new Point(8, 9), 0.25f)],
            TextureFlipbookMode.Once, 1f, 2.5f, autoStart: false));
        component.AddTextureFlipbook(new SkinnedMeshTextureFlipbook("eyes", new Rectangle(0, 0, 1, 1),
            [new TextureFlipbookFrame(Point.Zero, 1f)]));

        var node = new JObject();
        SkinnedMeshTextureFlipbookJsonWriter.Save(component, node);
        var empty = new JObject();
        SkinnedMeshTextureFlipbookJsonWriter.Save(new SkinnedMeshComponent(), empty);

        AssertWrittenAs("texture-flipbooks.json", new JArray(node, empty).ToString());
    }

    private static void AssertWrittenAs(string fixture, string actual)
    {
        string expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", fixture));
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));
    }
}
