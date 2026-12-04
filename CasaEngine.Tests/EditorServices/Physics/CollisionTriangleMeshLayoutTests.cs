using System.Text;
using CasaEngine.EditorServices.Physics;
using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Physics;

/// <summary>
/// The byte layout of the <c>.collisionMesh</c> format (ADR-0166, ADR-0282), checked against files assembled byte by byte in
/// the test, without the writer: a version 1 file must keep loading, and the writer must write exactly the documented version 2.
/// </summary>
public class CollisionTriangleMeshLayoutTests
{
    private static readonly Vector3[] Vertices = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 0f, 1f), new(1f, 0f, 1f)];

    private static void WriteHeader(BinaryWriter writer, ushort version, uint vertexCount, uint triangleCount, uint stringCount)
    {
        writer.Write(Encoding.ASCII.GetBytes("CTRM"));
        writer.Write(version);
        writer.Write((ushort)0); // flags
        writer.Write((byte)2); // up axis code: +Y
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write(1e-4f); // tolerance
        writer.Write(vertexCount);
        writer.Write(triangleCount);
        writer.Write(stringCount);
    }

    private static void WriteString(BinaryWriter writer, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        writer.Write((ushort)bytes.Length);
        writer.Write(bytes);
    }

    private static void WriteVector(BinaryWriter writer, Vector3 v)
    {
        writer.Write(v.X);
        writer.Write(v.Y);
        writer.Write(v.Z);
    }

    private static void WriteTriangleBody(
        BinaryWriter writer, int v0, int v1, int v2, int n0, int n1, int n2, int group, byte mask, ushort tag)
    {
        writer.Write(v0);
        writer.Write(v1);
        writer.Write(v2);
        writer.Write(n0);
        writer.Write(n1);
        writer.Write(n2);
        writer.Write(group);
        writer.Write(mask);
        writer.Write((byte)0); // reserved
        writer.Write(tag);
    }

    /// <summary>A version 1 file: two triangles, groups 0 and 3, two surface tags, no flags, no segment, no point.</summary>
    private static byte[] BuildVersion1File()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            WriteHeader(writer, 1, 4, 2, 2);
            WriteString(writer, "stone");
            WriteString(writer, "mud");

            foreach (var vertex in Vertices)
            {
                WriteVector(writer, vertex);
            }

            WriteTriangleBody(writer, 0, 2, 3, -1, -1, 1, 0, 0x81, 0);
            WriteTriangleBody(writer, 0, 3, 1, 0, -1, -1, 3, 0x02, 1);
        }

        return stream.ToArray();
    }

    [Fact]
    public void A_version_1_file_built_byte_by_byte_loads_with_its_triangles_neighbours_groups_masks_and_labels()
    {
        var bytes = BuildVersion1File();
        Assert.Equal(28 + (2 + 5) + (2 + 3) + 4 * 12 + 2 * 32, bytes.Length);

        using var stream = new MemoryStream(bytes);
        var mesh = CollisionTriangleMeshFormat.Read(stream, "old.collisionMesh");

        Assert.Equal(Vector3.Up, mesh.Up);
        Assert.Equal(1e-4f, mesh.Tolerance);
        Assert.Equal(4, mesh.VertexCount);
        Assert.Equal(2, mesh.TriangleCount);
        Assert.Equal(4, mesh.GroupCount);
        for (var i = 0; i < Vertices.Length; i++)
        {
            Assert.Equal(Vertices[i], mesh.GetVertex(i));
        }

        ref readonly var first = ref mesh.GetTriangle(0);
        Assert.Equal((0, 2, 3), (first.Vertex0, first.Vertex1, first.Vertex2));
        Assert.Equal((-1, -1, 1), (first.Neighbour0, first.Neighbour1, first.Neighbour2));
        Assert.Equal(0, first.Group);
        Assert.Equal((byte)0x81, first.Mask);
        Assert.Equal("stone", first.SurfaceTag);
        Assert.Equal(0u, first.Flags);

        ref readonly var second = ref mesh.GetTriangle(1);
        Assert.Equal((0, 3, 1), (second.Vertex0, second.Vertex1, second.Vertex2));
        Assert.Equal((0, -1, -1), (second.Neighbour0, second.Neighbour1, second.Neighbour2));
        Assert.Equal(3, second.Group);
        Assert.Equal((byte)0x02, second.Mask);
        Assert.Equal("mud", second.SurfaceTag);
        Assert.Equal(0u, second.Flags);

        Assert.Equal(0, mesh.Segments.Length);
        Assert.Equal(0, mesh.Points.Length);
    }

    [Fact]
    public void A_version_1_file_with_a_tail_is_refused_and_a_version_1_mesh_is_written_again_as_version_2()
    {
        var bytes = BuildVersion1File();
        var longer = new byte[bytes.Length + 8];
        bytes.CopyTo(longer, 0);

        using var longerStream = new MemoryStream(longer);
        var error = Assert.Throws<InvalidDataException>(() => CollisionTriangleMeshFormat.Read(longerStream, "old.collisionMesh"));
        Assert.Contains("end of file", error.Message);

        using var stream = new MemoryStream(bytes);
        var mesh = CollisionTriangleMeshFormat.Read(stream, "old.collisionMesh");
        using var output = new MemoryStream();
        CollisionTriangleMeshWriter.Write(mesh, output);
        var rewritten = output.ToArray();

        Assert.Equal(2, BitConverter.ToUInt16(rewritten, 4));
        using var again = new MemoryStream(rewritten);
        var copy = CollisionTriangleMeshFormat.Read(again, "new.collisionMesh");
        Assert.Equal("mud", copy.GetTriangle(1).SurfaceTag);
        Assert.Equal(3, copy.GetTriangle(1).Group);
    }

    [Fact]
    public void The_writer_writes_the_documented_version_2_bytes()
    {
        var vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f) };
        var triangles = new[] { new CollisionMeshTriangle(0, 2, 1, surfaceTag: "stone", flags: 0x01020304u, group: 2, mask: 5) };
        var segments = new[]
        {
            new CollisionMeshSegment(
                7, new Vector3(0f, 1f, 0f), new Vector3(1f, 1f, 0f), "door", active: false, noSlide: true,
                properties: new Dictionary<string, string> { ["to"] = "north", ["a"] = "b" }),
        };
        var points = new[] { new CollisionMeshPoint(9, new Vector3(0.25f, 0f, 0.25f), "spawn") };
        var mesh = new CollisionTriangleMesh(vertices, triangles, segments: segments, points: points);

        using var actual = new MemoryStream();
        CollisionTriangleMeshWriter.Write(mesh, actual);

        // Strings, by first use: the triangle tag, then the kind and the properties (by increasing name) of the segment, then
        // the kind of the point.
        string[] strings = ["stone", "door", "a", "b", "to", "north", "spawn"];
        using var expected = new MemoryStream();
        using (var writer = new BinaryWriter(expected, Encoding.UTF8, leaveOpen: true))
        {
            WriteHeader(writer, 2, 3, 1, (uint)strings.Length);
            foreach (var text in strings)
            {
                WriteString(writer, text);
            }

            foreach (var vertex in vertices)
            {
                WriteVector(writer, vertex);
            }

            // Triangle: 36 bytes, the 32 of version 1 then the flags.
            WriteTriangleBody(writer, 0, 2, 1, -1, -1, -1, 2, 5, 0);
            writer.Write(0x01020304u);

            // Segments: a count, then the record (36 bytes) and its properties (4 bytes each).
            writer.Write(1u);
            writer.Write(7); // id
            WriteVector(writer, new Vector3(0f, 1f, 0f));
            WriteVector(writer, new Vector3(1f, 1f, 0f));
            writer.Write((ushort)1); // kind "door"
            writer.Write((byte)2); // flags: bit 0 active (clear), bit 1 no slide (set)
            writer.Write((byte)0); // reserved
            writer.Write(2u); // property count
            writer.Write((ushort)2); // "a"
            writer.Write((ushort)3); // "b"
            writer.Write((ushort)4); // "to"
            writer.Write((ushort)5); // "north"

            // Points: a count, then the record (24 bytes).
            writer.Write(1u);
            writer.Write(9); // id
            WriteVector(writer, new Vector3(0.25f, 0f, 0.25f));
            writer.Write((ushort)6); // kind "spawn"
            writer.Write((ushort)0); // reserved
            writer.Write(0u); // property count
        }

        Assert.Equal(expected.ToArray(), actual.ToArray());

        using var read = new MemoryStream(actual.ToArray());
        var copy = CollisionTriangleMeshFormat.Read(read, "layout.collisionMesh");
        Assert.Equal(0x01020304u, copy.GetTriangle(0).Flags);
        Assert.Equal("b", copy.Segments[0].Properties["a"]);
        Assert.Equal("spawn", copy.Points[0].Kind);
    }

    [Fact]
    public void A_version_2_file_with_a_reserved_field_set_is_refused()
    {
        var vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f) };
        var mesh = new CollisionTriangleMesh(
            vertices,
            [new CollisionMeshTriangle(0, 2, 1)],
            segments: [new CollisionMeshSegment(1, Vector3.Zero, Vector3.UnitX)],
            points: [new CollisionMeshPoint(1, Vector3.Zero)]);
        using var output = new MemoryStream();
        CollisionTriangleMeshWriter.Write(mesh, output);
        var bytes = output.ToArray();

        // Layout from the end: point (24) preceded by its count (4), segment (36) preceded by its count (4).
        var pointStart = bytes.Length - 24;
        var segmentStart = pointStart - 4 - 36;

        var badPoint = (byte[])bytes.Clone();
        badPoint[pointStart + 18] = 1;
        var badSegment = (byte[])bytes.Clone();
        badSegment[segmentStart + 31] = 1;
        var badFlags = (byte[])bytes.Clone();
        badFlags[segmentStart + 30] = 0x04;

        Assert.Contains("point 0 reserved", Assert.Throws<InvalidDataException>(() => Read(badPoint)).Message);
        Assert.Contains("segment 0 reserved", Assert.Throws<InvalidDataException>(() => Read(badSegment)).Message);
        Assert.Contains("segment 0 flags", Assert.Throws<InvalidDataException>(() => Read(badFlags)).Message);
    }

    private static CollisionTriangleMesh Read(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return CollisionTriangleMeshFormat.Read(stream, "layout.collisionMesh");
    }
}
