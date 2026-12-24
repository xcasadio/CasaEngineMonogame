using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.CameraOcclusion;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>The geometry of the camera occluders (ADR-0394 D5 to D7): camera volume, segment, boxes and triangles.</summary>
public sealed class CameraOcclusionGeometryTests
{
    private const float PlateHeight = 9f;
    private const float NearPlane = 0.1f;

    // A horizontal plate 1 x 5 units at a height of 9, face up: the top of a beam.
    private static StaticModelMesh CreatePlate(float y = PlateHeight, float x0 = 0f, float x1 = 1f, float z0 = 0f, float z1 = 5f)
    {
        var mesh = new StaticModelMesh();
        mesh.SetData(
            new[]
            {
                Vertex(x0, y, z0), Vertex(x1, y, z0), Vertex(x1, y, z1), Vertex(x0, y, z1),
            },
            new uint[] { 0, 2, 1, 0, 3, 2 });
        return mesh;
    }

    // An L piece: the plate, and a vertical post far from it. Its box holds much empty space.
    private static StaticModelMesh CreateLPiece()
    {
        var mesh = new StaticModelMesh();
        mesh.SetData(
            new[]
            {
                Vertex(0f, 9f, 0f), Vertex(1f, 9f, 0f), Vertex(1f, 9f, 5f), Vertex(0f, 9f, 5f),
                Vertex(5f, 0f, 0f), Vertex(5f, 9f, 0f), Vertex(5f, 9f, 1f), Vertex(5f, 0f, 1f),
            },
            new uint[] { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7 });
        return mesh;
    }

    private static VertexPositionNormalTexture Vertex(float x, float y, float z) => new(new Vector3(x, y, z), Vector3.Up, Vector2.Zero);

