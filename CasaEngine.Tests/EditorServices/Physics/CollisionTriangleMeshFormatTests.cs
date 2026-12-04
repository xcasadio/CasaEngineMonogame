using CasaEngine.EditorServices.Physics;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Physics;

/// <summary>Covers the binary format of a collision triangle mesh: writer, validating reader and loader.</summary>
public class CollisionTriangleMeshFormatTests
{
    private static byte[] Write(CollisionTriangleMesh mesh)
    {
        using var stream = new MemoryStream();
        CollisionTriangleMeshWriter.Write(mesh, stream);
        return stream.ToArray();
    }

    private static CollisionTriangleMesh Read(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return CollisionTriangleMeshFormat.Read(stream, "test.collisionMesh");
    }

    [Fact]
    public void A_mesh_survives_a_round_trip()
    {
        var mesh = CollisionTriangleMeshTests.CreateSquare(farHeight: 0.5f, mask0: 0x81, mask1: 0x02, group1: 3);

        var copy = Read(Write(mesh));

        Assert.Equal(mesh.Up, copy.Up);
        Assert.Equal(mesh.Tolerance, copy.Tolerance);
        Assert.Equal(mesh.VertexCount, copy.VertexCount);
        Assert.Equal(mesh.TriangleCount, copy.TriangleCount);
        Assert.Equal(4, copy.GroupCount);

        for (var i = 0; i < mesh.VertexCount; i++)
        {
            Assert.Equal(mesh.GetVertex(i), copy.GetVertex(i));
        }

        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            ref readonly var expected = ref mesh.GetTriangle(t);
            ref readonly var actual = ref copy.GetTriangle(t);
            for (var k = 0; k < 3; k++)
            {
                Assert.Equal(expected.GetVertex(k), actual.GetVertex(k));
                Assert.Equal(expected.GetNeighbour(k), actual.GetNeighbour(k));
            }

            Assert.Equal(expected.Group, actual.Group);
            Assert.Equal(expected.Mask, actual.Mask);
            Assert.Equal(expected.SurfaceTag, actual.SurfaceTag);
            Assert.Equal(expected.Flags, actual.Flags);
        }

