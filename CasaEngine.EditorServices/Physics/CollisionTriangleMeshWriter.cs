using System.Buffers.Binary;
using System.Text;
using CasaEngine.Engine.Physics;

namespace CasaEngine.EditorServices.Physics;

/// <summary>
/// Writes a <see cref="CollisionTriangleMesh"/> in the binary format read by
/// <see cref="CollisionTriangleMeshFormat"/> (ADR-0166). Surface tags are stored once each, in the
/// order of their first use.
/// </summary>
public static class CollisionTriangleMeshWriter
{
    public static void Save(CollisionTriangleMesh mesh, string fileName)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
        Write(mesh, stream);
    }

    public static void Write(CollisionTriangleMesh mesh, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(stream);

        var tags = new List<string>();
        var tagIndices = new Dictionary<string, ushort>(StringComparer.Ordinal);

        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            var tag = mesh.GetTriangle(t).SurfaceTag;

            if (tag != null && !tagIndices.ContainsKey(tag))
            {
                if (tags.Count >= CollisionTriangleMeshFormat.NoSurfaceTag - 1)
                {
                    throw new InvalidOperationException($"A collision mesh holds at most {CollisionTriangleMeshFormat.NoSurfaceTag - 1} distinct surface tags.");
                }

                tagIndices.Add(tag, (ushort)tags.Count);
                tags.Add(tag);
            }
        }

        Span<byte> header = stackalloc byte[CollisionTriangleMeshFormat.HeaderSize];
        header.Clear();
        CollisionTriangleMeshFormat.Magic.CopyTo(header);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], CollisionTriangleMeshFormat.FormatVersion);
        header[8] = CollisionTriangleMeshFormat.CodeFromUp(mesh.Up);
        BinaryPrimitives.WriteSingleLittleEndian(header[12..], mesh.Tolerance);
        BinaryPrimitives.WriteUInt32LittleEndian(header[16..], (uint)mesh.VertexCount);
        BinaryPrimitives.WriteUInt32LittleEndian(header[20..], (uint)mesh.TriangleCount);
        BinaryPrimitives.WriteUInt32LittleEndian(header[24..], (uint)tags.Count);
        stream.Write(header);

        Span<byte> length = stackalloc byte[2];

        foreach (var tag in tags)
        {
            var bytes = Encoding.UTF8.GetBytes(tag);

            if (bytes.Length > ushort.MaxValue)
            {
                throw new InvalidOperationException($"A surface tag of a collision mesh is longer than {ushort.MaxValue} UTF-8 bytes.");
            }

            BinaryPrimitives.WriteUInt16LittleEndian(length, (ushort)bytes.Length);
            stream.Write(length);
            stream.Write(bytes);
        }

        Span<byte> vertex = stackalloc byte[CollisionTriangleMeshFormat.VertexSize];

        for (var i = 0; i < mesh.VertexCount; i++)
        {
            var v = mesh.GetVertex(i);
            BinaryPrimitives.WriteSingleLittleEndian(vertex, v.X);
            BinaryPrimitives.WriteSingleLittleEndian(vertex[4..], v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(vertex[8..], v.Z);
            stream.Write(vertex);
        }

        Span<byte> triangle = stackalloc byte[CollisionTriangleMeshFormat.TriangleSize];

        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            ref readonly var source = ref mesh.GetTriangle(t);
            triangle.Clear();
            BinaryPrimitives.WriteInt32LittleEndian(triangle, source.Vertex0);
            BinaryPrimitives.WriteInt32LittleEndian(triangle[4..], source.Vertex1);
            BinaryPrimitives.WriteInt32LittleEndian(triangle[8..], source.Vertex2);
            BinaryPrimitives.WriteInt32LittleEndian(triangle[12..], source.Neighbour0);
            BinaryPrimitives.WriteInt32LittleEndian(triangle[16..], source.Neighbour1);
            BinaryPrimitives.WriteInt32LittleEndian(triangle[20..], source.Neighbour2);
            BinaryPrimitives.WriteInt32LittleEndian(triangle[24..], source.Group);
            triangle[28] = source.Mask;
            BinaryPrimitives.WriteUInt16LittleEndian(
                triangle[30..],
                source.SurfaceTag == null ? CollisionTriangleMeshFormat.NoSurfaceTag : tagIndices[source.SurfaceTag]);
            stream.Write(triangle);
        }
    }
}
