using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

public sealed class WalkMeshAssetTests
{
    private const string Name = "meshes/field.walkmesh";

    //  A unit square on the ground, split along its diagonal 0-2. Counter-clockwise seen from +Z.
    private const string SquareVertices = "[[0,0,0],[1,0,0],[1,1,0],[0,1,0]]";

    private const string SquareCcwTriangles =
        "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
        "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]";

    private const string SquareCwTriangles =
        "[{\"indices\":[0,2,1],\"neighbors\":[1,-1,-1],\"id\":10}," +
        "{\"indices\":[0,3,2],\"neighbors\":[-1,-1,0],\"id\":11}]";

    private static string Mesh(
        string up = "z", string? winding = null, string vertices = SquareVertices, string triangles = SquareCcwTriangles,
        string? segments = null, string? points = null)
    {
        var text = $"{{\"up_axis\":\"{up}\"";
        if (winding != null)
        {
            text += $",\"winding\":{winding}";
        }

        text += $",\"vertices\":{vertices},\"triangles\":{triangles}";
        if (segments != null)
        {
            text += $",\"segments\":{segments}";
        }

        if (points != null)
        {
            text += $",\"points\":{points}";
        }

        return text + "}";
    }

    private static WalkMeshAsset Parse(string json) => WalkMeshAsset.Parse(json, Name);

