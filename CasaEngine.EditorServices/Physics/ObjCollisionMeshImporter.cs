using System.Globalization;
using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Physics;

/// <summary>Result of an OBJ import: the mesh and the name of each group, by group index.</summary>
public sealed class CollisionMeshImportResult
{
    public CollisionMeshImportResult(CollisionTriangleMesh mesh, IReadOnlyList<string> groupNames)
    {
        Mesh = mesh;
        GroupNames = groupNames;
    }

    public CollisionTriangleMesh Mesh { get; }

    /// <summary>Name of group i; an empty name for faces met before any <c>g</c> or <c>o</c> line.</summary>
    public IReadOnlyList<string> GroupNames { get; }
}

/// <summary>
/// Imports a Wavefront OBJ file as a <see cref="CollisionTriangleMesh"/> (decision D14 of the plan).
/// </summary>
/// <remarks>
/// Read lines: <c>v x y z</c>, <c>f a b c</c> (indices may be <c>a/t/n</c> and negative), <c>g name</c>
/// and <c>o name</c> (each distinct name becomes a group, numbered in the order of its first face),
/// <c>usemtl name</c> (the surface tag of the following faces). Every other line is ignored. A face
/// with more than three vertices is an error: the importer takes triangles only. Neighbours are
/// deduced by <see cref="CollisionTriangleMeshNeighbours"/>; masks are 0.
/// </remarks>
public sealed class ObjCollisionMeshImporter
{
    public static bool IsFileSupported(string sourceFilePath)
        => string.Equals(Path.GetExtension(sourceFilePath), ".obj", StringComparison.OrdinalIgnoreCase);

    public CollisionMeshImportResult Import(
        string sourceFilePath,
        Vector3? up = null,
        float tolerance = CollisionTriangleMesh.DefaultTolerance,
        float maxHeightDifference = -1f)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);

        if (!IsFileSupported(sourceFilePath))
        {
            throw new NotSupportedException($"File '{sourceFilePath}' is not a Wavefront OBJ file.");
        }

        using var reader = new StreamReader(sourceFilePath);
        return Import(reader, sourceFilePath, up, tolerance, maxHeightDifference);
    }

    public CollisionMeshImportResult Import(
        TextReader reader,
        string sourceName,
        Vector3? up = null,
        float tolerance = CollisionTriangleMesh.DefaultTolerance,
        float maxHeightDifference = -1f)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var vertices = new List<Vector3>();
        var faces = new List<CollisionMeshTriangle>();
        var groupNames = new List<string>();
        var groupIndices = new Dictionary<string, int>(StringComparer.Ordinal);
        var currentGroupName = string.Empty;
        string currentTag = null;
        var lineNumber = 0;

        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            var commentStart = line.IndexOf('#');
            var content = commentStart >= 0 ? line[..commentStart] : line;
            var parts = content.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
            {
                continue;
            }

            switch (parts[0])
            {
                case "v":
                    if (parts.Length < 4)
                    {
                        throw Error(sourceName, lineNumber, "a vertex needs three coordinates");
                    }

                    vertices.Add(new Vector3(ParseFloat(parts[1], sourceName, lineNumber), ParseFloat(parts[2], sourceName, lineNumber), ParseFloat(parts[3], sourceName, lineNumber)));
                    break;

                case "g":
                case "o":
                    currentGroupName = parts.Length > 1 ? string.Join(' ', parts, 1, parts.Length - 1) : string.Empty;
                    break;

                case "usemtl":
                    currentTag = parts.Length > 1 ? string.Join(' ', parts, 1, parts.Length - 1) : null;
                    break;

                case "f":
                    if (parts.Length != 4)
                    {
                        throw Error(sourceName, lineNumber, $"a face has {parts.Length - 1} vertices, the importer takes triangles only");
                    }

                    if (!groupIndices.TryGetValue(currentGroupName, out var group))
                    {
                        group = groupNames.Count;
                        groupIndices.Add(currentGroupName, group);
                        groupNames.Add(currentGroupName);
                    }

                    faces.Add(new CollisionMeshTriangle(
                        ParseIndex(parts[1], vertices.Count, sourceName, lineNumber),
                        ParseIndex(parts[2], vertices.Count, sourceName, lineNumber),
                        ParseIndex(parts[3], vertices.Count, sourceName, lineNumber),
                        group: group,
                        surfaceTag: currentTag));
                    break;
            }
        }

        try
        {
            var triangles = CollisionTriangleMeshNeighbours.Compute(vertices, faces, up, tolerance, maxHeightDifference);
            return new CollisionMeshImportResult(new CollisionTriangleMesh(vertices, triangles, up, tolerance), groupNames);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"OBJ file '{sourceName}': {exception.Message}", exception);
        }
    }

    private static float ParseFloat(string text, string sourceName, int lineNumber)
    {
        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            throw Error(sourceName, lineNumber, $"'{text}' is not a number");
        }

        return value;
    }

    private static int ParseIndex(string text, int vertexCount, string sourceName, int lineNumber)
    {
        var slash = text.IndexOf('/');
        var indexText = slash >= 0 ? text[..slash] : text;

        if (!int.TryParse(indexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) || index == 0)
        {
            throw Error(sourceName, lineNumber, $"'{text}' is not a vertex index");
        }

        var resolved = index > 0 ? index - 1 : vertexCount + index;

        if (resolved < 0 || resolved >= vertexCount)
        {
            throw Error(sourceName, lineNumber, $"vertex index {index} is out of range");
        }

        return resolved;
    }

    private static InvalidDataException Error(string sourceName, int lineNumber, string detail)
        => new($"OBJ file '{sourceName}', line {lineNumber}: {detail}.");
}
