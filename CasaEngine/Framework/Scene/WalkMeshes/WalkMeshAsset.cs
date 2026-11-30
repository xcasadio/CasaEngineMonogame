using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.WalkMeshes;

/// <summary>The world axis a walk mesh treats as vertical.</summary>
public enum WalkMeshUpAxis
{
    X,
    Y,
    Z,
}

/// <summary>
/// The vertex order of the triangles of a walk mesh, seen from the positive side of the up axis in a right-handed frame:
/// a counter-clockwise triangle has its geometric normal (v1 - v0) x (v2 - v0) on the positive side of the up axis.
/// </summary>
public enum WalkMeshWinding
{
    Ccw,
    Cw,
}

/// <summary>
/// One triangle of a <see cref="WalkMeshAsset"/>. The edges are v0 to v1 (edge 0), v1 to v2 (edge 1) and v2 to v0 (edge 2);
/// <see cref="Neighbor0"/>, <see cref="Neighbor1"/> and <see cref="Neighbor2"/> are the indices, in the triangle array, of the
/// triangle across each edge, or <see cref="NoNeighbor"/> for a wall.
/// </summary>
public readonly struct WalkMeshTriangle
{
    /// <summary>Neighbor value of an edge that has no triangle behind it: a wall.</summary>
    public const int NoNeighbor = -1;

    public WalkMeshTriangle(
        int vertex0, int vertex1, int vertex2, int neighbor0, int neighbor1, int neighbor2, int id, int flags)
    {
        Vertex0 = vertex0;
        Vertex1 = vertex1;
        Vertex2 = vertex2;
        Neighbor0 = neighbor0;
        Neighbor1 = neighbor1;
        Neighbor2 = neighbor2;
        Id = id;
        Flags = flags;
    }

    /// <summary>Index of the first vertex, in the vertex array.</summary>
    public int Vertex0 { get; }

    public int Vertex1 { get; }

    public int Vertex2 { get; }

    /// <summary>Triangle index across the edge v0 to v1, or <see cref="NoNeighbor"/>.</summary>
    public int Neighbor0 { get; }

    /// <summary>Triangle index across the edge v1 to v2, or <see cref="NoNeighbor"/>.</summary>
    public int Neighbor1 { get; }

    /// <summary>Triangle index across the edge v2 to v0, or <see cref="NoNeighbor"/>.</summary>
    public int Neighbor2 { get; }

    /// <summary>Identifier given by the asset, at least 0 and unique among the triangles. Not an index.</summary>
    public int Id { get; }

    /// <summary>Free integer flags given by the asset, 0 when absent. The engine gives them no meaning.</summary>
    public int Flags { get; }

    /// <summary>Gets the vertex index of corner 0, 1 or 2.</summary>
    public int GetVertex(int corner) => corner switch
    {
        0 => Vertex0,
        1 => Vertex1,
        2 => Vertex2,
        _ => throw new ArgumentOutOfRangeException(nameof(corner)),
    };

    /// <summary>Gets the neighbor across edge 0, 1 or 2.</summary>
    public int GetNeighbor(int edge) => edge switch
    {
        0 => Neighbor0,
        1 => Neighbor1,
        2 => Neighbor2,
        _ => throw new ArgumentOutOfRangeException(nameof(edge)),
    };
}

/// <summary>
/// A segment of a <see cref="WalkMeshAsset"/> that a game can use as a trigger line. It has no collision effect of its own.
/// </summary>
public sealed class WalkMeshSegment
{
    public WalkMeshSegment(
        int id, Vector3 start, Vector3 end, string kind, bool active, bool noSlide, IReadOnlyDictionary<string, string> properties)
    {
        Id = id;
        Start = start;
        End = end;
        Kind = kind;
        Active = active;
        NoSlide = noSlide;
        Properties = properties;
    }

    /// <summary>Identifier given by the asset, at least 0 and unique among the segments.</summary>
    public int Id { get; }

    public Vector3 Start { get; }

    public Vector3 End { get; }

    /// <summary>Free text chosen by the game, empty when absent.</summary>
    public string Kind { get; }

    /// <summary>True when the segment is evaluated once loaded. True when absent.</summary>
    public bool Active { get; }

    /// <summary>True when the segment must not let a walker slide along it. False when absent.</summary>
    public bool NoSlide { get; }

    public IReadOnlyDictionary<string, string> Properties { get; }
}

