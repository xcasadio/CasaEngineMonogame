using System.Buffers.Binary;
using System.Text;
using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>
/// Binary format of a <see cref="CollisionTriangleMesh"/> (extension <c>.collisionMesh</c>, ADR-0166, ADR-0282).
/// Reading validates every field and throws an <see cref="InvalidDataException"/> naming the file and
/// the field; the mesh itself is then validated by its constructor. Versions 1 and 2 are read; version 2 is written.
/// </summary>
/// <remarks>
/// Little-endian layout, version 2:
/// <list type="bullet">
/// <item><description>header, 28 bytes: magic <c>CTRM</c>; version u16 (2); flags u16 (0); up axis u8 (0 +X, 1 -X, 2 +Y, 3 -Y, 4 +Z, 5 -Z); 3 reserved bytes (0); tolerance f32; vertex count u32; triangle count u32; string count u32;</description></item>
/// <item><description>string table: for each string, a u16 byte length then that many UTF-8 bytes. The strings are the surface tags of the triangles and the kinds, property names and property values of the segments and the points, each stored once, in the order of their first use. A string index is a u16, 0xFFFF meaning none;</description></item>
/// <item><description>vertices: 3 f32 each, in world space;</description></item>
/// <item><description>triangles, 36 bytes each: 3 vertex indices i32; 3 neighbour indices i32 (-1 = none); group i32; mask u8; reserved u8 (0); surface tag string index u16; flags u32. The identifier of a triangle is its index;</description></item>
/// <item><description>segments: a count u32, then for each segment a 36-byte record, id i32 (at least 0, unique); start 3 f32; end 3 f32 (different from start); kind string index u16 (none = empty); flags u8 (bit 0 active, bit 1 no slide, the others 0); reserved u8 (0); property count u32; followed by that many properties of 4 bytes, name string index u16 and value string index u16, in the order of the segment, a name at most once;</description></item>
/// <item><description>points: a count u32, then for each point a 24-byte record, id i32 (at least 0, unique); position 3 f32; kind string index u16 (none = empty); reserved u16 (0); property count u32; followed by its properties like a segment.</description></item>
/// </list>
/// Nothing may follow the last point. Version 1 has the header, the string table (all of them surface tags) and the vertices
/// of version 2, then triangles of 32 bytes (the version 2 record without its flags), and nothing after the last triangle: it has
/// no flags, no segment and no point.
/// </remarks>
public static class CollisionTriangleMeshFormat
{
    public const int HeaderSize = 28;
    public const int VertexSize = 12;

    /// <summary>Size of a triangle record of the current version.</summary>
    public const int TriangleSize = 36;

    /// <summary>Size of a triangle record of version 1.</summary>
    public const int TriangleSizeVersion1 = 32;

    /// <summary>Size of the fixed part of a segment record.</summary>
    public const int SegmentSize = 36;

    /// <summary>Size of the fixed part of a point record.</summary>
    public const int PointSize = 24;

    /// <summary>Size of a property: the string index of its name and the one of its value.</summary>
    public const int PropertySize = 4;

    /// <summary>The version written.</summary>
    public const ushort FormatVersion = 2;

    /// <summary>The oldest version read.</summary>
    public const ushort OldestVersion = 1;

    /// <summary>String index meaning no string.</summary>
    public const ushort NoSurfaceTag = 0xFFFF;

    private const byte ActiveBit = 1;
    private const byte NoSlideBit = 2;

    /// <summary>Magic of the format: <c>CTRM</c>.</summary>
    public static ReadOnlySpan<byte> Magic => "CTRM"u8;

    /// <summary>Reads and validates the mesh stored in <paramref name="fileName"/>.</summary>
    public static CollisionTriangleMesh Load(string fileName)
    {
        using var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Read(stream, fileName);
    }

    /// <summary>Reads and validates a mesh from <paramref name="stream"/>, positioned at its start. <paramref name="fileName"/> names it in errors.</summary>
    public static CollisionTriangleMesh Read(Stream stream, string fileName)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var start = stream.Position;
        var remaining = stream.Length - start;
        Span<byte> header = stackalloc byte[HeaderSize];

        if (!TryReadExactly(stream, header))
        {
            throw Error(fileName, "header", $"the file is {remaining} bytes long, the header needs {HeaderSize}");
        }