        Assert.Empty(copy.Segments.ToArray());
        Assert.Empty(copy.Points.ToArray());
    }

    [Fact]
    public void Flags_segments_and_points_survive_a_round_trip()
    {
        var mesh = BuildMeshWithSegmentsAndPoints();

        var copy = Read(Write(mesh));

        Assert.Equal(0xA0000001u, copy.GetTriangle(0).Flags);
        Assert.Equal(0u, copy.GetTriangle(1).Flags);
        Assert.Equal("stone", copy.GetTriangle(0).SurfaceTag);
        Assert.Equal(2, copy.Segments.Length);
        Assert.Equal(5, copy.Segments[0].Id);
        Assert.Equal(new Vector3(0f, 0.5f, 1f), copy.Segments[0].Start);
        Assert.Equal(new Vector3(1f, 0.5f, 1f), copy.Segments[0].End);
        Assert.Equal("door", copy.Segments[0].Kind);
        Assert.True(copy.Segments[0].Active);
        Assert.False(copy.Segments[0].NoSlide);
        Assert.Empty(copy.Segments[0].Properties);
        Assert.Equal(3, copy.Segments[1].Id);
        Assert.Equal(string.Empty, copy.Segments[1].Kind);
        Assert.False(copy.Segments[1].Active);
        Assert.True(copy.Segments[1].NoSlide);
        Assert.Equal(2, copy.Segments[1].Properties.Count);
        Assert.Equal("north", copy.Segments[1].Properties["to"]);
        Assert.Equal("stone", copy.Segments[1].Properties["floor"]);
        Assert.Single(copy.Points.ToArray());
        Assert.Equal(9, copy.Points[0].Id);
        Assert.Equal(new Vector3(0.5f, 0f, 0.5f), copy.Points[0].Position);
        Assert.Equal("spawn", copy.Points[0].Kind);
        Assert.Equal("x", copy.Points[0].Properties["a"]);
    }

    private static CollisionTriangleMesh BuildMeshWithSegmentsAndPoints()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, 1f), new Vector3(0f, 0f, 1f),
        };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, -1, -1, 1, surfaceTag: "stone", flags: 0xA0000001u),
            new CollisionMeshTriangle(0, 2, 3, 0, -1, -1),
        };
        var segments = new[]
        {
            new CollisionMeshSegment(5, new Vector3(0f, 0.5f, 1f), new Vector3(1f, 0.5f, 1f), "door"),
            new CollisionMeshSegment(
                3, Vector3.Zero, Vector3.UnitX, string.Empty, false, true,
                new Dictionary<string, string> { ["to"] = "north", ["floor"] = "stone" }),
        };
        var points = new[]
        {
            new CollisionMeshPoint(9, new Vector3(0.5f, 0f, 0.5f), "spawn", new Dictionary<string, string> { ["a"] = "x" }),
        };
        return new CollisionTriangleMesh(vertices, triangles, segments: segments, points: points);
    }

    [Fact]
    public void A_z_up_mesh_keeps_its_axis_and_tolerance()
    {
        var vertices = new[] { new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(0f, 1f, 1f) };
        var mesh = new CollisionTriangleMesh(vertices, new[] { new CollisionMeshTriangle(0, 1, 2) }, -Vector3.UnitZ, 0.01f);

        var copy = Read(Write(mesh));

        Assert.Equal(-Vector3.UnitZ, copy.Up);
        Assert.Equal(0.01f, copy.Tolerance);
    }

    [Fact]
    public void A_truncated_file_names_the_file_and_the_field()
    {
        var bytes = Write(CollisionTriangleMeshTests.CreateSquare());

        var header = Assert.Throws<InvalidDataException>(() => Read(bytes[..10]));
        Assert.Contains("test.collisionMesh", header.Message);
        Assert.Contains("header", header.Message);

        //  The two counts of the segment and the point sections (4 bytes each) follow the last triangle record.
        var body = Assert.Throws<InvalidDataException>(() => Read(bytes[..(bytes.Length - 9)]));
        Assert.Contains("test.collisionMesh", body.Message);
        Assert.Contains("triangle 1", body.Message);

        var count = Assert.Throws<InvalidDataException>(() => Read(bytes[..(bytes.Length - 1)]));
        Assert.Contains("point count", count.Message);
    }

    [Fact]
    public void A_file_truncated_in_the_segments_or_the_points_names_them()
    {
        var bytes = Write(BuildMeshWithSegmentsAndPoints());

        //  The points section is a count (4 bytes) and one point of 24 bytes plus one property of 4 bytes: 32 bytes.
        var inProperty = Assert.Throws<InvalidDataException>(() => Read(bytes[..(bytes.Length - 1)]));
        Assert.Contains("point 0", inProperty.Message);

        var noPoints = Assert.Throws<InvalidDataException>(() => Read(bytes[..(bytes.Length - 32)]));
        Assert.Contains("point count", noPoints.Message);

        //  Before the points: the second segment (36 bytes plus two properties of 4 bytes) is cut.
        var inSegments = Assert.Throws<InvalidDataException>(() => Read(bytes[..(bytes.Length - 32 - 10)]));
        Assert.Contains("segment", inSegments.Message);
    }

    [Fact]
    public void A_wrong_magic_is_rejected()
    {
        var bytes = Write(CollisionTriangleMeshTests.CreateSquare());
        var badMagic = (byte[])bytes.Clone();
        badMagic[0] = (byte)'X';

        Assert.Contains("magic", Assert.Throws<InvalidDataException>(() => Read(badMagic)).Message);
    }

    [Fact]
    public void An_unknown_version_is_refused()
    {
        var bytes = Write(CollisionTriangleMeshTests.CreateSquare());
        var version3 = (byte[])bytes.Clone();
        version3[4] = 3;
        var version0 = (byte[])bytes.Clone();
        version0[4] = 0;

        var three = Assert.Throws<InvalidDataException>(() => Read(version3));
        Assert.Contains("test.collisionMesh", three.Message);
        Assert.Contains("version", three.Message);
        Assert.Contains("found 3", three.Message);
        Assert.Contains("version", Assert.Throws<InvalidDataException>(() => Read(version0)).Message);
    }

    [Fact]
    public void The_writer_writes_version_2()
    {
        var bytes = Write(CollisionTriangleMeshTests.CreateSquare());

        Assert.Equal(2, BitConverter.ToUInt16(bytes, 4));
    }

    [Fact]
    public void Trailing_data_is_rejected()
    {
        var bytes = Write(CollisionTriangleMeshTests.CreateSquare());
        var longer = new byte[bytes.Length + 1];
        bytes.CopyTo(longer, 0);

        Assert.Contains("end of file", Assert.Throws<InvalidDataException>(() => Read(longer)).Message);
    }

    [Fact]
    public void An_invalid_mesh_is_reported_as_invalid_data()
    {
        var bytes = Write(CollisionTriangleMeshTests.CreateSquare());
        // Neighbour 2 of triangle 0 is the third i32 of the neighbours, at offset 20 of the first triangle record.
        var firstTriangle = bytes.Length - 8 - 2 * CollisionTriangleMeshFormat.TriangleSize;
        bytes[firstTriangle + 20] = 0xFF;
        bytes[firstTriangle + 21] = 0xFF;
        bytes[firstTriangle + 22] = 0xFF;
        bytes[firstTriangle + 23] = 0xFF;

        var error = Assert.Throws<InvalidDataException>(() => Read(bytes));
        Assert.Contains("test.collisionMesh", error.Message);
        Assert.Contains("triangles", error.Message);
    }

    [Fact]
    public void The_loader_reads_collision_mesh_files()
    {
        var path = Path.Combine(AppContext.BaseDirectory, $"casa-{Guid.NewGuid():N}.collisionMesh");
        try
        {
            CollisionTriangleMeshWriter.Save(CollisionTriangleMeshTests.CreateSquare(), path);
            var loader = new CollisionTriangleMeshLoader();

            Assert.True(loader.IsFileSupported(path));
            Assert.False(loader.IsFileSupported("mesh.obj"));
            var mesh = Assert.IsType<CollisionTriangleMesh>(loader.LoadAsset(path, null));
            Assert.Equal(2, mesh.TriangleCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void The_walk_mesh_extension_is_no_longer_an_asset()
    {
        var manager = new AssetContentManager();
        AssetLoaderRegistry.RegisterLoaders(manager);

        Assert.False(manager.IsFileSupported("level.walkmesh"));
        Assert.Equal(".collisionMesh", CasaEngine.Framework.Configuration.Constants.FileNameExtensions.CollisionMesh);
    }

    [Fact]
    public void The_asset_registry_registers_the_loader()
    {
        var manager = new AssetContentManager();
        Assert.False(manager.IsFileSupported("level.collisionMesh"));

        AssetLoaderRegistry.RegisterLoaders(manager);

        Assert.True(manager.IsFileSupported("level.collisionMesh"));
    }
}
