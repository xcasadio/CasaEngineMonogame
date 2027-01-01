using System.Numerics;
using CasaEngine.Tests.Cutscenes;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Memory;
using SharpGLTF.Scenes;
using XnaColor = Microsoft.Xna.Framework.Color;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The model of the glTF preview tests (ADR-0290): one double-sided quad of 2 x 2 units in the XY plane, facing +Z, skinned to a single
/// joint, with a linear <c>COLOR_0</c> of (1, 0.25, 0.25) on every vertex and a base colour PNG of 2 x 1 pixels embedded in the GLB:
/// white on the left half of the quad (U below 0.5), blue on the right half.
/// </summary>
internal static class GltfPreviewFixture
{
    public static readonly Vector4 VertexColor = new(1.0f, 0.25f, 0.25f, 1.0f);

    public static readonly XnaColor LeftTexel = new(255, 255, 255, 255);

    public static readonly XnaColor RightTexel = new(0, 0, 255, 255);

    /// <summary>Writes the model as <paramref name="glbPath"/>, its material marked <c>KHR_materials_unlit</c> when <paramref name="unlit"/>.</summary>
    public static void WriteGlb(string glbPath, bool unlit = false)
    {
        byte[] png = SpriteCutsceneSampleImages.WritePng(2, 1, static (x, _) => x == 0 ? LeftTexel : RightTexel);

        var material = new MaterialBuilder("vertex-coloured")
            .WithDoubleSide(true)
            .WithBaseColor(ImageBuilder.From(new MemoryImage(png)));
        if (unlit)
        {
            material.WithUnlitShader();
        }

        var mesh = new MeshBuilder<VertexPositionNormal, VertexColor1Texture1, VertexJoints4>("quad");
        var primitive = mesh.UsePrimitive(material);
        primitive.AddQuadrangle(
            Vertex(-1.0f, -1.0f, 0.0f, 1.0f),
            Vertex(1.0f, -1.0f, 1.0f, 1.0f),
            Vertex(1.0f, 1.0f, 1.0f, 0.0f),
            Vertex(-1.0f, 1.0f, 0.0f, 0.0f));

        var joint = new NodeBuilder("root");
        var scene = new SceneBuilder();
        scene.AddSkinnedMesh(mesh, Matrix4x4.Identity, joint);
        var model = scene.ToGltf2();

        // The engine builds its skeleton from every node and refuses a node without a name: the nodes the builder adds get one.
        foreach (var node in model.LogicalNodes)
        {
            node.Name ??= "node-" + node.LogicalIndex;
        }

        model.SaveGLB(glbPath);
    }

    private static VertexBuilder<VertexPositionNormal, VertexColor1Texture1, VertexJoints4> Vertex(float x, float y, float u, float v)
    {
        return new VertexBuilder<VertexPositionNormal, VertexColor1Texture1, VertexJoints4>(
            new VertexPositionNormal(new Vector3(x, y, 0.0f), Vector3.UnitZ),
            new VertexColor1Texture1(VertexColor, new Vector2(u, v)),
            new VertexJoints4((0, 1.0f)));
    }

    /// <summary>A fresh empty folder under the temporary folder, for one test.</summary>
    public static string NewFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "casa-gltf-preview-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }
}