        remaining -= HeaderSize;

        if (!header[..4].SequenceEqual(Magic))
        {
            throw Error(fileName, "magic", "expected 'CTRM'");
        }

        var version = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
        if (version < OldestVersion || version > FormatVersion)
        {
            throw Error(fileName, "version", $"expected {OldestVersion} to {FormatVersion}, found {version}");
        }

        var flags = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
        if (flags != 0)
        {
            throw Error(fileName, "flags", $"reserved, expected 0, found 0x{flags:X4}");
        }

        var upCode = header[8];
        if (upCode > 5)
        {
            throw Error(fileName, "up axis", $"expected 0 to 5, found {upCode}");
        }

        if (header[9] != 0 || header[10] != 0 || header[11] != 0)
        {
            throw Error(fileName, "reserved header bytes", "expected 0");
        }

        var tolerance = BinaryPrimitives.ReadSingleLittleEndian(header[12..]);
        if (!(tolerance > 0f) || !float.IsFinite(tolerance))
        {
            throw Error(fileName, "tolerance", $"expected a strictly positive finite value, found {tolerance}");
        }

        var vertexCount = BinaryPrimitives.ReadUInt32LittleEndian(header[16..]);
        var triangleCount = BinaryPrimitives.ReadUInt32LittleEndian(header[20..]);
        var tagCount = BinaryPrimitives.ReadUInt32LittleEndian(header[24..]);
        var triangleSize = version == 1 ? TriangleSizeVersion1 : TriangleSize;

        if (triangleCount < 1)
        {
            throw Error(fileName, "triangle count", "expected at least 1, found 0");
        }

        if (tagCount >= NoSurfaceTag)
        {
            throw Error(fileName, "string count", $"expected less than {NoSurfaceTag}, found {tagCount}");
        }

        // Every string takes at least its 2-byte length: check the fixed-size sections fit before allocating.
        var minimumBody = (long)tagCount * 2 + (long)vertexCount * VertexSize + (long)triangleCount * triangleSize;
        if (minimumBody > remaining)
        {
            throw Error(fileName, "counts", $"{vertexCount} vertices, {triangleCount} triangles and {tagCount} strings need at least {minimumBody} bytes after the header, the file has {remaining}");
        }

        var tags = new string[tagCount];
        Span<byte> lengthBytes = stackalloc byte[2];
        var utf8 = new UTF8Encoding(false, true);

        for (var i = 0; i < tags.Length; i++)
        {
            if (!TryReadExactly(stream, lengthBytes))
            {
                throw Error(fileName, $"string {i}", "truncated length");
            }

            var length = BinaryPrimitives.ReadUInt16LittleEndian(lengthBytes);
            var bytes = new byte[length];

            if (!TryReadExactly(stream, bytes))
            {
                throw Error(fileName, $"string {i}", $"truncated, expected {length} bytes");
            }

            try
            {
                tags[i] = utf8.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                throw Error(fileName, $"string {i}", "not valid UTF-8");
            }
        }

        var vertices = new Vector3[vertexCount];
        Span<byte> vertexBytes = stackalloc byte[VertexSize];

        for (var i = 0; i < vertices.Length; i++)
        {
            if (!TryReadExactly(stream, vertexBytes))
            {
                throw Error(fileName, $"vertex {i}", "truncated");
            }

            vertices[i] = ReadVector(vertexBytes);
        }

        var triangles = new CollisionMeshTriangle[triangleCount];
        Span<byte> triangleBytes = stackalloc byte[TriangleSize];
        triangleBytes = triangleBytes[..triangleSize];

