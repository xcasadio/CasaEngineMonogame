using System.Buffers.Binary;
using System.Text;
using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Physics;

/// <summary>
/// Writes a <see cref="CollisionTriangleMesh"/> in the binary format (version 2) read by
/// <see cref="CollisionTriangleMeshFormat"/> (ADR-0166, ADR-0282). Strings (surface tags, kinds, property names and values) are
/// stored once each, in the order of their first use: the surface tags of the triangles, then the kind and the properties of each
/// segment, then of each point. The properties of a segment or a point are written by increasing name, so the same mesh always
/// gives the same bytes.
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

        var strings = new List<string>();
        var indices = new Dictionary<string, ushort>(StringComparer.Ordinal);

        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            Register(mesh.GetTriangle(t).SurfaceTag, strings, indices);
        }

        var segments = mesh.Segments;
        var points = mesh.Points;

        for (var i = 0; i < segments.Length; i++)
        {
            RegisterKind(segments[i].Kind, strings, indices);
            RegisterProperties(segments[i].Properties, strings, indices);
        }

        for (var i = 0; i < points.Length; i++)
        {
            RegisterKind(points[i].Kind, strings, indices);
            RegisterProperties(points[i].Properties, strings, indices);
        }

        Span<byte> header = stackalloc byte[CollisionTriangleMeshFormat.HeaderSize];
        header.Clear();
        CollisionTriangleMeshFormat.Magic.CopyTo(header);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], CollisionTriangleMeshFormat.FormatVersion);
        header[8] = CollisionTriangleMeshFormat.CodeFromUp(mesh.Up);
        BinaryPrimitives.WriteSingleLittleEndian(header[12..], mesh.Tolerance);
        BinaryPrimitives.WriteUInt32LittleEndian(header[16..], (uint)mesh.VertexCount);
        BinaryPrimitives.WriteUInt32LittleEndian(header[20..], (uint)mesh.TriangleCount);
        BinaryPrimitives.WriteUInt32LittleEndian(header[24..], (uint)strings.Count);
        stream.Write(header);

        Span<byte> length = stackalloc byte[2];

        foreach (var text in strings)
        {
            var bytes = Encoding.UTF8.GetBytes(text);

            if (bytes.Length > ushort.MaxValue)
            {
                throw new InvalidOperationException($"A string of a collision mesh is longer than {ushort.MaxValue} UTF-8 bytes.");
            }

            BinaryPrimitives.WriteUInt16LittleEndian(length, (ushort)bytes.Length);
            stream.Write(length);
            stream.Write(bytes);
        }

        Span<byte> vertex = stackalloc byte[CollisionTriangleMeshFormat.VertexSize];

        for (var i = 0; i < mesh.VertexCount; i++)
        {
            WriteVector(vertex, mesh.GetVertex(i));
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
                source.SurfaceTag == null ? CollisionTriangleMeshFormat.NoSurfaceTag : indices[source.SurfaceTag]);
            BinaryPrimitives.WriteUInt32LittleEndian(triangle[32..], source.Flags);
            stream.Write(triangle);
        }

        WriteCount(stream, segments.Length);
        Span<byte> segmentRecord = stackalloc byte[CollisionTriangleMeshFormat.SegmentSize];

        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            segmentRecord.Clear();
            BinaryPrimitives.WriteInt32LittleEndian(segmentRecord, segment.Id);
            WriteVector(segmentRecord[4..], segment.Start);
            WriteVector(segmentRecord[16..], segment.End);
            BinaryPrimitives.WriteUInt16LittleEndian(segmentRecord[28..], KindIndex(segment.Kind, indices));
            segmentRecord[30] = (byte)((segment.Active ? 1 : 0) | (segment.NoSlide ? 2 : 0));
            BinaryPrimitives.WriteUInt32LittleEndian(segmentRecord[32..], (uint)segment.Properties.Count);
            stream.Write(segmentRecord);
            WriteProperties(stream, segment.Properties, indices);
        }

        WriteCount(stream, points.Length);
        Span<byte> pointRecord = stackalloc byte[CollisionTriangleMeshFormat.PointSize];

        for (var i = 0; i < points.Length; i++)
        {
            var point = points[i];
            pointRecord.Clear();
            BinaryPrimitives.WriteInt32LittleEndian(pointRecord, point.Id);
            WriteVector(pointRecord[4..], point.Position);
            BinaryPrimitives.WriteUInt16LittleEndian(pointRecord[16..], KindIndex(point.Kind, indices));
            BinaryPrimitives.WriteUInt32LittleEndian(pointRecord[20..], (uint)point.Properties.Count);
            stream.Write(pointRecord);
            WriteProperties(stream, point.Properties, indices);
        }
    }

    private static void Register(string text, List<string> strings, Dictionary<string, ushort> indices)
    {
        if (text == null || indices.ContainsKey(text))
        {
            return;
        }

        if (strings.Count >= CollisionTriangleMeshFormat.NoSurfaceTag - 1)
        {
            throw new InvalidOperationException($"A collision mesh holds at most {CollisionTriangleMeshFormat.NoSurfaceTag - 1} distinct strings.");
        }

        indices.Add(text, (ushort)strings.Count);
        strings.Add(text);
    }

    // An empty kind is the default of a segment or a point: it is stored as no string.
    private static void RegisterKind(string kind, List<string> strings, Dictionary<string, ushort> indices)
    {
        if (!string.IsNullOrEmpty(kind))
        {
            Register(kind, strings, indices);
        }
    }

    private static void RegisterProperties(IReadOnlyDictionary<string, string> properties, List<string> strings, Dictionary<string, ushort> indices)
    {
        foreach (var name in SortedNames(properties))
        {
            Register(name, strings, indices);
            Register(properties[name], strings, indices);
        }
    }

    private static ushort KindIndex(string kind, Dictionary<string, ushort> indices)
        => string.IsNullOrEmpty(kind) ? CollisionTriangleMeshFormat.NoSurfaceTag : indices[kind];

    private static string[] SortedNames(IReadOnlyDictionary<string, string> properties)
    {
        var names = new string[properties.Count];
        var n = 0;

        foreach (var pair in properties)
        {
            names[n++] = pair.Key;
        }

        Array.Sort(names, StringComparer.Ordinal);
        return names;
    }

    private static void WriteProperties(Stream stream, IReadOnlyDictionary<string, string> properties, Dictionary<string, ushort> indices)
    {
        Span<byte> property = stackalloc byte[CollisionTriangleMeshFormat.PropertySize];

        foreach (var name in SortedNames(properties))
        {
            BinaryPrimitives.WriteUInt16LittleEndian(property, indices[name]);
            BinaryPrimitives.WriteUInt16LittleEndian(property[2..], indices[properties[name]]);
            stream.Write(property);
        }
    }

    private static void WriteCount(Stream stream, int count)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)count);
        stream.Write(bytes);
    }

    private static void WriteVector(Span<byte> bytes, Vector3 v)
    {
        BinaryPrimitives.WriteSingleLittleEndian(bytes, v.X);
        BinaryPrimitives.WriteSingleLittleEndian(bytes[4..], v.Y);
        BinaryPrimitives.WriteSingleLittleEndian(bytes[8..], v.Z);
    }
}
