using System.Buffers.Binary;
using System.Text;
using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>
/// Binary format of a <see cref="CollisionTriangleMesh"/> (extension <c>.collisionMesh</c>, ADR-0166).
/// Reading validates every field and throws an <see cref="InvalidDataException"/> naming the file and
/// the field; the mesh itself is then validated by its constructor.
/// </summary>
/// <remarks>
/// Little-endian layout, version 1:
/// <list type="bullet">
/// <item><description>header, 28 bytes: magic <c>CTRM</c>; version u16; flags u16 (0); up axis u8 (0 +X, 1 -X, 2 +Y, 3 -Y, 4 +Z, 5 -Z); 3 reserved bytes (0); tolerance f32; vertex count u32; triangle count u32; surface tag count u32;</description></item>
/// <item><description>surface tags: for each, a u16 byte length then that many UTF-8 bytes;</description></item>
/// <item><description>vertices: 3 f32 each, in world space;</description></item>
/// <item><description>triangles, 32 bytes each: 3 vertex indices i32; 3 neighbour indices i32 (-1 = none); group i32; mask u8; reserved u8 (0); surface tag index u16 (0xFFFF = none).</description></item>
/// </list>
/// Nothing may follow the last triangle.
/// </remarks>
public static class CollisionTriangleMeshFormat
{
    public const int HeaderSize = 28;
    public const int VertexSize = 12;
    public const int TriangleSize = 32;
    public const ushort FormatVersion = 1;
    public const ushort NoSurfaceTag = 0xFFFF;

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

        var remaining = stream.Length - stream.Position;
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
        if (version != FormatVersion)
        {
            throw Error(fileName, "version", $"expected {FormatVersion}, found {version}");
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

        if (triangleCount < 1)
        {
            throw Error(fileName, "triangle count", "expected at least 1, found 0");
        }

        if (tagCount >= NoSurfaceTag)
        {
            throw Error(fileName, "surface tag count", $"expected less than {NoSurfaceTag}, found {tagCount}");
        }

        // Every tag takes at least its 2-byte length: check the fixed-size sections fit before allocating.
        var minimumBody = (long)tagCount * 2 + (long)vertexCount * VertexSize + (long)triangleCount * TriangleSize;
        if (minimumBody > remaining)
        {
            throw Error(fileName, "counts", $"{vertexCount} vertices, {triangleCount} triangles and {tagCount} surface tags need at least {minimumBody} bytes after the header, the file has {remaining}");
        }

        var tags = new string[tagCount];
        Span<byte> lengthBytes = stackalloc byte[2];
        var utf8 = new UTF8Encoding(false, true);

        for (var i = 0; i < tags.Length; i++)
        {
            if (!TryReadExactly(stream, lengthBytes))
            {
                throw Error(fileName, $"surface tag {i}", "truncated length");
            }

            var length = BinaryPrimitives.ReadUInt16LittleEndian(lengthBytes);
            var bytes = new byte[length];

            if (!TryReadExactly(stream, bytes))
            {
                throw Error(fileName, $"surface tag {i}", $"truncated, expected {length} bytes");
            }

            try
            {
                tags[i] = utf8.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                throw Error(fileName, $"surface tag {i}", "not valid UTF-8");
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

            vertices[i] = new Vector3(
                BinaryPrimitives.ReadSingleLittleEndian(vertexBytes),
                BinaryPrimitives.ReadSingleLittleEndian(vertexBytes[4..]),
                BinaryPrimitives.ReadSingleLittleEndian(vertexBytes[8..]));
        }

        var triangles = new CollisionMeshTriangle[triangleCount];
        Span<byte> triangleBytes = stackalloc byte[TriangleSize];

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
                tagIndex == NoSurfaceTag ? null : tags[tagIndex]);
        }

        if (stream.ReadByte() >= 0)
        {
            throw Error(fileName, "end of file", "unexpected data after the last triangle");
        }

        try
        {
            return new CollisionTriangleMesh(vertices, triangles, UpFromCode(upCode), tolerance);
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