        for (var i = 0; i < triangles.Length; i++)
        {
            if (!TryReadExactly(stream, triangleBytes))
            {
                throw Error(fileName, $"triangle {i}", "truncated");
            }

            if (triangleBytes[29] != 0)
            {
                throw Error(fileName, $"triangle {i} reserved byte", "expected 0");
            }

            var tagIndex = BinaryPrimitives.ReadUInt16LittleEndian(triangleBytes[30..]);
            if (tagIndex != NoSurfaceTag && tagIndex >= tags.Length)
            {
                throw Error(fileName, $"triangle {i} surface tag", $"index {tagIndex} out of [0, {tags.Length})");
            }

            triangles[i] = new CollisionMeshTriangle(
                BinaryPrimitives.ReadInt32LittleEndian(triangleBytes),
                BinaryPrimitives.ReadInt32LittleEndian(triangleBytes[4..]),
                BinaryPrimitives.ReadInt32LittleEndian(triangleBytes[8..]),
                BinaryPrimitives.ReadInt32LittleEndian(triangleBytes[12..]),
                BinaryPrimitives.ReadInt32LittleEndian(triangleBytes[16..]),
                BinaryPrimitives.ReadInt32LittleEndian(triangleBytes[20..]),
                BinaryPrimitives.ReadInt32LittleEndian(triangleBytes[24..]),
                triangleBytes[28],
                tagIndex == NoSurfaceTag ? null : tags[tagIndex],
                version == 1 ? 0u : BinaryPrimitives.ReadUInt32LittleEndian(triangleBytes[32..]));
        }

        CollisionMeshSegment[] segments = null;
        CollisionMeshPoint[] points = null;

        if (version >= 2)
        {
            segments = ReadSegments(stream, fileName, tags);
            points = ReadPoints(stream, fileName, tags);
        }

        if (stream.ReadByte() >= 0)
        {
            throw Error(fileName, "end of file", version == 1 ? "unexpected data after the last triangle" : "unexpected data after the last point");
        }