    private static Matrix CreateProjection() => Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 4f / 3f, NearPlane, 1000f);

    private static CameraOcclusionProbe CreateProbe(Vector3 eye, Vector3 target, float clearance = 0.5f)
    {
        bool hasSegment = CameraOcclusionGeometry.TryShortenSegment(eye, target, clearance, out Vector3 end);
        float radius = CameraOcclusionGeometry.NearPlaneCornerDistance(CreateProjection());
        return new CameraOcclusionProbe(hasSegment, eye, end, true, eye, radius);
    }

    [Fact]
    public void TheCameraVolume_ReachesTheCornersOfTheNearPlane()
    {
        float radius = CameraOcclusionGeometry.NearPlaneCornerDistance(CreateProjection());

        float halfHeight = NearPlane * MathF.Tan(MathHelper.PiOver4 / 2f);
        float halfWidth = halfHeight * 4f / 3f;
        float expected = MathF.Sqrt(NearPlane * NearPlane + halfHeight * halfHeight + halfWidth * halfWidth);
        Assert.Equal(expected, radius, 4);
    }

    [Fact]
    public void AnOffCentreProjection_ReachesItsFarthestCorner()
    {
        Matrix projection = Matrix.CreatePerspectiveOffCenter(-0.02f, 0.18f, -0.05f, 0.05f, NearPlane, 1000f);

        float radius = CameraOcclusionGeometry.NearPlaneCornerDistance(projection);

        float expected = new Vector3(0.18f, 0.05f, NearPlane).Length();
        Assert.Equal(expected, radius, 4);
    }

    [Fact]
    public void TheSegment_IsShortenedAtTheAimedPoint_AlongItself()
    {
        Assert.True(CameraOcclusionGeometry.TryShortenSegment(Vector3.Zero, new Vector3(0f, 0f, 10f), 0.5f, out Vector3 end));
        Assert.Equal(new Vector3(0f, 0f, 9.5f), end);

        Assert.False(CameraOcclusionGeometry.TryShortenSegment(Vector3.Zero, new Vector3(0f, 0f, 0.4f), 0.5f, out _));
        Assert.False(CameraOcclusionGeometry.TryShortenSegment(Vector3.One, Vector3.One, 0f, out _));
    }

    [Fact]
    public void TheEyeThatRisesThroughThePlate_IsSeenAtThePassWhereItCrossesThePlane()
    {
        // The case of the request, in neutral numbers: the eye rises at the plumb of the plate from 0.31 below its plane to
        // 0.05 above it, aiming at a target below and beside the plate.
        StaticModelMesh plate = CreatePlate();
        var target = new Vector3(3f, 1f, 2.5f);
        int tests = 0;

        CameraOcclusionHit below = CameraOcclusionGeometry.TestStaticMesh(
            CreateProbe(new Vector3(0.5f, PlateHeight - 0.31f, 2.5f), target), plate, Matrix.Identity, true, ref tests);
        CameraOcclusionHit above = CameraOcclusionGeometry.TestStaticMesh(
            CreateProbe(new Vector3(0.5f, PlateHeight + 0.05f, 2.5f), target), plate, Matrix.Identity, true, ref tests);
        CameraOcclusionHit higher = CameraOcclusionGeometry.TestStaticMesh(
            CreateProbe(new Vector3(0.5f, PlateHeight + 1.5f, 2.5f), target), plate, Matrix.Identity, true, ref tests);

        Assert.Equal(CameraOcclusionHit.None, below);
        Assert.Equal(CameraOcclusionHit.Segment | CameraOcclusionHit.CameraVolume, above);
        Assert.Equal(CameraOcclusionHit.Segment, higher);
        Assert.True(tests > 0);
    }

    [Fact]
    public void ALowerBeamBesideTheSegment_IsNotTouched()
    {
        StaticModelMesh lower = CreatePlate(y: 6f, x0: 3f, x1: 4f);
        int tests = 0;

        CameraOcclusionHit hit = CameraOcclusionGeometry.TestStaticMesh(
            CreateProbe(new Vector3(0.5f, PlateHeight + 0.05f, 2.5f), new Vector3(3f, 1f, 2.5f)), lower, Matrix.Identity, true, ref tests);

        Assert.Equal(CameraOcclusionHit.None, hit);
    }

    [Fact]
    public void TheBoxes_GiveWayMoreOftenThanTheTriangles()
    {
        StaticModelMesh piece = CreateLPiece();
        var probe = new CameraOcclusionProbe(true, new Vector3(3f, 4f, -1f), new Vector3(3f, 4f, 6f), false, Vector3.Zero, 0f);
        int tests = 0;

        CameraOcclusionHit bounds = CameraOcclusionGeometry.TestStaticMesh(probe, piece, Matrix.Identity, false, ref tests);
        Assert.Equal(0, tests);
        CameraOcclusionHit triangles = CameraOcclusionGeometry.TestStaticMesh(probe, piece, Matrix.Identity, true, ref tests);

        Assert.Equal(CameraOcclusionHit.Segment, bounds);
        Assert.Equal(CameraOcclusionHit.None, triangles);
        Assert.Equal(4, tests);
    }

    [Fact]
    public void ASegmentParallelToTheFace_OrStoppingShortOfIt_DoesNotTouchIt()
    {
        StaticModelMesh plate = CreatePlate();
        int tests = 0;

        var parallel = new CameraOcclusionProbe(true, new Vector3(-1f, 8f, 2f), new Vector3(3f, 8f, 2f), false, Vector3.Zero, 0f);
        var short_ = new CameraOcclusionProbe(true, new Vector3(0.5f, 10f, 2f), new Vector3(0.5f, 9.01f, 2f), false, Vector3.Zero, 0f);
        var onTheFace = new CameraOcclusionProbe(true, new Vector3(0.5f, 10f, 2f), new Vector3(0.5f, 9f, 2f), false, Vector3.Zero, 0f);

        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(parallel, plate, Matrix.Identity, true, ref tests));
        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(short_, plate, Matrix.Identity, true, ref tests));
        Assert.Equal(CameraOcclusionHit.Segment, CameraOcclusionGeometry.TestStaticMesh(onTheFace, plate, Matrix.Identity, true, ref tests));
    }

    [Fact]
    public void TheTriangleTest_HitsFromEitherSide()
    {
        var a = new Vector3(0f, 0f, 0f);
        var b = new Vector3(1f, 0f, 0f);
        var c = new Vector3(0f, 0f, 1f);

        Assert.True(CameraOcclusionGeometry.SegmentIntersectsTriangle(new Vector3(0.2f, 1f, 0.2f), new Vector3(0.2f, -1f, 0.2f), a, b, c));
        Assert.True(CameraOcclusionGeometry.SegmentIntersectsTriangle(new Vector3(0.2f, -1f, 0.2f), new Vector3(0.2f, 1f, 0.2f), a, b, c));
        Assert.False(CameraOcclusionGeometry.SegmentIntersectsTriangle(new Vector3(0.8f, 1f, 0.8f), new Vector3(0.8f, -1f, 0.8f), a, b, c));
    }

    [Theory]
    [InlineData(0.5f, 1f, 0.5f, 1f)]
    [InlineData(-1f, 0f, -1f, 2f)]
    [InlineData(2f, 0f, 0f, 1f)]
    [InlineData(0.25f, 0f, 0.25f, 0f)]
    public void TheDistanceToATriangle_IsThatOfItsClosestPoint(float x, float y, float z, float expectedSquared)
    {
        float distance = CameraOcclusionGeometry.DistanceSquaredToTriangle(new Vector3(x, y, z), Vector3.Zero, Vector3.UnitX, Vector3.UnitZ);

        Assert.Equal(expectedSquared, distance, 5);
    }

    [Fact]
    public void ANonUniformScale_IsHonouredByTheLocalTest()
    {
        // A unit plate drawn 2 wide and 10 deep, at a height of 9: the world segment crosses it beyond the unit size.
        StaticModelMesh plate = CreatePlate(y: 0f, x0: 0f, x1: 1f, z0: 0f, z1: 1f);
        Matrix world = Matrix.CreateScale(2f, 1f, 10f) * Matrix.CreateTranslation(0f, PlateHeight, 0f);
        int tests = 0;

        var across = new CameraOcclusionProbe(true, new Vector3(1.5f, 10f, 8f), new Vector3(1.5f, 8f, 8f), false, Vector3.Zero, 0f);
        var beside = new CameraOcclusionProbe(true, new Vector3(2.5f, 10f, 8f), new Vector3(2.5f, 8f, 8f), false, Vector3.Zero, 0f);
        var sphere = new CameraOcclusionProbe(false, Vector3.Zero, Vector3.Zero, true, new Vector3(1.5f, PlateHeight + 0.3f, 8f), 0.4f);

        Assert.Equal(CameraOcclusionHit.Segment, CameraOcclusionGeometry.TestStaticMesh(across, plate, world, true, ref tests));
        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(beside, plate, world, true, ref tests));
        Assert.Equal(CameraOcclusionHit.CameraVolume, CameraOcclusionGeometry.TestStaticMesh(sphere, plate, world, true, ref tests));
    }

    [Fact]
    public void AWorldBox_IsTestedByTheSegmentAndTheSphere()
    {
        var box = new BoundingBox(new Vector3(0f, 0f, 0f), new Vector3(1f, 2f, 1f));

        var segment = new CameraOcclusionProbe(true, new Vector3(-1f, 1f, 0.5f), new Vector3(2f, 1f, 0.5f), false, Vector3.Zero, 0f);
        var sphere = new CameraOcclusionProbe(false, Vector3.Zero, Vector3.Zero, true, new Vector3(1.05f, 1f, 0.5f), 0.1f);
        var far = new CameraOcclusionProbe(true, new Vector3(-1f, 3f, 0.5f), new Vector3(2f, 3f, 0.5f), true, new Vector3(3f, 3f, 3f), 0.1f);

        Assert.Equal(CameraOcclusionHit.Segment, CameraOcclusionGeometry.TestWorldBox(segment, box));
        Assert.Equal(CameraOcclusionHit.CameraVolume, CameraOcclusionGeometry.TestWorldBox(sphere, box));
        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestWorldBox(far, box));
    }

    [Fact]
    public void AMeshThatIsNotATriangleList_StaysWithItsBox()
    {
        StaticModelMesh piece = CreateLPiece();
        piece.PrimitiveType = PrimitiveType.TriangleStrip;
        var probe = new CameraOcclusionProbe(true, new Vector3(3f, 4f, -1f), new Vector3(3f, 4f, 6f), false, Vector3.Zero, 0f);
        int tests = 0;

        Assert.Equal(CameraOcclusionHit.Segment, CameraOcclusionGeometry.TestStaticMesh(probe, piece, Matrix.Identity, true, ref tests));
        Assert.Equal(0, tests);
    }

    private static StaticModelMesh FromPrimitive(GeometricPrimitive primitive)
    {
        var mesh = new StaticModelMesh();
        mesh.SetData(primitive.Vertices.ToArray(), primitive.Indices.ToArray());
        return mesh;
    }

    // A cube of 4 x 4 x 4 centred on the origin, without its +Z face when open: 10 triangles left.
    private static StaticModelMesh CreateCube(bool open)
        => open ? CreateBoxWithout(new Vector3(4f, 4f, 4f), Vector3.UnitZ) : FromPrimitive(new BoxPrimitive(4f, 4f, 4f));

    // A box centred on the origin without the face whose outward normal is <paramref name="missingFace"/>: 10 triangles.
    private static StaticModelMesh CreateBoxWithout(Vector3 size, Vector3 missingFace)
    {
        StaticModelMesh box = FromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z));
        var vertices = box.GetVertices();
        var indices = box.GetIndices();
        float face = Vector3.Dot(size / 2f, Vector3.Max(missingFace, -missingFace));
        var kept = new List<uint>();
        for (int index = 0; index + 2 < indices.Count; index += 3)
        {
            bool onFace = true;
            for (int corner = 0; corner < 3; corner++)
            {
                onFace &= Vector3.Dot(vertices[(int)indices[index + corner]].Position, missingFace) > face - 1e-3f;
            }

            if (!onFace)
            {
                kept.AddRange([indices[index], indices[index + 1], indices[index + 2]]);
            }
        }

        Assert.Equal(30, kept.Count);
        var mesh = new StaticModelMesh();
        mesh.SetData(vertices.ToArray(), kept.ToArray());
        return mesh;
    }

    // Random eye positions inside the box of half size <paramref name="halfSize"/>, at least <paramref name="margin"/> from its faces.
    private static IEnumerable<Vector3> EyesInside(Vector3 halfSize, float margin, int count, int seed)
    {
        var random = new Random(seed);
        Vector3 reach = halfSize - new Vector3(margin);
        for (int index = 0; index < count; index++)
        {
            yield return new Vector3(
                (random.NextSingle() * 2f - 1f) * reach.X,
                (random.NextSingle() * 2f - 1f) * reach.Y,
                (random.NextSingle() * 2f - 1f) * reach.Z);
        }
    }

    private static CameraOcclusionProbe SphereOnly(Vector3 eye, float radius = 0.13f) => new(false, eye, eye, true, eye, radius);

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(1.3f, -0.7f, 0.4f)]
    [InlineData(-1.8f, 1.6f, -1.5f)]
    public void TheEyeInsideAClosedMesh_IsTheCameraVolume_WhenNoFaceIsNear(float x, float y, float z)
    {
        StaticModelMesh cube = CreateCube(open: false);
        var eye = new Vector3(x, y, z);
        int tests = 0;

        Assert.Equal(CameraOcclusionHit.CameraVolume, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(eye), cube, Matrix.Identity, true, ref tests));

        // With an aimed point inside the cube, and with one outside it: the eye inside is still the camera volume.
        var inside = new CameraOcclusionProbe(true, eye, eye + new Vector3(0.05f, 0.05f, 0f), true, eye, 0.13f);
        Assert.Equal(CameraOcclusionHit.CameraVolume, CameraOcclusionGeometry.TestStaticMesh(inside, cube, Matrix.Identity, true, ref tests));
        var outside = new CameraOcclusionProbe(true, eye, new Vector3(0f, 0f, 20f), true, eye, 0.13f);
        Assert.Equal(CameraOcclusionHit.CameraVolume | CameraOcclusionHit.Segment,
            CameraOcclusionGeometry.TestStaticMesh(outside, cube, Matrix.Identity, true, ref tests));
    }

    [Fact]
    public void TheEyeInsideAClosedMesh_IsFoundThroughTheWorldMatrix()
    {
        StaticModelMesh cube = CreateCube(open: false);
        Matrix world = Matrix.CreateScale(0.5f, 3f, 1f) * Matrix.CreateRotationY(0.7f) * Matrix.CreateTranslation(10f, 2f, -4f);
        int tests = 0;

        Vector3 inside = Vector3.Transform(new Vector3(0.6f, -1.2f, 0.3f), world);
        Assert.Equal(CameraOcclusionHit.CameraVolume, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(inside, 0.01f), cube, world, true, ref tests));

        Vector3 outside = Vector3.Transform(new Vector3(2.6f, -1.2f, 0.3f), world);
        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(outside, 0.01f), cube, world, true, ref tests));
    }

    [Fact]
    public void AClosedSurface_IsEstablishedOncePerMesh_WithMergedPositions_AndDegenerateTrianglesLeftOut()
    {
        // The faces of a box primitive have their own vertices: merged by position, the box is closed. The seam of a ring too.
        Assert.True(CreateCube(open: false).IsClosedSurface);
        Assert.True(FromPrimitive(new TorusPrimitive(2f, 0.4f, 32)).IsClosedSurface);
        Assert.False(CreateCube(open: true).IsClosedSurface);
        Assert.False(CreateLPiece().IsClosedSurface);
        Assert.False(CreatePlate().IsClosedSurface);
        Assert.False(new StaticModelMesh().IsClosedSurface);

        // A triangle with two corners at the same position is left out; one with an index past the vertices makes it open.
        StaticModelMesh cube = CreateCube(open: false);
        var vertices = cube.GetVertices().ToArray();
        var indices = cube.GetIndices().ToList();
        indices.AddRange([0u, 0u, 1u]);
        var withDegenerate = new StaticModelMesh();
        withDegenerate.SetData(vertices, indices.ToArray());
        Assert.True(withDegenerate.IsClosedSurface);
        var withBadIndex = new StaticModelMesh();
        withBadIndex.SetData(vertices, [.. cube.GetIndices(), 0u, 1u, (uint)vertices.Length]);
        Assert.False(withBadIndex.IsClosedSurface);

        // Replaced data is established again.
        StaticModelMesh replaced = CreateCube(open: false);
        Assert.True(replaced.IsClosedSurface);
        StaticModelMesh open = CreateCube(open: true);
        replaced.SetData(open.GetVertices().ToArray(), open.GetIndices().ToArray());
        Assert.False(replaced.IsClosedSurface);
    }

    [Fact]
    public void TheEyeInsideAClosedCube_IsContained_AllOverIt()
    {
        StaticModelMesh cube = CreateCube(open: false);
        int tests = 0;
        foreach (Vector3 eye in EyesInside(new Vector3(2f), 0.2f, 4000, 7))
        {
            Assert.Equal(CameraOcclusionHit.CameraVolume, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(eye), cube, Matrix.Identity, true, ref tests));
        }
    }

    [Fact]
    public void AnOpenMesh_NeverContainsTheEye_AllOverItsBox()
    {
        // S1 of the verification: a cube without a face, a room without a ceiling and a corridor closed at one end only.
        var open = new (StaticModelMesh Mesh, Vector3 HalfSize)[]
        {
            (CreateCube(open: true), new Vector3(2f)),
            (CreateBoxWithout(new Vector3(10f, 4f, 10f), Vector3.UnitY), new Vector3(5f, 2f, 5f)),
            (CreateBoxWithout(new Vector3(2f, 2f, 10f), Vector3.UnitZ), new Vector3(1f, 1f, 5f)),
        };

        foreach (var (mesh, halfSize) in open)
        {
            Assert.False(mesh.IsClosedSurface);
            int tests = 0;
            foreach (Vector3 eye in EyesInside(halfSize, 0.2f, 4000, 11))
            {
                Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(eye), mesh, Matrix.Identity, true, ref tests));
            }
        }

        // The example of the verification, and the L piece and the hole of a ring.
        int count = 0;
        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(new Vector3(1.5f, 0f, -1.7f)), CreateCube(open: true), Matrix.Identity, true, ref count));
        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(new Vector3(3f, 4f, 2f)), CreateLPiece(), Matrix.Identity, true, ref count));
        StaticModelMesh ring = FromPrimitive(new TorusPrimitive(2f, 0.4f, 32));
        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(Vector3.Zero, 0.01f), ring, Matrix.Identity, true, ref count));

        // Inside the tube of the ring itself, the eye is inside a closed mesh.
        Assert.Equal(CameraOcclusionHit.CameraVolume, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(new Vector3(1f, 0f, 0f), 0.01f), ring, Matrix.Identity, true, ref count));
    }

    [Fact]
    public void TheInsideTest_RunsOnlyForAClosedMesh_WhenTheEyeIsInsideItsBox()
    {
        StaticModelMesh piece = CreateLPiece();

        // The sphere touches the box from outside, far from the triangles: one pass over the 4 triangles.
        int tests = 0;
        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(new Vector3(3f, 4f, 5.1f), 0.2f), piece, Matrix.Identity, true, ref tests));
        Assert.Equal(4, tests);

        // The eye inside the box of an open mesh: no rays.
        tests = 0;
        Assert.Equal(CameraOcclusionHit.None, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(new Vector3(3f, 4f, 4.9f), 0.2f), piece, Matrix.Identity, true, ref tests));
        Assert.Equal(4, tests);

        // The eye inside a closed cube: a second pass over its 12 triangles for the rays.
        tests = 0;
        StaticModelMesh cube = CreateCube(open: false);
        Assert.Equal(CameraOcclusionHit.CameraVolume, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(Vector3.Zero), cube, Matrix.Identity, true, ref tests));
        Assert.Equal(24, tests);

        // A face within the camera volume ends the test before the inside pass.
        tests = 0;
        Assert.Equal(CameraOcclusionHit.CameraVolume, CameraOcclusionGeometry.TestStaticMesh(SphereOnly(new Vector3(0f, 0f, 1.95f)), cube, Matrix.Identity, true, ref tests));
        Assert.True(tests <= 12);
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(0.5f, 0.5f, 0.5f)]
    public void ARayThroughAnEdgeOrACorner_DoesNotChangeTheAnswer(float x, float y, float z)
    {
        // Rays from these points meet shared edges of the triangulated faces more often than a random point; the vote of the
        // three rays keeps the answer.
        StaticModelMesh cube = CreateCube(open: false);
        int tests = 0;
        Assert.True(CameraOcclusionGeometry.IsInsideClosedMesh(new Vector3(x, y, z), cube.GetVertices(), cube.GetIndices(), ref tests));
        Assert.False(CameraOcclusionGeometry.IsInsideClosedMesh(new Vector3(x, y, z) + new Vector3(5f, 0f, 0f), cube.GetVertices(), cube.GetIndices(), ref tests));
    }

    // The first of the three inside rays, as the geometry casts it.
    private static readonly Vector3 InsideRayA = Vector3.Normalize(new Vector3(1f, 0.31f, 0.17f));

    // The cube with its +X face made of four triangles around <paramref name="hub"/>, a point of that face: closed, and a ray
    // aimed at the hub runs exactly through a corner shared by four triangles.
    private static (VertexPositionNormalTexture[] Vertices, uint[] Indices) CubeWithHub(Vector3 hub)
    {
        StaticModelMesh open = CreateBoxWithout(new Vector3(4f, 4f, 4f), Vector3.UnitX);
        var vertices = open.GetVertices().ToList();
        var indices = open.GetIndices().ToList();
        uint first = (uint)vertices.Count;
        foreach (Vector3 position in new[] { hub, new Vector3(2f, -2f, -2f), new Vector3(2f, 2f, -2f), new Vector3(2f, 2f, 2f), new Vector3(2f, -2f, 2f) })
        {
            vertices.Add(new VertexPositionNormalTexture(position, Vector3.UnitX, Vector2.Zero));
        }

        for (uint corner = 0; corner < 4; corner++)
        {
            indices.AddRange([first, first + 1 + corner, first + 1 + (corner + 1) % 4]);
        }

        return (vertices.ToArray(), indices.ToArray());
    }

    private static int CrossingsOfRayA(Vector3 origin, IReadOnlyList<VertexPositionNormalTexture> vertices, IReadOnlyList<uint> indices)
    {
        int crossings = 0;
        for (int index = 0; index + 2 < indices.Count; index += 3)
        {
            if (CameraOcclusionGeometry.RayIntersectsTriangle(origin, InsideRayA, vertices[(int)indices[index]].Position,
                    vertices[(int)indices[index + 1]].Position, vertices[(int)indices[index + 2]].Position))
            {
                crossings++;
            }
        }

        return crossings;
    }

    [Fact]
    public void ARayThroughACornerOfFourTriangles_IsOutvotedByTheTwoOthers()
    {
        var hub = new Vector3(2f, 0.5f, 0.25f);
        var (vertices, indices) = CubeWithHub(hub);
        var mesh = new StaticModelMesh();
        mesh.SetData(vertices, indices);
        Assert.True(mesh.IsClosedSurface);

        // Inside: ray A counts the corner more than once, an even number of crossings, so alone it would say outside.
        Vector3 inside = hub - InsideRayA * 2f;
        Assert.Equal(0, CrossingsOfRayA(inside, vertices, indices) % 2);
        int tests = 0;
        Assert.True(CameraOcclusionGeometry.IsInsideClosedMesh(inside, vertices, indices, ref tests));

        // Outside: ray A goes in through -X and out through the corner, an odd number, so alone it would say inside.
        Vector3 outside = hub - InsideRayA * 8f;
        Assert.True(outside.X < -2f);
        Assert.Equal(1, CrossingsOfRayA(outside, vertices, indices) % 2);
        Assert.False(CameraOcclusionGeometry.IsInsideClosedMesh(outside, vertices, indices, ref tests));
    }

    [Fact]
    public void ARayThroughATriangle_IsCountedFromEitherSide_AndNotBehindItsOrigin()
    {
        Vector3 a = new(-1f, -1f, 5f), b = new(1f, -1f, 5f), c = new(0f, 1f, 5f);

        Assert.True(CameraOcclusionGeometry.RayIntersectsTriangle(Vector3.Zero, Vector3.UnitZ, a, b, c));
        Assert.True(CameraOcclusionGeometry.RayIntersectsTriangle(new Vector3(0f, 0f, 10f), -Vector3.UnitZ, a, b, c));
        Assert.False(CameraOcclusionGeometry.RayIntersectsTriangle(Vector3.Zero, -Vector3.UnitZ, a, b, c));
        Assert.False(CameraOcclusionGeometry.RayIntersectsTriangle(Vector3.Zero, Vector3.UnitX, a, b, c));
    }

    [Fact]
    public void TheTriangleLoop_AllocatesNothing()
    {
        StaticModelMesh piece = CreateLPiece();
        var probe = new CameraOcclusionProbe(true, new Vector3(3f, 4f, -1f), new Vector3(3f, 4f, 6f), true, new Vector3(3f, 4f, 2f), 0.2f);
        int tests = 0;
        CameraOcclusionGeometry.TestStaticMesh(probe, piece, Matrix.Identity, true, ref tests);
        CameraOcclusionGeometry.NearPlaneCornerDistance(CreateProjection());

        long before = AllocationWindow.Start();
        for (int index = 0; index < 200; index++)
        {
            CameraOcclusionGeometry.TestStaticMesh(probe, piece, Matrix.Identity, true, ref tests);
            CameraOcclusionGeometry.NearPlaneCornerDistance(CreateProjection());
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }
}
