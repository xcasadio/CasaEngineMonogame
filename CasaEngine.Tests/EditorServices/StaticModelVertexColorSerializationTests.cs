using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// A <c>.staticModel</c> keeps the vertex colours of its meshes in an optional <c>colors</c> array (ADR-0299).
/// One test captures the engine's static log, so this class runs in <see cref="ProjectEnvironmentCollection"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class StaticModelVertexColorSerializationTests
{
    private static readonly Color[] Colors = [new Color(255, 0, 0, 255), new Color(0, 128, 0, 64), new Color(1, 2, 3, 0)];

    [Fact]
    public void MeshWithColors_RoundTrips()
    {
        var mesh = CreatePlainMesh("Flag");
        mesh.SetColors(Colors);

        JObject content = Serialize(CreateModel(mesh));
        StaticModelMesh reloaded = Reload(content).Meshes[0];

        Assert.True(reloaded.HasVertexColors);
        Assert.Equal(Colors, reloaded.GetColors());
        Assert.Equal(mesh.GetVertices(), reloaded.GetVertices());
        Assert.Equal(mesh.GetIndices(), reloaded.GetIndices());
        var colors = Assert.IsType<JArray>(content["meshes"]![0]!["colors"]);
        Assert.True(JToken.DeepEquals(new JArray(0, 128, 0, 64), colors[1]));
    }

    [Fact]
    public void MeshWithTangentsAndColors_RoundTripsBoth()
    {
        var mesh = new StaticModelMesh { Name = "Panel", MaterialIndex = -1 };
        mesh.SetData(
            [
                new VertexPositionNormalTextureTangent(Vector3.Zero, Vector3.UnitY, Vector2.Zero, new Vector4(1f, 0f, 0f, 1f)),
                new VertexPositionNormalTextureTangent(Vector3.UnitX, Vector3.UnitY, Vector2.UnitX, new Vector4(1f, 0f, 0f, -1f)),
                new VertexPositionNormalTextureTangent(Vector3.UnitZ, Vector3.UnitY, Vector2.UnitY, new Vector4(0f, 0f, 1f, 1f)),
            ],
            [0u, 1u, 2u]);
        mesh.SetColors(Colors);

        StaticModelMesh reloaded = Reload(Serialize(CreateModel(mesh))).Meshes[0];

        Assert.True(reloaded.HasTangents);
        Assert.True(reloaded.HasVertexColors);
        Assert.Equal(Colors, reloaded.GetColors());
        Assert.Equal(-1f, reloaded.GetTangentVertices()[1].Tangent.W);
    }

    [Fact]
    public void MeshWithoutColors_WritesNoColors_AndReloadsWithoutThem()
    {
        var mesh = CreatePlainMesh("Box");

        JObject content = Serialize(CreateModel(mesh));
        StaticModelMesh reloaded = Reload(content).Meshes[0];

        Assert.Null(content["meshes"]![0]!["colors"]);
        Assert.False(reloaded.HasVertexColors);
        Assert.Empty(reloaded.GetColors());
    }

    [Fact]
    public void ColorsOfAnotherCount_AreReported_AndTheMeshLoadsWithoutThem()
    {
        var mesh = CreatePlainMesh("Pole");
        mesh.SetColors(Colors);
        JObject content = Serialize(CreateModel(mesh));
        ((JArray)content["meshes"]![0]!["colors"]!).RemoveAt(2);

        StaticModel reloaded = null!;
        List<string> errors = CaptureErrors(() => reloaded = Reload(content));

        Assert.False(reloaded.Meshes[0].HasVertexColors);
        Assert.Equal(mesh.GetVertices(), reloaded.Meshes[0].GetVertices());
        Assert.Contains(errors, error => error.Contains("'Pole'") && error.Contains("2 entries for 3 vertices"));
    }

    [Fact]
    public void ColorEntryThatIsNotFourBytes_IsReported_AndTheMeshLoadsWithoutColors()
    {
        var mesh = CreatePlainMesh("Lamp");
        mesh.SetColors(Colors);
        JObject content = Serialize(CreateModel(mesh));
        ((JArray)content["meshes"]![0]!["colors"]!)[1] = new JArray(0, 300, 0, 255);

        StaticModel reloaded = null!;
        List<string> errors = CaptureErrors(() => reloaded = Reload(content));

        Assert.False(reloaded.Meshes[0].HasVertexColors);
        Assert.Contains(errors, error => error.Contains("'Lamp'") && error.Contains("entry 1"));
    }

    [Fact]
    public void SetColors_OfAnotherCount_Throws()
    {
        var mesh = CreatePlainMesh("Fence");

        Assert.Throws<ArgumentException>(() => mesh.SetColors([Color.White]));
    }

    [Fact]
    public void SetData_RemovesTheColors()
    {
        var mesh = CreatePlainMesh("Gate");
        mesh.SetColors(Colors);

        mesh.SetData(mesh.GetVertices().ToArray(), mesh.GetIndices().ToArray());

        Assert.False(mesh.HasVertexColors);
    }

    [Fact]
    public void VertexColorFeature_FollowsTheColors()
    {
        var plain = CreatePlainMesh("Plain");
        var colored = CreatePlainMesh("Colored");
        colored.SetColors(Colors);

        Assert.Equal(ShaderFeature.None, RenderFeatureResolver.AdjustToMesh(ShaderFeature.None, new RenderFeatureInput { Mesh = plain }) & ShaderFeature.VertexColor);
        Assert.Equal(ShaderFeature.VertexColor, RenderFeatureResolver.AdjustToMesh(ShaderFeature.None, new RenderFeatureInput { Mesh = colored }) & ShaderFeature.VertexColor);
    }

    [Fact]
    public void ColoredVertexTypes_PutTheColorAfterTheExistingElements()
    {
        var plain = VertexPositionNormalTextureColor.VertexDeclaration.GetVertexElements();
        Assert.Equal(36, VertexPositionNormalTextureColor.VertexDeclaration.VertexStride);
        Assert.Equal(new VertexElement(32, VertexElementFormat.Color, VertexElementUsage.Color, 0), plain[3]);

        var tangent = VertexPositionNormalTextureTangentColor.VertexDeclaration.GetVertexElements();
        Assert.Equal(52, VertexPositionNormalTextureTangentColor.VertexDeclaration.VertexStride);
        Assert.Equal(new VertexElement(48, VertexElementFormat.Color, VertexElementUsage.Color, 0), tangent[4]);
    }

    private static StaticModelMesh CreatePlainMesh(string name)
    {
        var mesh = new StaticModelMesh { Name = name, MaterialIndex = -1 };
        mesh.SetData(
            [
                new VertexPositionNormalTexture(new Vector3(2f, 3f, 4f), Vector3.UnitX, new Vector2(0.25f, 0.75f)),
                new VertexPositionNormalTexture(new Vector3(5f, 6f, 7f), Vector3.UnitX, new Vector2(0.125f, 0.0625f)),
                new VertexPositionNormalTexture(new Vector3(8f, 9f, 10f), Vector3.UnitX, new Vector2(0.6f, 0.9f)),
            ],
            [0u, 1u, 2u]);
        return mesh;
    }

    private static StaticModel CreateModel(StaticModelMesh mesh)
    {
        var model = new StaticModel
        {
            Name = "Model",
            RootNode = new StaticModelNode { Name = "Root", MeshIndex = 0, Rotation = Quaternion.Identity, Scale = Vector3.One },
        };
        model.Meshes.Add(mesh);
        return model;
    }

    //  Through text, as the writer service does, so that the float formatting is part of the round trip.
    private static JObject Serialize(StaticModel model)
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(model, out JObject root));
        return JObject.Parse(root.ToString());
    }

    private static StaticModel Reload(JObject content)
    {
        var model = new StaticModel();
        model.Load(content);
        return model;
    }

    private static List<string> CaptureErrors(Action action)
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            action();
        }
        finally
        {
            Logs.Close(); // detaches every logger added during this test, including `logger`.
        }

        return logger.Errors;
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }
}
