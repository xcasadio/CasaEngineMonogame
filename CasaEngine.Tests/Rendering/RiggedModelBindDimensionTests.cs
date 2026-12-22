using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The largest dimension of the bind box of a whole skinned model, on which the dissolve noise is sized (ADR-0359): it spans every
/// vertex of every mesh, is computed once for the current meshes, and is 0 for a model without vertices.
/// </summary>
public class RiggedModelBindDimensionTests
{
    [Fact]
    public void TheLargestDimension_SpansEveryVertexOfEveryMesh()
    {
        var model = new RiggedModel
        {
            Meshes = new[]
            {
                Mesh(new Vector3(-1.0f, 0.0f, 0.0f), new Vector3(1.0f, 2.0f, 0.5f)),
                Mesh(new Vector3(0.0f, -3.0f, 0.0f)),
            },
        };

        // x spans 2, y spans 5 (from -3 to 2), z spans 0.5.
        Assert.Equal(5.0f, model.GetBindLargestDimension());
    }

    [Fact]
    public void TheLargestDimension_IsComputedOnce_ForTheSameMeshes_AndAgainForNewMeshes()
    {
        var mesh = Mesh(Vector3.Zero, new Vector3(4.0f, 1.0f, 1.0f));
        var model = new RiggedModel { Meshes = new[] { mesh } };
        Assert.Equal(4.0f, model.GetBindLargestDimension());

        // The same mesh array: the stored value, even when a vertex was moved in place.
        mesh.Vertices[1].Position = new Vector3(10.0f, 0.0f, 0.0f);
        Assert.Equal(4.0f, model.GetBindLargestDimension());

        model.Meshes = new[] { Mesh(Vector3.Zero, new Vector3(0.0f, 0.0f, 7.0f)) };
        Assert.Equal(7.0f, model.GetBindLargestDimension());
    }

    [Fact]
    public void AModelWithoutVertices_HasNoExtent()
    {
        Assert.Equal(0.0f, new RiggedModel().GetBindLargestDimension());
        Assert.Equal(0.0f, new RiggedModel { Meshes = new[] { new RiggedModel.RiggedModelMesh { Vertices = Array.Empty<VertexPositionTextureNormalTangentWeights>() } } }.GetBindLargestDimension());
        Assert.Equal(0.0f, new RiggedModel { Meshes = new RiggedModel.RiggedModelMesh[] { null } }.GetBindLargestDimension());
    }

    private static RiggedModel.RiggedModelMesh Mesh(params Vector3[] positions)
    {
        var vertices = new VertexPositionTextureNormalTangentWeights[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            vertices[i].Position = positions[i];
        }

        return new RiggedModel.RiggedModelMesh { Vertices = vertices };
    }
}
