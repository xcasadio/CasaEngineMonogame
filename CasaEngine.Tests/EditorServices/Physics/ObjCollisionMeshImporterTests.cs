using CasaEngine.EditorServices.Physics;
using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Physics;

/// <summary>Covers the neighbour deduction of collision meshes and the OBJ importer that uses it.</summary>
public class ObjCollisionMeshImporterTests
{
    private static readonly Vector3[] SquareVertices =
    {
        new(0f, 0f, 0f), new(1f, 0f, 0f), new(1f, 0f, 1f), new(0f, 0f, 1f),
    };

    [Fact]
    public void Neighbours_are_deduced_from_shared_edges()
    {
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(0, 2, 3) };

        var result = CollisionTriangleMeshNeighbours.Compute(SquareVertices, triangles);

        Assert.Equal(new[] { -1, -1, 1 }, new[] { result[0].Neighbour0, result[0].Neighbour1, result[0].Neighbour2 });
        Assert.Equal(new[] { 0, -1, -1 }, new[] { result[1].Neighbour0, result[1].Neighbour1, result[1].Neighbour2 });
    }

    [Fact]
    public void Duplicated_vertices_at_the_same_place_still_link_their_triangles()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, 1f),
            new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 1f), new Vector3(0f, 0f, 1f),
        };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(3, 4, 5) };

        var result = CollisionTriangleMeshNeighbours.Compute(vertices, triangles);

        Assert.Equal(1, result[0].Neighbour2);
        Assert.Equal(0, result[1].Neighbour0);
        Assert.Equal(2, new CollisionTriangleMesh(vertices, result).TriangleCount);
    }

    [Fact]
    public void A_step_links_its_triangles_only_within_the_allowed_height_difference()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, 1f),
            new Vector3(0f, 0.5f, 0f), new Vector3(1f, 0.5f, 1f), new Vector3(0f, 0.5f, 1f),
        };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(3, 4, 5) };

        var strict = CollisionTriangleMeshNeighbours.Compute(vertices, triangles);
        var loose = CollisionTriangleMeshNeighbours.Compute(vertices, triangles, maxHeightDifference: 0.5f);

        Assert.Equal(-1, strict[0].Neighbour2);
        Assert.Equal(1, loose[0].Neighbour2);
    }

    [Fact]
    public void An_edge_shared_by_more_than_two_triangles_is_an_error()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0.5f, 0f, 1f),
            new Vector3(0.5f, 0f, -1f), new Vector3(0.5f, 0f, 2f),
        };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(1, 0, 3), new CollisionMeshTriangle(0, 1, 4) };

        var error = Assert.Throws<ArgumentException>(() => CollisionTriangleMeshNeighbours.Compute(vertices, triangles));
        Assert.Contains("more than two triangles", error.Message);
    }

    [Fact]
    public void An_obj_file_becomes_a_mesh_with_groups_tags_and_neighbours()
    {
        const string obj = """
            # two floors joined by a ramp
            v 0 0 0
            v 1 0 0
            v 1 0 1
            v 0 0 1
            v 1 1 2
            v 0 1 2
            g floor
            usemtl grass
            f 1 2 3
            f 1/1 3/1 4/1
            g ramp
            usemtl wood
            f -3 -4 -2
            f 4 5 6
            """;

        var result = new ObjCollisionMeshImporter().Import(new StringReader(obj), "test.obj");

        var mesh = result.Mesh;
        Assert.Equal(new[] { "floor", "ramp" }, result.GroupNames);
        Assert.Equal(4, mesh.TriangleCount);
        Assert.Equal(2, mesh.GroupCount);
        Assert.Equal(0, mesh.GetTriangle(1).Group);
        Assert.Equal(1, mesh.GetTriangle(2).Group);
        Assert.Equal("grass", mesh.GetTriangle(0).SurfaceTag);
        Assert.Equal("wood", mesh.GetTriangle(3).SurfaceTag);
        Assert.Equal(1, mesh.GetTriangle(2).Neighbour0);
        Assert.Equal(0.5f, mesh.GetHeight(3, new Vector3(0.5f, 0f, 1.5f)), 4);
    }

    [Fact]
    public void A_polygon_face_is_rejected_with_its_line()
    {
        const string obj = "v 0 0 0\nv 1 0 0\nv 1 0 1\nv 0 0 1\nf 1 2 3 4\n";

        var error = Assert.Throws<InvalidDataException>(() => new ObjCollisionMeshImporter().Import(new StringReader(obj), "quad.obj"));
        Assert.Contains("quad.obj", error.Message);
        Assert.Contains("line 5", error.Message);
    }

    [Fact]
    public void Only_obj_files_are_supported()
    {
        Assert.True(ObjCollisionMeshImporter.IsFileSupported("level.OBJ"));
        Assert.False(ObjCollisionMeshImporter.IsFileSupported("level.collisionMesh"));
    }
}
