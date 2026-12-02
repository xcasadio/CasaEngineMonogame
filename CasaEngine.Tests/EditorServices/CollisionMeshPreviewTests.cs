using CasaEngine.EditorServices.AssetPreview;
using CasaEngine.EditorServices.Physics;
using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The read-only preview of a collision triangle mesh: classification, information lines and the top-down picture.</summary>
public sealed class CollisionMeshPreviewTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "casa-collision-mesh-preview-" + Guid.NewGuid().ToString("N"));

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

    // A unit square (x and z from 0 to 1), split along its diagonal 0-2: triangle 0 holds the points with x >= z and lies at
    // y = 0, triangle 1 holds those with z >= x, carries the mask 0x80 and rises to y = 1 at its corner 3 (x = 0, z = 1);
    // the four outer edges are walls.
    private static CollisionTriangleMesh Square(Vector3 up) => new(
        new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 1, 1) },
        new[]
        {
            new CollisionMeshTriangle(0, 1, 2, CollisionMeshTriangle.NoNeighbour, CollisionMeshTriangle.NoNeighbour, 1, group: 0),
            new CollisionMeshTriangle(0, 2, 3, 0, CollisionMeshTriangle.NoNeighbour, CollisionMeshTriangle.NoNeighbour, group: 1, mask: 0x80),
        },
        up);

    private string Save(string fileName, CollisionTriangleMesh mesh)
    {
        string path = Path.Combine(_folder, fileName);
        CollisionTriangleMeshWriter.Save(mesh, path);
        return path;
    }

    private static string LineValue(AssetPreviewInfo info, string label)
        => info.Lines.Single(line => line.Label == label).Value;

    // The fill goes from dark to light with the height along the up vector.
    private static int Brightness(WalkMeshPreviewImage image, int x, int y)
    {
        var (r, g, b, _) = image.GetPixel(x, y);
        return r + g + b;
    }

    [Fact]
    public void Classify_CollisionMeshExtensionGivesItsKind_AndAMissingFileHasNone()
    {
        string path = Save("field.collisionMesh", Square(Vector3.Up));

        Assert.Equal(AssetPreviewKind.CollisionMesh, AssetPreviewClassifier.Classify(path));
        Assert.Equal(AssetPreviewKind.None, AssetPreviewClassifier.Classify(Path.Combine(_folder, "missing.collisionMesh")));
    }

    [Fact]
    public void Read_ReportsTheCountsOfAValidCollisionMesh()
    {
        AssetPreviewInfo info = AssetPreviewReader.Read(Save("field.collisionMesh", Square(Vector3.Up)));

        Assert.Equal(AssetPreviewKind.CollisionMesh, info.Kind);
        Assert.Null(info.Problem);
        Assert.Equal("(0, 1, 0)", LineValue(info, "Up"));
        Assert.Equal("4", LineValue(info, "Vertices"));
        Assert.Equal("2 (1 with a mask)", LineValue(info, "Triangles"));
        Assert.Equal("2", LineValue(info, "Groups"));
        Assert.Equal("4", LineValue(info, "Wall edges"));
        Assert.Equal("(0, 0, 0)", LineValue(info, "Bounds min"));
        Assert.Equal("(1, 1, 1)", LineValue(info, "Bounds max"));
        Assert.NotNull(info.WalkMeshImage);
    }

    [Fact]
    public void Read_ReportsAFileThatIsNotACollisionMesh()
    {
        string path = Path.Combine(_folder, "broken.collisionMesh");
        File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4, 5 });

        AssetPreviewInfo info = AssetPreviewReader.Read(path);

        Assert.Equal(AssetPreviewKind.CollisionMesh, info.Kind);
        Assert.NotNull(info.Problem);
        Assert.Null(info.WalkMeshImage);
    }

    [Fact]
    public void Render_UpY_PutsZToTheRightAndXUp_AndTheHigherTriangleLighter()
    {
        WalkMeshPreviewImage image = WalkMeshPreviewRasterizer.Render(Square(Vector3.Up), 100);

        // The square gets 84 pixels (100 minus two margins of 8). Up +Y: z goes right, x goes up, so triangle 1 (z >= x),
        // the higher one, is the bottom right half.
        Assert.Equal((100, 100), (image.Width, image.Height));
        Assert.Equal((WalkMeshPreviewRasterizer.WallEdge.R, WalkMeshPreviewRasterizer.WallEdge.G, WalkMeshPreviewRasterizer.WallEdge.B, (byte)255),
            image.GetPixel(50, 92));
        Assert.Equal((WalkMeshPreviewRasterizer.SharedEdge.R, WalkMeshPreviewRasterizer.SharedEdge.G, WalkMeshPreviewRasterizer.SharedEdge.B, (byte)255),
            image.GetPixel(50, 50));
        Assert.True(Brightness(image, 70, 70) > Brightness(image, 30, 30));
    }

    [Fact]
    public void Render_UpMinusY_SwapsTheAxesToKeepTheHandedness()
    {
        WalkMeshPreviewImage image = WalkMeshPreviewRasterizer.Render(Square(Vector3.Down), 100);

        // Seen from below (up -Y): x goes right and z goes up, so triangle 1 (z >= x) is the top left half, and along -Y it
        // is the lower triangle, so the darker one.
        Assert.True(Brightness(image, 30, 30) < Brightness(image, 70, 70));
    }
}