    private static void AssertError(string json, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => Parse(json));
        Assert.Contains(Name, exception.Message);
        Assert.Contains(expected, exception.Message);
    }

    [Fact]
    public void Parse_ReadsACounterClockwiseMesh_AndWindingDefaultsToCcw()
    {
        var asset = Parse(Mesh());

        Assert.Equal(Name, asset.Name);
        Assert.Equal(WalkMeshUpAxis.Z, asset.UpAxis);
        Assert.Equal(WalkMeshWinding.Ccw, asset.Winding);
        Assert.Equal(4, asset.Vertices.Length);
        Assert.Equal(new Vector3(1f, 1f, 0f), asset.Vertices[2]);
        Assert.Equal(2, asset.Triangles.Length);

        var first = asset.Triangles[0];
        Assert.Equal(0, first.Vertex0);
        Assert.Equal(1, first.Vertex1);
        Assert.Equal(2, first.Vertex2);
        Assert.Equal(WalkMeshTriangle.NoNeighbor, first.Neighbor0);
        Assert.Equal(WalkMeshTriangle.NoNeighbor, first.Neighbor1);
        Assert.Equal(1, first.Neighbor2);
        Assert.Equal(10, first.Id);
        Assert.Equal(0, first.Flags);
        Assert.Equal(11, asset.Triangles[1].Id);
        Assert.Equal(0, asset.Segments.Length);
        Assert.Equal(0, asset.Points.Length);
    }

    [Fact]
    public void Parse_ReadsAClockwiseMesh()
    {
        var asset = Parse(Mesh(winding: "\"cw\"", triangles: SquareCwTriangles));

        Assert.Equal(WalkMeshWinding.Cw, asset.Winding);
        Assert.Equal(2, asset.Triangles.Length);
        Assert.Equal(1, asset.Triangles[0].Neighbor0);
    }

    [Fact]
    public void Parse_ReadsAnExplicitCcwWinding()
        => Assert.Equal(WalkMeshWinding.Ccw, Parse(Mesh(winding: "\"ccw\"")).Winding);

    [Theory]
    [InlineData("y", "[[0,0,0],[0,0,1],[1,0,1],[1,0,0]]")]
    [InlineData("x", "[[0,0,0],[0,1,0],[0,1,1],[0,0,1]]")]
    public void Parse_TheUpAxisDecidesWhichSideIsCounterClockwise(string up, string vertices)
    {
        //  (x, y, z) of the square above becomes (y, z, x) for a Y-up mesh and (z, x, y) for an X-up mesh,
        //  a cyclic permutation, so the handedness and the winding are kept.
        var asset = Parse(Mesh(up, vertices: vertices));
        Assert.Equal(up == "y" ? WalkMeshUpAxis.Y : WalkMeshUpAxis.X, asset.UpAxis);

        AssertError(Mesh(up, winding: "\"cw\"", vertices: vertices), "counter-clockwise");
    }

    [Fact]
    public void Parse_ReadsTheFlags()
    {
        var triangles = SquareCcwTriangles.Replace("\"id\":10", "\"id\":10,\"flags\":5");

        Assert.Equal(5, Parse(Mesh(triangles: triangles)).Triangles[0].Flags);
    }

    [Fact]
    public void Parse_ReadsSegmentsWithTheirDefaultsAndTheirOptions()
    {
        var asset = Parse(Mesh(segments:
            "[{\"start\":[0,0,0],\"end\":[1,0,0],\"id\":3}," +
            "{\"start\":[0,1,0],\"end\":[1,1,0],\"id\":4,\"kind\":\"door\",\"active\":false,\"no_slide\":true," +
            "\"properties\":{\"target\":\"a\",\"order\":\"2\"}}]"));

        Assert.Equal(2, asset.Segments.Length);
        var plain = asset.Segments[0];
        Assert.Equal(3, plain.Id);
        Assert.Equal(new Vector3(1f, 0f, 0f), plain.End);
        Assert.Equal(string.Empty, plain.Kind);
        Assert.True(plain.Active);
        Assert.False(plain.NoSlide);
        Assert.Empty(plain.Properties);

        var door = asset.Segments[1];
        Assert.Equal(4, door.Id);
        Assert.Equal(new Vector3(0f, 1f, 0f), door.Start);
        Assert.Equal("door", door.Kind);
        Assert.False(door.Active);
        Assert.True(door.NoSlide);
        Assert.Equal("a", door.Properties["target"]);
        Assert.Equal("2", door.Properties["order"]);
    }

    [Fact]
    public void Parse_ReadsPoints()
    {
        var asset = Parse(Mesh(points:
            "[{\"position\":[0.5,0.25,0],\"id\":1,\"kind\":\"spawn\",\"properties\":{\"facing\":\"north\"}}," +
            "{\"position\":[1,1,0],\"id\":2}]"));

        Assert.Equal(2, asset.Points.Length);
        Assert.Equal(1, asset.Points[0].Id);
        Assert.Equal(new Vector3(0.5f, 0.25f, 0f), asset.Points[0].Position);
        Assert.Equal("spawn", asset.Points[0].Kind);
        Assert.Equal("north", asset.Points[0].Properties["facing"]);
        Assert.Equal(string.Empty, asset.Points[1].Kind);
        Assert.Empty(asset.Points[1].Properties);
    }

    [Fact]
    public void Parse_SegmentsAndPointsHaveTheirOwnIdSpace()
    {
        //  Triangle ids are 10 and 11, a segment and a point may reuse them.
        var asset = Parse(Mesh(
            segments: "[{\"start\":[0,0,0],\"end\":[1,0,0],\"id\":10}]",
            points: "[{\"position\":[0,0,0],\"id\":10}]"));

        Assert.Equal(10, asset.Segments[0].Id);
        Assert.Equal(10, asset.Points[0].Id);
    }

    [Fact]
    public void Parse_InvalidJson_NamesTheAsset()
        => AssertError("{ not json", "invalid JSON");

    [Fact]
    public void Parse_UpAxis_MissingOrUnknown_IsRejected()
    {
        AssertError(Mesh().Replace("\"up_axis\":\"z\",", string.Empty), "invalid up_axis: missing");
        AssertError(Mesh(up: "w"), "invalid up_axis");
        AssertError(Mesh().Replace("\"up_axis\":\"z\"", "\"up_axis\":2"), "invalid up_axis");
    }

    [Fact]
    public void Parse_Winding_Unknown_IsRejected()
    {
        AssertError(Mesh(winding: "\"clockwise\""), "invalid winding");
        AssertError(Mesh(winding: "1"), "invalid winding");
    }

    [Fact]
    public void Parse_Vertices_MissingEmptyOrMalformed_AreRejected()
    {
        AssertError(Mesh(vertices: "[]"), "invalid vertices");
        AssertError(Mesh().Replace("\"vertices\":" + SquareVertices + ",", string.Empty), "invalid vertices");
        AssertError(Mesh(vertices: "[[0,0,0],[1,0],[1,1,0],[0,1,0]]"), "vertex 1: invalid position");
        AssertError(Mesh(vertices: "[[0,0,0],[1,0,0],[1,\"a\",0],[0,1,0]]"), "vertex 2: invalid position");
    }

    [Fact]
    public void Parse_Triangles_MissingOrEmpty_AreRejected()
    {
        AssertError(Mesh(triangles: "[]"), "invalid triangles");
        AssertError(Mesh(triangles: "[1]"), "triangle 0: invalid triangle: is not an object");
    }

    [Fact]
    public void Parse_TriangleIndices_AreValidated()
    {
        AssertError(Mesh(triangles: "[{\"indices\":[0,1],\"neighbors\":[-1,-1,-1],\"id\":1}]"), "triangle 0: invalid indices");
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,4],\"neighbors\":[-1,-1,-1],\"id\":1}]"), "triangle 0: invalid indices: 4 is outside");
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,-1],\"neighbors\":[-1,-1,-1],\"id\":1}]"), "triangle 0: invalid indices");
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,1],\"neighbors\":[-1,-1,-1],\"id\":1}]"), "three different vertices");
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,1.5],\"neighbors\":[-1,-1,-1],\"id\":1}]"), "not an integer");
        AssertError(Mesh(triangles: "[{\"neighbors\":[-1,-1,-1],\"id\":1}]"), "triangle 0: invalid indices");
    }

    [Fact]
    public void Parse_TriangleWithoutArea_IsRejected()
        => AssertError(
            Mesh(vertices: "[[0,0,0],[1,0,0],[2,0,0]]",
                triangles: "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,-1],\"id\":1}]"),
            "no area");

    [Fact]
    public void Parse_VerticalTriangle_IsRejected()
        => AssertError(
            Mesh(vertices: "[[0,0,0],[1,0,0],[0,0,1]]",
                triangles: "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,-1],\"id\":1}]"),
            "vertical");

    [Fact]
    public void Parse_TriangleAgainstTheDeclaredWinding_IsRejected()
    {
        //  The second triangle of a counter-clockwise mesh is written clockwise.
        const string triangles =
            "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
            "{\"indices\":[0,3,2],\"neighbors\":[-1,-1,0],\"id\":11}]";

        AssertError(Mesh(triangles: triangles), "triangle 1: invalid indices: the triangle is clockwise but the mesh declares winding \"ccw\"");
        AssertError(Mesh(winding: "\"cw\"", triangles: SquareCcwTriangles), "triangle 0: invalid indices: the triangle is counter-clockwise");
    }

    [Fact]
    public void Parse_TriangleId_MissingNegativeOrDuplicate_IsRejected()
    {
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,-1]}]"), "triangle 0: invalid id");
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,-1],\"id\":-1}]"), "triangle 0: invalid id");
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,-1],\"id\":\"a\"}]"), "triangle 0: invalid id");
        AssertError(Mesh(triangles: SquareCcwTriangles.Replace("\"id\":11", "\"id\":10")), "triangle 1: invalid id: 10 is already used");
    }

    [Fact]
    public void Parse_TriangleFlags_NotAnInteger_AreRejected()
        => AssertError(
            Mesh(triangles: "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,-1],\"id\":1,\"flags\":1.5}]"),
            "triangle 0: invalid flags");

    [Fact]
    public void Parse_Neighbors_AreValidated()
    {
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1],\"id\":1}]"), "triangle 0: invalid neighbors");
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,2],\"neighbors\":[-2,-1,-1],\"id\":1}]"), "triangle 0: invalid neighbors: -2");
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,5],\"id\":1}]"), "triangle 0: invalid neighbors: edge 2: 5 is outside");
        AssertError(Mesh(triangles: "[{\"indices\":[0,1,2],\"neighbors\":[0,-1,-1],\"id\":1}]"), "own neighbor");
    }

    [Fact]
    public void Parse_NeighborThatDoesNotShareTheEdge_IsRejected()
    {
        //  Triangle 0 claims triangle 1 across its edge 0 (vertices 0-1), but the second triangle (0, 2, 3) does not use that edge.
        const string triangles =
            "[{\"indices\":[0,1,2],\"neighbors\":[1,-1,-1],\"id\":10}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]";

        AssertError(Mesh(triangles: triangles), "triangle 0: invalid neighbors: edge 0: triangle 1 does not share the edge between vertices 0 and 1");
    }

    [Fact]
    public void Parse_NeighborThatDoesNotPointBack_IsRejected()
    {
        const string triangles =
            "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
            "{\"indices\":[0,2,3],\"neighbors\":[-1,-1,-1],\"id\":11}]";

        AssertError(Mesh(triangles: triangles), "triangle 0: invalid neighbors: edge 2: triangle 1 does not point back");
    }

    [Fact]
    public void Parse_NeighborPointingBackAcrossAnotherEdge_IsRejected()
    {
        //  Triangle 1 points at triangle 0 across its edge 2 instead of the shared edge 0.
        const string triangles =
            "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
            "{\"indices\":[0,2,3],\"neighbors\":[-1,-1,0],\"id\":11}]";

        AssertError(Mesh(triangles: triangles), "does not point back");
    }

    [Fact]
    public void Parse_NeighborRunningAlongTheSharedEdgeInTheSameDirection_IsRejected()
    {
        //  Two counter-clockwise triangles stacked on the same side of a shared edge (0, 1), so they overlap.
        const string triangles =
            "[{\"indices\":[0,1,2],\"neighbors\":[1,-1,-1],\"id\":10}," +
            "{\"indices\":[0,1,3],\"neighbors\":[0,-1,-1],\"id\":11}]";

        AssertError(
            Mesh(vertices: "[[0,0,0],[1,0,0],[1,1,0],[0,0.5,0]]", triangles: triangles),
            "same direction");
    }

    [Fact]
    public void Parse_Segments_AreValidated()
    {
        AssertError(Mesh(segments: "{}"), "invalid segments");
        AssertError(Mesh(segments: "[1]"), "segment 0: invalid segment");
        AssertError(Mesh(segments: "[{\"end\":[1,0,0],\"id\":1}]"), "segment 0: invalid start");
        AssertError(Mesh(segments: "[{\"start\":[0,0,0],\"id\":1}]"), "segment 0: invalid end");
        AssertError(Mesh(segments: "[{\"start\":[0,0],\"end\":[1,0,0],\"id\":1}]"), "segment 0: invalid start");
        AssertError(Mesh(segments: "[{\"start\":[0,0,0],\"end\":[0,0,0],\"id\":1}]"), "segment 0: invalid end: the segment has a length of zero");
        AssertError(Mesh(segments: "[{\"start\":[0,0,0],\"end\":[1,0,0]}]"), "segment 0: invalid id");
        AssertError(Mesh(segments: "[{\"start\":[0,0,0],\"end\":[1,0,0],\"id\":-2}]"), "segment 0: invalid id");
        AssertError(
            Mesh(segments: "[{\"start\":[0,0,0],\"end\":[1,0,0],\"id\":1},{\"start\":[0,1,0],\"end\":[1,1,0],\"id\":1}]"),
            "segment 1: invalid id: 1 is already used");
        AssertError(Mesh(segments: "[{\"start\":[0,0,0],\"end\":[1,0,0],\"id\":1,\"kind\":3}]"), "segment 0: invalid kind");
        AssertError(Mesh(segments: "[{\"start\":[0,0,0],\"end\":[1,0,0],\"id\":1,\"active\":1}]"), "segment 0: invalid active");
        AssertError(Mesh(segments: "[{\"start\":[0,0,0],\"end\":[1,0,0],\"id\":1,\"no_slide\":\"yes\"}]"), "segment 0: invalid no_slide");
        AssertError(Mesh(segments: "[{\"start\":[0,0,0],\"end\":[1,0,0],\"id\":1,\"properties\":[]}]"), "segment 0: invalid properties");
        AssertError(Mesh(segments: "[{\"start\":[0,0,0],\"end\":[1,0,0],\"id\":1,\"properties\":{\"a\":1}}]"), "segment 0: invalid properties: the value of \"a\"");
    }

    [Fact]
    public void Parse_Points_AreValidated()
    {
        AssertError(Mesh(points: "{}"), "invalid points");
        AssertError(Mesh(points: "[1]"), "point 0: invalid point");
        AssertError(Mesh(points: "[{\"id\":1}]"), "point 0: invalid position");
        AssertError(Mesh(points: "[{\"position\":[0,0,0]}]"), "point 0: invalid id");
        AssertError(Mesh(points: "[{\"position\":[0,0,0],\"id\":1},{\"position\":[1,0,0],\"id\":1}]"), "point 1: invalid id: 1 is already used");
        AssertError(Mesh(points: "[{\"position\":[0,0,0],\"id\":1,\"kind\":false}]"), "point 0: invalid kind");
        AssertError(Mesh(points: "[{\"position\":[0,0,0],\"id\":1,\"properties\":{\"a\":true}}]"), "point 0: invalid properties");
    }

    [Fact]
    public void Loader_LoadsAFileFromDisk()
    {
        var path = Path.Combine(Path.GetTempPath(), "casa-walkmesh-" + Guid.NewGuid().ToString("N") + ".walkmesh");
        File.WriteAllText(path, Mesh());
        try
        {
            var loader = new WalkMeshAssetLoader();

            var asset = Assert.IsType<WalkMeshAsset>(loader.LoadAsset(path, new AssetContentManager()));

            Assert.Equal(path, asset.Name);
            Assert.Equal(2, asset.Triangles.Length);
            Assert.True(loader.IsFileSupported(path));
            Assert.True(loader.IsFileSupported("A.WALKMESH"));
            Assert.False(loader.IsFileSupported("a.cameratrack"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Loader_OnAnInvalidFile_ThrowsAnErrorNamingTheFileTheTriangleAndTheField()
    {
        var path = Path.Combine(Path.GetTempPath(), "casa-walkmesh-" + Guid.NewGuid().ToString("N") + ".walkmesh");
        File.WriteAllText(path, Mesh(triangles: SquareCcwTriangles.Replace("\"id\":11", "\"id\":10")));
        try
        {
            var exception = Assert.Throws<InvalidDataException>(
                () => new WalkMeshAssetLoader().LoadAsset(path, new AssetContentManager()));

            Assert.Contains(path, exception.Message);
            Assert.Contains("triangle 1: invalid id", exception.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Extension_IsDeclaredAndTheAssetTypeIsInferredFromIt()
    {
        Assert.Equal(".walkmesh", Constants.FileNameExtensions.WalkMesh);
        Assert.Equal("walkmesh", AssetInfo.InferAssetType(@"Fields\field.walkmesh"));
    }

    [Fact]
    public void Registry_RegistersTheLoader()
    {
        var manager = new AssetContentManager();
        Assert.False(manager.IsFileSupported("field.walkmesh"));

        AssetLoaderRegistry.RegisterLoaders(manager);

        Assert.True(manager.IsFileSupported("field.walkmesh"));
    }
}