/// <summary>A named position of a <see cref="WalkMeshAsset"/>: data for the game, with no collision effect.</summary>
public sealed class WalkMeshPoint
{
    public WalkMeshPoint(int id, Vector3 position, string kind, IReadOnlyDictionary<string, string> properties)
    {
        Id = id;
        Position = position;
        Kind = kind;
        Properties = properties;
    }

    /// <summary>Identifier given by the asset, at least 0 and unique among the points.</summary>
    public int Id { get; }

    public Vector3 Position { get; }

    /// <summary>Free text chosen by the game, empty when absent.</summary>
    public string Kind { get; }

    public IReadOnlyDictionary<string, string> Properties { get; }
}

/// <summary>
/// A <c>.walkmesh</c> asset: a walking surface made of triangles joined by their edges, where an edge with no neighbor is a
/// wall. Its asset type is <c>walkmesh</c>, inferred from the extension.
/// <para/>
/// JSON: <c>up_axis</c> (<c>x</c>, <c>y</c> or <c>z</c>, required); <c>winding</c> (<c>ccw</c>, the default, or <c>cw</c>), the
/// vertex order that every triangle must have, seen from the positive side of the up axis in a right-handed frame;
/// <c>vertices</c> ([x, y, z], at least one); <c>triangles</c> (at least one), each with <c>indices</c> (three distinct vertex
/// indices), <c>neighbors</c> (three triangle indices, across the edges v0-v1, v1-v2 and v2-v0, -1 for a wall), <c>id</c>
/// (integer from 0, unique) and optionally <c>flags</c> (integer, 0 by default); optional <c>segments</c>, each with
/// <c>start</c> and <c>end</c> ([x, y, z], different), <c>id</c> (integer from 0, unique among the segments), optionally
/// <c>kind</c> (text), <c>active</c> (boolean, true by default), <c>no_slide</c> (boolean, false by default) and
/// <c>properties</c> (text to text); optional <c>points</c>, each with <c>position</c>, <c>id</c> (unique among the points),
/// optionally <c>kind</c> and <c>properties</c>.
/// <para/>
/// Validation: neighbors are in range, are not the triangle itself, share the edge that points at them and point back at the
/// triangle, across the edge in the opposite direction; no triangle is degenerate or vertical; every triangle has the declared
/// winding. Every invalid field is reported by an <see cref="InvalidDataException"/> that names the asset, the triangle,
/// segment or point index when there is one, and the field.
/// </summary>
public sealed class WalkMeshAsset
{
    /// <summary>A triangle whose normal has a component along the up axis below this fraction of its length is vertical.</summary>
    public const double VerticalTolerance = 1e-5;

    private readonly Vector3[] _vertices;
    private readonly WalkMeshTriangle[] _triangles;
    private readonly WalkMeshSegment[] _segments;
    private readonly WalkMeshPoint[] _points;

    private WalkMeshAsset(
        string name, WalkMeshUpAxis upAxis, WalkMeshWinding winding,
        Vector3[] vertices, WalkMeshTriangle[] triangles, WalkMeshSegment[] segments, WalkMeshPoint[] points)
    {
        Name = name;
        UpAxis = upAxis;
        Winding = winding;
        _vertices = vertices;
        _triangles = triangles;
        _segments = segments;
        _points = points;
    }

    /// <summary>Name of the asset, as given to <see cref="Parse"/>: its file path when loaded from a file.</summary>
    public string Name { get; }

    public WalkMeshUpAxis UpAxis { get; }

    public WalkMeshWinding Winding { get; }

    public ReadOnlySpan<Vector3> Vertices => _vertices;

    /// <summary>The triangles, in the order of the asset. At least one.</summary>
    public ReadOnlySpan<WalkMeshTriangle> Triangles => _triangles;

    public ReadOnlySpan<WalkMeshSegment> Segments => _segments;

    public ReadOnlySpan<WalkMeshPoint> Points => _points;

    /// <summary>Reads the walk mesh file <paramref name="fileName"/>.</summary>
    public static WalkMeshAsset Load(string fileName)
        => Parse(File.ReadAllText(fileName), fileName);

