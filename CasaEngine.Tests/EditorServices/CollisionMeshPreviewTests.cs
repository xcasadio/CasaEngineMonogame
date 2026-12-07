using CasaEngine.EditorServices.AssetPreview;
using CasaEngine.EditorServices.Physics;
using CasaEngine.Engine.Physics;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The read-only preview of a collision mesh asset: classification, information lines and the top-down picture.</summary>
public sealed class CollisionMeshPreviewTests : IDisposable
{
    //  A unit square on the ground (up axis Z), split along its diagonal 0-2: the bottom and right edges belong to the
    //  first triangle, the top and left edges to the second one; the four outer edges are walls. Three segments, one point.
    private static readonly CollisionTriangleMesh Square = TriangleMeshTestData.Build(
        Vector3.UnitZ,
        [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)],
        TriangleMeshTestData.SquareTriangles,
        flags: [0u, 4u],
        segments:
        [
            new CollisionMeshSegment(1, new Vector3(0.25f, 0.1f, 0f), new Vector3(0.75f, 0.1f, 0f)),
            new CollisionMeshSegment(2, new Vector3(0.25f, 0.2f, 0f), new Vector3(0.75f, 0.2f, 0f), noSlide: true),
            new CollisionMeshSegment(3, new Vector3(0.25f, 0.3f, 0f), new Vector3(0.75f, 0.3f, 0f), active: false),
        ],
        points: [new CollisionMeshPoint(5, new Vector3(0.2f, 0.8f, 0f))]);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "casa-collisionmesh-preview-" + Guid.NewGuid().ToString("N"));

    public CollisionMeshPreviewTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // A temp folder left behind is harmless.
        }
    }

    private string Write(string fileName, CollisionTriangleMesh mesh)
    {
        string path = Path.Combine(_folder, fileName);
        CollisionTriangleMeshWriter.Save(mesh, path);
        return path;
    }

    private string WriteText(string fileName, string text)
    {
        string path = Path.Combine(_folder, fileName);
        File.WriteAllText(path, text);
        return path;
    }

    private static string LineValue(AssetPreviewInfo info, string label)
        => info.Lines.Single(line => line.Label == label).Value;

    private static void AssertPixel(CollisionMeshPreviewImage image, int x, int y, Microsoft.Xna.Framework.Color expected)
    {
        var (r, g, b, a) = image.GetPixel(x, y);
        Assert.Equal((expected.R, expected.G, expected.B, expected.A), (r, g, b, a));
    }

    [Fact]
    public void Classify_CollisionMeshExtensionGivesItsKind_AndAMissingFileHasNone()
    {
        string path = Write("field.collisionMesh", Square);

        Assert.Equal(AssetPreviewKind.CollisionMesh, AssetPreviewClassifier.Classify(path));
        Assert.Equal(AssetPreviewKind.CollisionMesh, AssetPreviewClassifier.Classify(Write("UPPER.COLLISIONMESH", Square)));
        Assert.Equal(AssetPreviewKind.None, AssetPreviewClassifier.Classify(Path.Combine(_folder, "missing.collisionMesh")));
        Assert.NotEqual(AssetPreviewKind.CollisionMesh, AssetPreviewClassifier.Classify(WriteText("old.walkmesh", "{}")));
    }

    [Fact]
    public void Read_ReportsTheCountsOfAValidCollisionMesh()
    {
        AssetPreviewInfo info = AssetPreviewReader.Read(Write("field.collisionMesh", Square));

        Assert.Equal(AssetPreviewKind.CollisionMesh, info.Kind);
        Assert.Null(info.Problem);
        Assert.Equal("+z", LineValue(info, "Up axis"));
        Assert.DoesNotContain(info.Lines, line => line.Label == "Winding");
        Assert.Equal("4", LineValue(info, "Vertices"));
        Assert.Equal("2 (1 groups, 1 with flags)", LineValue(info, "Triangles"));
        Assert.Equal("4", LineValue(info, "Wall edges"));
        Assert.Equal("3 (1 inactive, 1 without slide)", LineValue(info, "Segments"));
        Assert.Equal("1", LineValue(info, "Points"));
        Assert.Equal("(0, 0, 0)", LineValue(info, "Bounds min"));
        Assert.Equal("(1, 1, 0)", LineValue(info, "Bounds max"));
        Assert.NotNull(info.CollisionMeshImage);
    }

    [Fact]
    public void Render_DrawsTrianglesWallsSharedEdgeSegmentsAndPoints_WithTheSecondAxisUp()
    {
        CollisionMeshPreviewImage image = CollisionMeshPreviewRasterizer.Render(Square, 100);

        // The unit square gets 84 pixels (100 minus two margins of 8): (0, 0) is the bottom left, (1, 1) the top right.
        Assert.Equal(100, image.Width);
        Assert.Equal(100, image.Height);
        Assert.Equal(image.Width * image.Height * 4, image.Rgba.Length);
        AssertPixel(image, 2, 2, CollisionMeshPreviewRasterizer.Background);
        AssertPixel(image, 50, 92, CollisionMeshPreviewRasterizer.WallEdge);
        AssertPixel(image, 50, 8, CollisionMeshPreviewRasterizer.WallEdge);
        AssertPixel(image, 8, 50, CollisionMeshPreviewRasterizer.WallEdge);
        AssertPixel(image, 92, 50, CollisionMeshPreviewRasterizer.WallEdge);
        AssertPixel(image, 50, 50, CollisionMeshPreviewRasterizer.SharedEdge);
        AssertPixel(image, 50, 84, CollisionMeshPreviewRasterizer.ActiveSegment);
        AssertPixel(image, 50, 75, CollisionMeshPreviewRasterizer.NoSlideSegment);
        AssertPixel(image, 50, 67, CollisionMeshPreviewRasterizer.InactiveSegment);
        AssertPixel(image, 25, 25, CollisionMeshPreviewRasterizer.PointColor);

        // A triangle interior, away from every line, is filled with neither the background nor a line colour.
        var (r, g, b, _) = image.GetPixel(70, 60);
        Assert.NotEqual((CollisionMeshPreviewRasterizer.Background.R, CollisionMeshPreviewRasterizer.Background.G, CollisionMeshPreviewRasterizer.Background.B), (r, g, b));
    }

    [Fact]
    public void Render_IsDeterministic()
    {
        Assert.Equal(CollisionMeshPreviewRasterizer.Render(Square, 128).Rgba, CollisionMeshPreviewRasterizer.Render(Square, 128).Rgba);
    }

    [Fact]
    public void Render_KeepsTheProportionsOfTheMesh()
    {
        var rectangle = TriangleMeshTestData.BuildZUp([new(0, 0, 0), new(2, 0, 0), new(2, 1, 0), new(0, 1, 0)], TriangleMeshTestData.SquareTriangles);

        CollisionMeshPreviewImage image = CollisionMeshPreviewRasterizer.Render(rectangle, 100);

        Assert.Equal(100, image.Width);
        Assert.Equal(8 + 42 + 8, image.Height);
    }

    [Fact]
    public void Render_UsesTheHorizontalAxesOfTheMesh()
    {
        // Up axis Y: the horizontal axes are X (right) and Z (up) of the mesh. A 1 (X) by 2 (Z) rectangle is twice as high as wide.
        var flatOnXz = TriangleMeshTestData.Build(
            Vector3.UnitY,
            [new(0, 0, 0), new(1, 0, 0), new(1, 0, 2), new(0, 0, 2)],
            [[0, 2, 1, 1, -1, -1], [0, 3, 2, -1, -1, 0]]);

        CollisionMeshPreviewImage image = CollisionMeshPreviewRasterizer.Render(flatOnXz, 100);

        Assert.Equal(100, image.Width);
        Assert.Equal(58, image.Height);
    }

    [Fact]
    public void Render_ShowsTheUpperFloorOfStackedFloors()
    {
        // Two squares one above the other (z 5 and z 0), the upper one listed first: the upper one must win.
        var stacked = TriangleMeshTestData.BuildZUp(
            [new(0, 0, 5), new(1, 0, 5), new(1, 1, 5), new(0, 1, 5), new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)],
            [[0, 1, 2, -1, -1, 1], [0, 2, 3, 0, -1, -1], [4, 5, 6, -1, -1, 3], [4, 6, 7, 2, -1, -1]]);

        CollisionMeshPreviewImage image = CollisionMeshPreviewRasterizer.Render(stacked, 100);

        // The upper floor is the lightest fill, at the top of the height range.
        var (r, g, b, _) = image.GetPixel(70, 60);
        Assert.Equal((150, 190, 215), (r, g, b));
    }

    [Fact]
    public void Read_InvalidCollisionMeshKeepsTheKindAndReportsTheProblem()
    {
        string good = Write("good.collisionMesh", Square);
        byte[] bytes = File.ReadAllBytes(good);
        bytes[4] = 3;
        string path = Path.Combine(_folder, "broken.collisionMesh");
        File.WriteAllBytes(path, bytes);

        AssetPreviewInfo info = AssetPreviewReader.Read(path);

        Assert.Equal(AssetPreviewKind.CollisionMesh, info.Kind);
        Assert.Null(info.CollisionMeshImage);
        Assert.NotNull(info.Problem);
        Assert.Contains("broken.collisionMesh", info.Problem);
        Assert.Contains("version", info.Problem);
    }

    [Fact]
    public void Read_ATruncatedFileReportsTheProblem()
    {
        AssetPreviewInfo info = AssetPreviewReader.Read(WriteText("text.collisionMesh", "not a mesh"));

        Assert.Equal(AssetPreviewKind.CollisionMesh, info.Kind);
        Assert.Null(info.CollisionMeshImage);
        Assert.Contains("header", info.Problem);
    }

    [Fact]
    public void Render_RefusesASideThatCannotHoldTheMargins()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CollisionMeshPreviewRasterizer.Render(Square, CollisionMeshPreviewRasterizer.MinSide - 1));
        Assert.Throws<ArgumentNullException>(() => CollisionMeshPreviewRasterizer.Render(null!, 100));
    }
}
