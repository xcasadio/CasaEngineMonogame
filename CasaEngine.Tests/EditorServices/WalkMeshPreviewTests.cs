using CasaEngine.EditorServices.AssetPreview;
using CasaEngine.Framework.Scene.WalkMeshes;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The read-only preview of a walk mesh asset: classification, information lines and the top-down picture.</summary>
public sealed class WalkMeshPreviewTests : IDisposable
{
    //  A unit square on the ground (up axis Z), split along its diagonal 0-2: the bottom and right edges belong to the
    //  first triangle, the top and left edges to the second one; the four outer edges are walls.
    private const string Square =
        "{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]]," +
        "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
        "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11,\"flags\":4}]," +
        "\"segments\":[" +
        "{\"id\":1,\"start\":[0.25,0.1,0],\"end\":[0.75,0.1,0]}," +
        "{\"id\":2,\"start\":[0.25,0.2,0],\"end\":[0.75,0.2,0],\"no_slide\":true}," +
        "{\"id\":3,\"start\":[0.25,0.3,0],\"end\":[0.75,0.3,0],\"active\":false}]," +
        "\"points\":[{\"id\":5,\"position\":[0.2,0.8,0]}]}";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "casa-walkmesh-preview-" + Guid.NewGuid().ToString("N"));

    public WalkMeshPreviewTests()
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

    private string Write(string fileName, string text)
    {
        string path = Path.Combine(_folder, fileName);
        File.WriteAllText(path, text);
        return path;
    }

    private static string LineValue(AssetPreviewInfo info, string label)
        => info.Lines.Single(line => line.Label == label).Value;

    private static void AssertPixel(WalkMeshPreviewImage image, int x, int y, Microsoft.Xna.Framework.Color expected)
    {
        var (r, g, b, a) = image.GetPixel(x, y);
        Assert.Equal((expected.R, expected.G, expected.B, expected.A), (r, g, b, a));
    }

    [Fact]
    public void Classify_WalkMeshExtensionGivesItsKind_AndAMissingFileHasNone()
    {
        string path = Write("field.walkmesh", Square);

        Assert.Equal(AssetPreviewKind.WalkMesh, AssetPreviewClassifier.Classify(path));
        Assert.Equal(AssetPreviewKind.WalkMesh, AssetPreviewClassifier.Classify(Write("UPPER.WALKMESH", Square)));
        Assert.Equal(AssetPreviewKind.None, AssetPreviewClassifier.Classify(Path.Combine(_folder, "missing.walkmesh")));
    }

    [Fact]
    public void Read_ReportsTheCountsOfAValidWalkMesh()
    {
        AssetPreviewInfo info = AssetPreviewReader.Read(Write("field.walkmesh", Square));

        Assert.Equal(AssetPreviewKind.WalkMesh, info.Kind);
        Assert.Null(info.Problem);
        Assert.Equal("z", LineValue(info, "Up axis"));
        Assert.Equal("ccw", LineValue(info, "Winding"));
        Assert.Equal("4", LineValue(info, "Vertices"));
        Assert.Equal("2 (ids 10 to 11, 1 with flags)", LineValue(info, "Triangles"));
        Assert.Equal("4", LineValue(info, "Wall edges"));
        Assert.Equal("3 (1 inactive, 1 without slide)", LineValue(info, "Segments"));
        Assert.Equal("1", LineValue(info, "Points"));
        Assert.Equal("(0, 0, 0)", LineValue(info, "Bounds min"));
        Assert.Equal("(1, 1, 0)", LineValue(info, "Bounds max"));
        Assert.NotNull(info.WalkMeshImage);
    }

    [Fact]
    public void Render_DrawsTrianglesWallsSharedEdgeSegmentsAndPoints_WithTheSecondAxisUp()
    {
        WalkMeshAsset asset = WalkMeshAsset.Parse(Square, "field.walkmesh");

        WalkMeshPreviewImage image = WalkMeshPreviewRasterizer.Render(asset, 100);

        // The unit square gets 84 pixels (100 minus two margins of 8): (0, 0) is the bottom left, (1, 1) the top right.
        Assert.Equal(100, image.Width);
        Assert.Equal(100, image.Height);
        Assert.Equal(image.Width * image.Height * 4, image.Rgba.Length);
        AssertPixel(image, 2, 2, WalkMeshPreviewRasterizer.Background);
        AssertPixel(image, 50, 92, WalkMeshPreviewRasterizer.WallEdge);
        AssertPixel(image, 50, 8, WalkMeshPreviewRasterizer.WallEdge);
        AssertPixel(image, 8, 50, WalkMeshPreviewRasterizer.WallEdge);
        AssertPixel(image, 92, 50, WalkMeshPreviewRasterizer.WallEdge);
        AssertPixel(image, 50, 50, WalkMeshPreviewRasterizer.SharedEdge);
        AssertPixel(image, 50, 84, WalkMeshPreviewRasterizer.ActiveSegment);
        AssertPixel(image, 50, 75, WalkMeshPreviewRasterizer.NoSlideSegment);
        AssertPixel(image, 50, 67, WalkMeshPreviewRasterizer.InactiveSegment);
        AssertPixel(image, 25, 25, WalkMeshPreviewRasterizer.PointColor);

        // A triangle interior, away from every line, is filled with neither the background nor a line colour.
        var (r, g, b, _) = image.GetPixel(70, 60);
        Assert.NotEqual((WalkMeshPreviewRasterizer.Background.R, WalkMeshPreviewRasterizer.Background.G, WalkMeshPreviewRasterizer.Background.B), (r, g, b));
    }

    [Fact]
    public void Render_IsDeterministic()
    {
        WalkMeshAsset asset = WalkMeshAsset.Parse(Square, "field.walkmesh");

        Assert.Equal(WalkMeshPreviewRasterizer.Render(asset, 128).Rgba, WalkMeshPreviewRasterizer.Render(asset, 128).Rgba);
    }

    [Fact]
    public void Render_KeepsTheProportionsOfTheMesh()
    {
        const string rectangle =
            "{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[2,0,0],[2,1,0],[0,1,0]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":0}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":1}]}";

        WalkMeshPreviewImage image = WalkMeshPreviewRasterizer.Render(WalkMeshAsset.Parse(rectangle, "r.walkmesh"), 100);

        Assert.Equal(100, image.Width);
        Assert.Equal(8 + 42 + 8, image.Height);
    }

    [Fact]
    public void Render_UsesTheAxesThatFollowTheUpAxis()
    {
        // Up axis Y: the horizontal axes are Z (right) and X (up). A 2 (Z) by 1 (X) rectangle is twice as wide as it is high.
        const string flatOnXz =
            "{\"up_axis\":\"y\",\"winding\":\"cw\",\"vertices\":[[0,0,0],[1,0,0],[1,0,2],[0,0,2]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":0}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":1}]}";

        WalkMeshPreviewImage image = WalkMeshPreviewRasterizer.Render(WalkMeshAsset.Parse(flatOnXz, "y.walkmesh"), 100);

        Assert.Equal(100, image.Width);
        Assert.Equal(58, image.Height);
    }

    [Fact]
    public void Render_ShowsTheUpperFloorOfStackedFloors()
    {
        // Two squares one above the other (z 5 and z 0), the upper one listed first: the upper one must win.
        const string stacked =
            "{\"up_axis\":\"z\",\"vertices\":[[0,0,5],[1,0,5],[1,1,5],[0,1,5],[0,0,0],[1,0,0],[1,1,0],[0,1,0]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":0}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":1}," +
            "{\"indices\":[4,5,6],\"neighbors\":[-1,-1,3],\"id\":2}," +
            "{\"indices\":[4,6,7],\"neighbors\":[2,-1,-1],\"id\":3}]}";

        WalkMeshPreviewImage image = WalkMeshPreviewRasterizer.Render(WalkMeshAsset.Parse(stacked, "s.walkmesh"), 100);

        // The upper floor is the lightest fill, at the top of the height range.
        var (r, g, b, _) = image.GetPixel(70, 60);
        Assert.Equal((150, 190, 215), (r, g, b));
    }

    [Fact]
    public void Read_InvalidWalkMeshKeepsTheKindAndReportsTheProblem()
    {
        AssetPreviewInfo info = AssetPreviewReader.Read(Write("broken.walkmesh", "{\"up_axis\":\"z\",\"vertices\":[]}"));

        Assert.Equal(AssetPreviewKind.WalkMesh, info.Kind);
        Assert.Null(info.WalkMeshImage);
        Assert.NotNull(info.Problem);
        Assert.Contains("broken.walkmesh", info.Problem);
        Assert.Contains("vertices", info.Problem);
    }

    [Fact]
    public void Read_NotJsonReportsTheProblem()
    {
        AssetPreviewInfo info = AssetPreviewReader.Read(Write("text.walkmesh", "not json"));

        Assert.Equal(AssetPreviewKind.WalkMesh, info.Kind);
        Assert.Null(info.WalkMeshImage);
        Assert.Contains("invalid JSON", info.Problem);
    }

    [Fact]
    public void Render_RefusesASideThatCannotHoldTheMargins()
    {
        WalkMeshAsset asset = WalkMeshAsset.Parse(Square, "field.walkmesh");

        Assert.Throws<ArgumentOutOfRangeException>(() => WalkMeshPreviewRasterizer.Render(asset, WalkMeshPreviewRasterizer.MinSide - 1));
        Assert.Throws<ArgumentNullException>(() => WalkMeshPreviewRasterizer.Render((WalkMeshAsset)null!, 100));
    }
}