    /// <summary>Reads a walk mesh from its JSON text. <paramref name="name"/> names the asset in errors.</summary>
    public static WalkMeshAsset Parse(string json, string name)
    {
        JObject root;
        try
        {
            root = JObject.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Walk mesh '{name}': invalid JSON. {exception.Message}", exception);
        }

        var upAxisToken = root["up_axis"];
        var upAxisText = upAxisToken is { Type: JTokenType.String } ? upAxisToken.Value<string>() : null;
        var upAxis = upAxisText switch
        {
            "x" => WalkMeshUpAxis.X,
            "y" => WalkMeshUpAxis.Y,
            "z" => WalkMeshUpAxis.Z,
            _ => throw Invalid(name, null, "up_axis", upAxisToken == null ? "missing" : $"{upAxisToken} is not \"x\", \"y\" or \"z\""),
        };

        var winding = WalkMeshWinding.Ccw;
        var windingToken = root["winding"];
        if (windingToken != null)
        {
            var text = windingToken.Type == JTokenType.String ? windingToken.Value<string>() : null;
            winding = text switch
            {
                "ccw" => WalkMeshWinding.Ccw,
                "cw" => WalkMeshWinding.Cw,
                _ => throw Invalid(name, null, "winding", $"{windingToken} is not \"ccw\" or \"cw\""),
            };
        }

        if (root["vertices"] is not JArray vertexArray || vertexArray.Count == 0)
        {
            throw Invalid(name, null, "vertices", "missing or empty");
        }

        var vertices = new Vector3[vertexArray.Count];
        for (var i = 0; i < vertices.Length; i++)
        {
            vertices[i] = ReadVector(vertexArray[i], name, $"vertex {i}", "position");
        }

        if (root["triangles"] is not JArray triangleArray || triangleArray.Count == 0)
        {
            throw Invalid(name, null, "triangles", "missing or empty");
        }

        var triangles = new WalkMeshTriangle[triangleArray.Count];
        var triangleIds = new HashSet<int>();
        for (var i = 0; i < triangles.Length; i++)
        {
            var element = triangleArray[i] as JObject
                ?? throw Invalid(name, $"triangle {i}", "triangle", "is not an object");
            triangles[i] = ReadTriangle(element, name, i, vertices, upAxis, winding);
            if (!triangleIds.Add(triangles[i].Id))
            {
                throw Invalid(name, $"triangle {i}", "id", $"{triangles[i].Id} is already used by another triangle");
            }
        }

        CheckNeighbors(triangles, name);

        var segments = ReadSegments(root, name);
        var points = ReadPoints(root, name);

        return new WalkMeshAsset(name, upAxis, winding, vertices, triangles, segments, points);
    }

    private static WalkMeshTriangle ReadTriangle(
        JObject element, string name, int index, Vector3[] vertices, WalkMeshUpAxis upAxis, WalkMeshWinding winding)
    {
        var where = $"triangle {index}";
        var indices = ReadIntegers(element["indices"], 3, name, where, "indices");
        var neighbors = ReadIntegers(element["neighbors"], 3, name, where, "neighbors");

        for (var corner = 0; corner < 3; corner++)
        {
            if (indices[corner] < 0 || indices[corner] >= vertices.Length)
            {
                throw Invalid(name, where, "indices",
                    $"{indices[corner]} is outside the {vertices.Length} vertices");
            }
        }

        if (indices[0] == indices[1] || indices[1] == indices[2] || indices[0] == indices[2])
        {
            throw Invalid(name, where, "indices", "a triangle must use three different vertices");
        }

        //  The upper bound of a neighbor is checked by CheckNeighbors, which knows the final triangle count.
        for (var edge = 0; edge < 3; edge++)
        {
            if (neighbors[edge] < WalkMeshTriangle.NoNeighbor)
            {
                throw Invalid(name, where, "neighbors", $"{neighbors[edge]} is not a triangle index or -1");
            }
        }

        var idToken = element["id"];
        if (idToken == null || idToken.Type != JTokenType.Integer)
        {
            throw Invalid(name, where, "id", "missing or not an integer");
        }

        var id = idToken.Value<long>();
        if (id < 0 || id > int.MaxValue)
        {
            throw Invalid(name, where, "id", $"{id} is out of range, it must be at least 0");
        }

        var flags = 0;
        var flagsToken = element["flags"];
        if (flagsToken != null)
        {
            if (flagsToken.Type != JTokenType.Integer)
            {
                throw Invalid(name, where, "flags", "is not an integer");
            }

            var value = flagsToken.Value<long>();
            if (value < int.MinValue || value > int.MaxValue)
            {
                throw Invalid(name, where, "flags", $"{value} is out of range");
            }

            flags = (int)value;
        }

        CheckShape(vertices[indices[0]], vertices[indices[1]], vertices[indices[2]], upAxis, winding, name, where);

        return new WalkMeshTriangle(
            indices[0], indices[1], indices[2], neighbors[0], neighbors[1], neighbors[2], (int)id, flags);
    }

