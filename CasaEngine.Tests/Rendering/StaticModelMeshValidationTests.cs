using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.EditorServices;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Audit S13-D7: a mesh of a <c>.staticModel</c> whose indices or ranges leave its buffers is reported at load and never
/// submitted to a draw; the other meshes of the model are.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class StaticModelMeshValidationTests
{
    [Theory]
    [InlineData(new uint[] { 0, 1, 9 }, -1, 0)]
    [InlineData(new uint[] { 0, 1, 2 }, 2, 0)]
    [InlineData(new uint[] { 0, 1, 2 }, 1, 5)]
    public void AMeshWithARangeOutsideItsBuffers_IsReportedOnce_AndNeverSubmitted(uint[] badIndices, int primitiveCount, int vertexOffset)
    {
        var bad = CreateMesh("Broken", badIndices);
        if (primitiveCount >= 0)
        {
            bad.SubMeshes.Add(new SubMesh { PrimitiveCount = primitiveCount, VertexOffset = vertexOffset });
        }

        var errors = CaptureErrors(() => Reload(CreateMesh("Good", new uint[] { 0, 1, 2 }), bad), out var model);

        Assert.Single(errors);
        Assert.Contains("'Broken'", errors[0]);
        var renderer = CreateRenderer();
        for (var frame = 0; frame < 3; frame++)
        {
            foreach (var mesh in model.Meshes)
            {
                renderer.AddMesh(mesh, Matrix.Identity, Matrix.Identity);
                renderer.AddShadowCaster(mesh, Matrix.Identity, null, null, 0.0, null);
            }
        }

        Assert.Equal(3, renderer.PendingMeshCount);
        Assert.Equal(3, renderer.PendingShadowCasterCount);
        Assert.Equal(2, model.Meshes.Count);
    }

    [Fact]
    public void AValidModel_ReportsNothing_AndSubmitsEveryMesh()
    {
        var ranged = CreateMesh("Ranged", new uint[] { 0, 1, 2 });
        ranged.SubMeshes.Add(new SubMesh { PrimitiveCount = 1 });

        var errors = CaptureErrors(() => Reload(CreateMesh("Whole", new uint[] { 0, 1, 2 }), ranged), out var model);

        Assert.Empty(errors);
        var renderer = CreateRenderer();
        foreach (var mesh in model.Meshes)
        {
            renderer.AddMesh(mesh, Matrix.Identity, Matrix.Identity);
        }

        Assert.Equal(2, renderer.PendingMeshCount);
    }

    private static StaticMeshRendererComponent CreateRenderer()
    {
        var video = new WorldVideoHarness(null);
        typeof(Game).GetField("_services", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(video.Game, new GameServiceContainer());
        return new StaticMeshRendererComponent(video.Game);
    }

    private static StaticModelMesh CreateMesh(string name, uint[] indices)
    {
        var mesh = new StaticModelMesh { Name = name };
        mesh.SetData(
            new[]
            {
                new VertexPositionNormalTexture(Vector3.Zero, Vector3.Up, Vector2.Zero),
                new VertexPositionNormalTexture(Vector3.UnitX, Vector3.Up, Vector2.UnitX),
                new VertexPositionNormalTexture(Vector3.UnitZ, Vector3.Up, Vector2.UnitY),
            },
            indices);
        return mesh;
    }

    // Through the text of the file, as a game reads it.
    private static StaticModel Reload(params StaticModelMesh[] meshes)
    {
        var source = new StaticModel
        {
            Name = "Model",
            RootNode = new StaticModelNode { Name = "Root", MeshIndex = 0, Rotation = Quaternion.Identity, Scale = Vector3.One },
        };
        source.Meshes.AddRange(meshes);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(source, out JObject root));
        var model = new StaticModel();
        model.Load(JObject.Parse(root.ToString()));
        return model;
    }

    private static List<string> CaptureErrors(Func<StaticModel> load, out StaticModel model)
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            model = load();
        }
        finally
        {
            Logs.RemoveLogger(logger);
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
