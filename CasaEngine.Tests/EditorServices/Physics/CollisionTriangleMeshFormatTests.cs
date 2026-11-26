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
        }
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

        var body = Assert.Throws<InvalidDataException>(() => Read(bytes[..(bytes.Length - 1)]));
        Assert.Contains("test.collisionMesh", body.Message);
        Assert.Contains("triangle 1", body.Message);
    }

    [Fact]
    public void A_wrong_magic_or_version_is_rejected()
    {
        var bytes = Write(CollisionTriangleMeshTests.CreateSquare());
        var badMagic = (byte[])bytes.Clone();
        badMagic[0] = (byte)'X';
        var badVersion = (byte[])bytes.Clone();
        badVersion[4] = 2;

        Assert.Contains("magic", Assert.Throws<InvalidDataException>(() => Read(badMagic)).Message);
        Assert.Contains("version", Assert.Throws<InvalidDataException>(() => Read(badVersion)).Message);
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
        var firstTriangle = bytes.Length - 2 * CollisionTriangleMeshFormat.TriangleSize;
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
    public void The_asset_registry_registers_the_loader()
    {
        var manager = new AssetContentManager();
        Assert.False(manager.IsFileSupported("level.collisionMesh"));

        AssetLoaderRegistry.RegisterLoaders(manager);

        Assert.True(manager.IsFileSupported("level.collisionMesh"));
    }
}