    /// <summary>Rejects a triangle that is degenerate, vertical or wound against the declared order.</summary>
    private static void CheckShape(
        Vector3 a, Vector3 b, Vector3 c, WalkMeshUpAxis upAxis, WalkMeshWinding winding, string name, string where)
    {
        double abx = (double)b.X - a.X, aby = (double)b.Y - a.Y, abz = (double)b.Z - a.Z;
        double acx = (double)c.X - a.X, acy = (double)c.Y - a.Y, acz = (double)c.Z - a.Z;
        var nx = aby * acz - abz * acy;
        var ny = abz * acx - abx * acz;
        var nz = abx * acy - aby * acx;
        var length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        if (!(length > 0.0))
        {
            throw Invalid(name, where, "indices", "the triangle has no area");
        }

        var up = upAxis switch
        {
            WalkMeshUpAxis.X => nx,
            WalkMeshUpAxis.Y => ny,
            _ => nz,
        };

        if (Math.Abs(up) <= VerticalTolerance * length)
        {
            throw Invalid(name, where, "indices", "the triangle is vertical, it has no walking surface along the up axis");
        }

        var counterClockwise = up > 0.0;
        if (counterClockwise != (winding == WalkMeshWinding.Ccw))
        {
            throw Invalid(name, where, "indices",
                $"the triangle is {(counterClockwise ? "counter-clockwise" : "clockwise")} but the mesh declares winding \"{(winding == WalkMeshWinding.Ccw ? "ccw" : "cw")}\"");
        }
    }

    private static void CheckNeighbors(WalkMeshTriangle[] triangles, string name)
    {
        for (var i = 0; i < triangles.Length; i++)
        {
            var triangle = triangles[i];
            var where = $"triangle {i}";
            for (var edge = 0; edge < 3; edge++)
            {
                var neighborIndex = triangle.GetNeighbor(edge);
                if (neighborIndex == WalkMeshTriangle.NoNeighbor)
                {
                    continue;
                }

                if (neighborIndex >= triangles.Length)
                {
                    throw Invalid(name, where, "neighbors",
                        $"edge {edge}: {neighborIndex} is outside the {triangles.Length} triangles");
                }

                if (neighborIndex == i)
                {
                    throw Invalid(name, where, "neighbors", $"edge {edge}: a triangle cannot be its own neighbor");
                }

                var from = triangle.GetVertex(edge);
                var to = triangle.GetVertex((edge + 1) % 3);
                var neighbor = triangles[neighborIndex];
                var neighborEdge = -1;
                for (var other = 0; other < 3; other++)
                {
                    var otherFrom = neighbor.GetVertex(other);
                    var otherTo = neighbor.GetVertex((other + 1) % 3);
                    if ((otherFrom == from && otherTo == to) || (otherFrom == to && otherTo == from))
                    {
                        neighborEdge = other;
                        break;
                    }
                }

                if (neighborEdge < 0)
                {
                    throw Invalid(name, where, "neighbors",
                        $"edge {edge}: triangle {neighborIndex} does not share the edge between vertices {from} and {to}");
                }

                if (neighbor.GetVertex(neighborEdge) == from)
                {
                    throw Invalid(name, where, "neighbors",
                        $"edge {edge}: triangle {neighborIndex} runs along the shared edge in the same direction, the two triangles overlap");
                }

                if (neighbor.GetNeighbor(neighborEdge) != i)
                {
                    throw Invalid(name, where, "neighbors",
                        $"edge {edge}: triangle {neighborIndex} does not point back at this triangle across the shared edge");
                }
            }
        }
    }

    private static WalkMeshSegment[] ReadSegments(JObject root, string name)
    {
        var token = root["segments"];
        if (token == null)
        {
            return [];
        }

        if (token is not JArray array)
        {
            throw Invalid(name, null, "segments", "is not an array");
        }

        var segments = new WalkMeshSegment[array.Count];
        var ids = new HashSet<int>();
        for (var i = 0; i < segments.Length; i++)
        {
            var where = $"segment {i}";
            var element = array[i] as JObject
                ?? throw Invalid(name, where, "segment", "is not an object");

            var start = ReadVector(element["start"], name, where, "start");
            var end = ReadVector(element["end"], name, where, "end");
            double dx = (double)end.X - start.X, dy = (double)end.Y - start.Y, dz = (double)end.Z - start.Z;
            if (dx * dx + dy * dy + dz * dz == 0.0)
            {
                throw Invalid(name, where, "end", "the segment has a length of zero");
            }

            var id = ReadId(element["id"], name, where, ids);
            var kind = ReadKind(element, name, where);
            var active = ReadBool(element["active"], true, name, where, "active");
            var noSlide = ReadBool(element["no_slide"], false, name, where, "no_slide");
            var properties = ReadProperties(element["properties"], name, where);
            segments[i] = new WalkMeshSegment(id, start, end, kind, active, noSlide, properties);
        }

        return segments;
    }