        try
        {
            return new CollisionTriangleMesh(vertices, triangles, UpFromCode(upCode), tolerance, segments, points);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Collision mesh '{fileName}': invalid {exception.ParamName ?? "mesh"}: {exception.Message}", exception);
        }
    }

    /// <summary>Code of an up axis in the header (0 +X, 1 -X, 2 +Y, 3 -Y, 4 +Z, 5 -Z).</summary>
    public static byte CodeFromUp(Vector3 up)
    {
        var axis = CollisionTriangleMesh.AxisIndexOf(up);
        var negative = CollisionTriangleMesh.Component(up, axis) < 0f;
        return (byte)(axis * 2 + (negative ? 1 : 0));
    }

    /// <summary>Up axis of a header code.</summary>
    public static Vector3 UpFromCode(byte code) => code switch
    {
        0 => Vector3.UnitX,
        1 => -Vector3.UnitX,
        2 => Vector3.UnitY,
        3 => -Vector3.UnitY,
        4 => Vector3.UnitZ,
        5 => -Vector3.UnitZ,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "An up axis code is 0 to 5."),
    };

    private static CollisionMeshSegment[] ReadSegments(Stream stream, string fileName, string[] strings)
    {
        var count = ReadCount(stream, fileName, "segment count", SegmentSize);
        var segments = new CollisionMeshSegment[count];
        Span<byte> record = stackalloc byte[SegmentSize];

        for (var i = 0; i < segments.Length; i++)
        {
            var where = $"segment {i}";

            if (!TryReadExactly(stream, record))
            {
                throw Error(fileName, where, "truncated");
            }

            var id = BinaryPrimitives.ReadInt32LittleEndian(record);
            if (id < 0)
            {
                throw Error(fileName, $"{where} id", $"expected at least 0, found {id}");
            }

            var kind = ReadString(fileName, $"{where} kind", strings, BinaryPrimitives.ReadUInt16LittleEndian(record[28..]));
            var segmentFlags = record[30];
            if ((segmentFlags & ~(ActiveBit | NoSlideBit)) != 0)
            {
                throw Error(fileName, $"{where} flags", $"only bits 0 and 1 are defined, found 0x{segmentFlags:X2}");
            }

            if (record[31] != 0)
            {
                throw Error(fileName, $"{where} reserved byte", "expected 0");
            }

            var propertyCount = BinaryPrimitives.ReadUInt32LittleEndian(record[32..]);
            var properties = ReadProperties(stream, fileName, where, strings, propertyCount);
            segments[i] = new CollisionMeshSegment(
                id, ReadVector(record[4..]), ReadVector(record[16..]), kind, (segmentFlags & ActiveBit) != 0, (segmentFlags & NoSlideBit) != 0, properties);
        }

        return segments;
    }

    private static CollisionMeshPoint[] ReadPoints(Stream stream, string fileName, string[] strings)
    {
        var count = ReadCount(stream, fileName, "point count", PointSize);
        var points = new CollisionMeshPoint[count];
        Span<byte> record = stackalloc byte[PointSize];

        for (var i = 0; i < points.Length; i++)
        {
            var where = $"point {i}";

            if (!TryReadExactly(stream, record))
            {
                throw Error(fileName, where, "truncated");
            }

            var id = BinaryPrimitives.ReadInt32LittleEndian(record);
            if (id < 0)
            {
                throw Error(fileName, $"{where} id", $"expected at least 0, found {id}");
            }

            var kind = ReadString(fileName, $"{where} kind", strings, BinaryPrimitives.ReadUInt16LittleEndian(record[16..]));
            if (BinaryPrimitives.ReadUInt16LittleEndian(record[18..]) != 0)
            {
                throw Error(fileName, $"{where} reserved bytes", "expected 0");
            }

            var propertyCount = BinaryPrimitives.ReadUInt32LittleEndian(record[20..]);
            var properties = ReadProperties(stream, fileName, where, strings, propertyCount);
            points[i] = new CollisionMeshPoint(id, ReadVector(record[4..]), kind, properties);
        }

        return points;
    }

    private static int ReadCount(Stream stream, string fileName, string field, int recordSize)
    {
        Span<byte> bytes = stackalloc byte[4];

        if (!TryReadExactly(stream, bytes))
        {
            throw Error(fileName, field, "truncated");
        }

        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        var remaining = stream.Length - stream.Position;

        if ((long)count * recordSize > remaining)
        {
            throw Error(fileName, field, $"{count} records of {recordSize} bytes do not fit in the {remaining} bytes left");
        }

        return (int)count;
    }

    private static IReadOnlyDictionary<string, string> ReadProperties(Stream stream, string fileName, string where, string[] strings, uint count)
    {
        if (count == 0)
        {
            return null;
        }

        if ((long)count * PropertySize > stream.Length - stream.Position)
        {
            throw Error(fileName, $"{where} properties", $"{count} properties do not fit in the bytes left");
        }

        var properties = new Dictionary<string, string>((int)count, StringComparer.Ordinal);
        Span<byte> bytes = stackalloc byte[PropertySize];

        for (var i = 0; i < count; i++)
        {
            if (!TryReadExactly(stream, bytes))
            {
                throw Error(fileName, $"{where} property {i}", "truncated");
            }

            var nameIndex = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
            var valueIndex = BinaryPrimitives.ReadUInt16LittleEndian(bytes[2..]);

            if (nameIndex == NoSurfaceTag || valueIndex == NoSurfaceTag)
            {
                throw Error(fileName, $"{where} property {i}", "a property needs a name and a value");
            }

            var name = ReadString(fileName, $"{where} property {i} name", strings, nameIndex);
            var value = ReadString(fileName, $"{where} property {i} value", strings, valueIndex);

            if (!properties.TryAdd(name, value))
            {
                throw Error(fileName, $"{where} property {i} name", $"'{name}' is already used by another property");
            }
        }

        return properties;
    }

    private static string ReadString(string fileName, string field, string[] strings, ushort index)
    {
        if (index == NoSurfaceTag)
        {
            return string.Empty;
        }

        if (index >= strings.Length)
        {
            throw Error(fileName, field, $"string index {index} out of [0, {strings.Length})");
        }

        return strings[index];
    }

    private static Vector3 ReadVector(ReadOnlySpan<byte> bytes) => new(
        BinaryPrimitives.ReadSingleLittleEndian(bytes),
        BinaryPrimitives.ReadSingleLittleEndian(bytes[4..]),
        BinaryPrimitives.ReadSingleLittleEndian(bytes[8..]));

    private static bool TryReadExactly(Stream stream, Span<byte> buffer)
    {
        var read = 0;

        while (read < buffer.Length)
        {
            var count = stream.Read(buffer[read..]);

            if (count == 0)
            {
                return false;
            }

            read += count;
        }

        return true;
    }

    private static InvalidDataException Error(string fileName, string field, string detail)
        => new($"Collision mesh '{fileName}': invalid {field}: {detail}.");
}