    private static WalkMeshPoint[] ReadPoints(JObject root, string name)
    {
        var token = root["points"];
        if (token == null)
        {
            return [];
        }

        if (token is not JArray array)
        {
            throw Invalid(name, null, "points", "is not an array");
        }

        var points = new WalkMeshPoint[array.Count];
        var ids = new HashSet<int>();
        for (var i = 0; i < points.Length; i++)
        {
            var where = $"point {i}";
            var element = array[i] as JObject
                ?? throw Invalid(name, where, "point", "is not an object");

            var position = ReadVector(element["position"], name, where, "position");
            var id = ReadId(element["id"], name, where, ids);
            var kind = ReadKind(element, name, where);
            var properties = ReadProperties(element["properties"], name, where);
            points[i] = new WalkMeshPoint(id, position, kind, properties);
        }

        return points;
    }

    private static int ReadId(JToken token, string name, string where, HashSet<int> ids)
    {
        if (token == null || token.Type != JTokenType.Integer)
        {
            throw Invalid(name, where, "id", "missing or not an integer");
        }

        var id = token.Value<long>();
        if (id < 0 || id > int.MaxValue)
        {
            throw Invalid(name, where, "id", $"{id} is out of range, it must be at least 0");
        }

        if (!ids.Add((int)id))
        {
            throw Invalid(name, where, "id", $"{id} is already used by another one");
        }

        return (int)id;
    }

    private static string ReadKind(JObject element, string name, string where)
    {
        var token = element["kind"];
        if (token == null)
        {
            return string.Empty;
        }

        if (token.Type != JTokenType.String)
        {
            throw Invalid(name, where, "kind", "is not a string");
        }

        return token.Value<string>() ?? string.Empty;
    }

    private static bool ReadBool(JToken token, bool defaultValue, string name, string where, string field)
    {
        if (token == null)
        {
            return defaultValue;
        }

        if (token.Type != JTokenType.Boolean)
        {
            throw Invalid(name, where, field, "is not true or false");
        }

        return token.Value<bool>();
    }

    private static Dictionary<string, string> ReadProperties(JToken token, string name, string where)
    {
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        if (token == null)
        {
            return properties;
        }

        if (token is not JObject element)
        {
            throw Invalid(name, where, "properties", "is not an object");
        }

        foreach (var property in element.Properties())
        {
            if (property.Value.Type != JTokenType.String)
            {
                throw Invalid(name, where, "properties", $"the value of \"{property.Name}\" is not a string");
            }

            properties[property.Name] = property.Value.Value<string>() ?? string.Empty;
        }

        return properties;
    }

    private static int[] ReadIntegers(JToken token, int length, string name, string where, string field)
    {
        if (token is not JArray array || array.Count != length)
        {
            throw Invalid(name, where, field, $"missing or not an array of {length} integers");
        }

        var values = new int[length];
        for (var i = 0; i < length; i++)
        {
            if (array[i].Type != JTokenType.Integer)
            {
                throw Invalid(name, where, field, $"component {i} is not an integer");
            }

            var value = array[i].Value<long>();
            if (value < int.MinValue || value > int.MaxValue)
            {
                throw Invalid(name, where, field, $"component {i} is out of range");
            }

            values[i] = (int)value;
        }

        return values;
    }

    private static Vector3 ReadVector(JToken token, string name, string where, string field)
    {
        if (token is not JArray array || array.Count != 3)
        {
            throw Invalid(name, where, field, "missing or not an array of 3 numbers");
        }

        var values = new float[3];
        for (var i = 0; i < 3; i++)
        {
            var component = array[i];
            if (component.Type != JTokenType.Float && component.Type != JTokenType.Integer)
            {
                throw Invalid(name, where, field, $"component {i} is not a finite number");
            }

            values[i] = component.Value<float>();
            if (!float.IsFinite(values[i]))
            {
                throw Invalid(name, where, field, $"component {i} is not a finite number");
            }
        }

        return new Vector3(values[0], values[1], values[2]);
    }

    private static InvalidDataException Invalid(string name, string? where, string field, string detail)
        => new(where != null
            ? $"Walk mesh '{name}': {where}: invalid {field}: {detail}."
            : $"Walk mesh '{name}': invalid {field}: {detail}.");
}
