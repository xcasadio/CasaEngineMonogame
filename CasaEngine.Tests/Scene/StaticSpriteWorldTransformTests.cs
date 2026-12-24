using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using Texture = CasaEngine.Framework.Assets.Textures.Texture;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// What a static sprite queues on the renderer: the four corners of its quad, as the world matrix of the queue entry
/// places them (the renderer keeps the unit quad and gives that matrix to the shader). No GPU: the queue is inspected,
/// with the harness of <see cref="SpriteComponentDrawOrderTests"/>. The asset catalogue is global state, so this class runs
/// in <see cref="ProjectEnvironmentCollection"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class StaticSpriteWorldTransformTests : IDisposable
{
    private static readonly Guid SpriteId = Guid.Parse("c3000000-0000-4000-8000-000000000001");
    private static readonly Guid SheetId = Guid.Parse("c3000000-0000-4000-8000-000000000002");
    private static readonly Guid ImageId = Guid.Parse("c3000000-0000-4000-8000-000000000003");
    private const string SpriteName = "transform-sprite";

    //  The corners of the unit quad of the renderer, in its local space.
    private static readonly Vector3[] LocalCorners =
    [
        new(-0.5f, 0.5f, 0f), new(0.5f, 0.5f, 0f), new(0.5f, -0.5f, 0f), new(-0.5f, -0.5f, 0f),
    ];

    //  The sprite data the loader hands out: set by each test before the sprite is resolved.
    private static Rectangle _source = new(0, 0, 16, 16);
    private static Point _origin = Point.Zero;

    public StaticSpriteWorldTransformTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(SpriteId) { Name = SpriteName, FileName = "transform-sprite.sprite" });
        AssetCatalog.AddInternal(new AssetInfo(SheetId) { Name = "transform-sheet", FileName = "transform-sheet.texture" });
        AssetCatalog.AddInternal(new AssetInfo(ImageId) { Name = "transform-image", FileName = "transform-image.png" });
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
    }

    // ---- The unrotated sprite: what it queued before it was drawn with its world transform ----

    public enum Placement
    {
        Root,
        ChildComponent,
        ChildEntity,
    }

    public enum Mode
    {
        Opaque,
        Blended,
        OpaqueWithDrawOrder,
        BlendedWithDrawOrder,
        OpaqueWithSortKey,
        BlendedWithSortKey,
    }

    private static readonly Vector3[] Positions =
    [
        Vector3.Zero, new(12f, -7f, 3f), new(100.25f, 40.75f, -12.5f), new(-1234.5f, 987.125f, 250f), new(0.3f, 0.7f, 0.1f),
    ];

    private static readonly Vector3[] Scales =
    [
        Vector3.One, new(2f, 3f, 1f), new(0.15f, 0.15f, 0.15f), new(-1f, 1f, 1f), new(1.5f, -0.5f, 4f),
    ];

    private static readonly (Rectangle Source, Point Origin)[] Sprites =
    [
        (new Rectangle(0, 0, 16, 16), Point.Zero),
        (new Rectangle(8, 4, 48, 32), new Point(24, 16)),
        (new Rectangle(0, 0, 511, 257), new Point(7, 250)),
    ];

    private static readonly Vector3[] ParentPositions = [new(50f, -20f, 5f), new(-300.5f, 12.25f, 0f)];

    [Theory]
    [InlineData(Placement.Root, Mode.Opaque)]
    [InlineData(Placement.Root, Mode.Blended)]
    [InlineData(Placement.Root, Mode.OpaqueWithDrawOrder)]
    [InlineData(Placement.Root, Mode.BlendedWithDrawOrder)]
    [InlineData(Placement.Root, Mode.OpaqueWithSortKey)]
    [InlineData(Placement.Root, Mode.BlendedWithSortKey)]
    [InlineData(Placement.ChildComponent, Mode.Opaque)]
    [InlineData(Placement.ChildComponent, Mode.Blended)]
    [InlineData(Placement.ChildComponent, Mode.OpaqueWithDrawOrder)]
    [InlineData(Placement.ChildComponent, Mode.BlendedWithDrawOrder)]
    [InlineData(Placement.ChildEntity, Mode.Opaque)]
    [InlineData(Placement.ChildEntity, Mode.Blended)]
    [InlineData(Placement.ChildEntity, Mode.OpaqueWithDrawOrder)]
    [InlineData(Placement.ChildEntity, Mode.BlendedWithDrawOrder)]
    public void AnUnrotatedSprite_QueuesTheCornersOfItsPositionAndScale(Placement placement, Mode mode)
    {
        int cases = 0;
        foreach (var (source, origin) in Sprites)
        {
            foreach (Vector3 position in Positions)
            {
                foreach (Vector3 scale in Scales)
                {
                    Vector3[] parents = placement == Placement.Root ? [Vector3.Zero] : ParentPositions;
                    foreach (Vector3 parentPosition in parents)
                    {
                        _source = source;
                        _origin = origin;
                        var harness = new Harness();
                        StaticSpriteComponent sprite = harness.Place(placement, mode, position, scale, parentPosition);

                        sprite.Submit(Rectangle.Empty);

                        Matrix world = harness.SingleWorldMatrix();
                        //  What the sprite passed to the renderer before: the sum of the positions and its own scale.
                        Vector3 worldPosition = position + parentPosition;
                        string context = $"({placement}, {mode}, source {source}, origin {origin}, position {position}, scale {scale}, parent {parentPosition})";
                        AssertCorners(ExpectedCorners(source, origin, worldPosition, scale), world, context);
                        cases++;
                    }
                }
            }
        }

        Assert.True(cases >= 75, $"{cases} cases");
    }

    //  The formula of the renderer for a position, a scale and no rotation, in the order of its code:
    //  centre ((x - ox * sx) + (w / 2) * sx, (y + oy * sy) - (h / 2) * sy, z), size (w * sx, h * sy).
    private static Vector3[] ExpectedCorners(Rectangle source, Point origin, Vector3 position, Vector3 scale)
    {
        float centreX = position.X - origin.X * scale.X + (source.Width / 2f) * scale.X;
        float centreY = position.Y + origin.Y * scale.Y - (source.Height / 2f) * scale.Y;
        float width = scale.X * source.Width;
        float height = scale.Y * source.Height;

        var corners = new Vector3[LocalCorners.Length];
        for (int index = 0; index < LocalCorners.Length; index++)
        {
            corners[index] = new Vector3(centreX + LocalCorners[index].X * width, centreY + LocalCorners[index].Y * height, position.Z);
        }

        return corners;
    }

    //  The rule of the plan: x and y within 1e-4 * max(1, |expected|), z exactly.
    private static void AssertCorners(Vector3[] expected, Matrix world, string context)
    {
        for (int index = 0; index < LocalCorners.Length; index++)
        {
            Vector3 actual = Vector3.Transform(LocalCorners[index], world);
            AssertClose(expected[index].X, actual.X, $"corner {index} x {context}");
            AssertClose(expected[index].Y, actual.Y, $"corner {index} y {context}");
            Assert.True(expected[index].Z == actual.Z, $"corner {index} z: expected {expected[index].Z:R}, actual {actual.Z:R} {context}");
        }
    }

    private static void AssertClose(float expected, float actual, string context)
    {
        float tolerance = 1e-4f * MathF.Max(1f, MathF.Abs(expected));
        Assert.True(MathF.Abs(expected - actual) <= tolerance, $"{context}: expected {expected:R}, actual {actual:R}");
    }

    // ---- The oriented sprite (ADR-0151) ----

    //  Where the corners of a sprite are in the space of its component, before any transform: the quad sized by the
    //  source rectangle and placed by the origin.
    private static Vector3[] ComponentSpaceCorners(Rectangle source, Point origin)
    {
        var corners = new Vector3[LocalCorners.Length];
        for (int index = 0; index < LocalCorners.Length; index++)
        {
            corners[index] = new Vector3(
                LocalCorners[index].X * source.Width - origin.X + source.Width / 2f,
                LocalCorners[index].Y * source.Height + origin.Y - source.Height / 2f,
                0f);
        }

        return corners;
    }

    private static Vector3[] QueuedCorners(Harness harness)
    {
        Matrix world = harness.SingleWorldMatrix();
        var corners = new Vector3[LocalCorners.Length];
        for (int index = 0; index < LocalCorners.Length; index++)
        {
            corners[index] = Vector3.Transform(LocalCorners[index], world);
        }

        return corners;
    }

    private static void AssertPoint(Vector3 expected, Vector3 actual, string context)
    {
        AssertClose(expected.X, actual.X, context + " x");
        AssertClose(expected.Y, actual.Y, context + " y");
        AssertClose(expected.Z, actual.Z, context + " z");
    }

    [Theory]
    [InlineData(0f, 0f, 1f)]
    [InlineData(1f, 0f, 0f)]
    [InlineData(0f, 1f, 0f)]
    [InlineData(0.3f, -0.5f, 0.8f)]
    public void ATurnedSprite_QueuesTheCornersOfItsOrientation(float axisX, float axisY, float axisZ)
    {
        _source = new Rectangle(8, 4, 48, 32);
        _origin = new Point(10, 6);
        var position = new Vector3(40f, -15f, 7f);
        var scale = new Vector3(2f, 3f, 1f);
        Quaternion orientation = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(axisX, axisY, axisZ)), 0.7f);
        var harness = new Harness();
        StaticSpriteComponent sprite = harness.Place(Placement.Root, Mode.Blended, position, scale, Vector3.Zero, orientation);

        sprite.Submit(Rectangle.Empty);

        Vector3[] local = ComponentSpaceCorners(_source, _origin);
        Vector3[] queued = QueuedCorners(harness);
        for (int index = 0; index < local.Length; index++)
        {
            //  Scale, then turn, then place: written here without the matrices of the engine.
            Vector3 expected = Vector3.Transform(local[index] * scale, orientation) + position;
            AssertPoint(expected, queued[index], $"corner {index}");
        }
    }

    [Fact]
    public void ASpriteUnderATurnedParentEntity_FollowsTheTurn()
    {
        _source = new Rectangle(0, 0, 16, 16);
        _origin = new Point(8, 8);
        var harness = new Harness();
        Quaternion quarterTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
        StaticSpriteComponent sprite = harness.Place(Placement.ChildEntity, Mode.Opaque, new Vector3(10f, 0f, 0f), Vector3.One,
            new Vector3(100f, 0f, 0f), parentOrientation: quarterTurn);

        sprite.Submit(Rectangle.Empty);

        //  The parent stands at (100, 0, 0) and is turned a quarter turn about z: the child, 10 units along the x of the
        //  parent, stands at (100, 10, 0), and its own x axis points along the world y.
        Vector3[] queued = QueuedCorners(harness);
        Vector3 centre = (queued[0] + queued[1] + queued[2] + queued[3]) / 4f;
        AssertPoint(new Vector3(100f, 10f, 0f), centre, "centre");
        AssertPoint(new Vector3(0f, 16f, 0f), queued[1] - queued[0], "top edge");
    }

    private const float PlateDistance = 200f;

    private static (Harness Harness, PerspectiveCameraComponent Camera, StaticSpriteComponent Plate) PlaceUnderATiltedCamera(
        Rectangle source, Point origin, float scale, Vector3 cameraPosition)
    {
        _source = source;
        _origin = origin;
        var harness = new Harness();
        var camera = new PerspectiveCameraComponent
        {
            LocalPosition = cameraPosition,
            //  Yaw, pitch and roll: no axis of the camera is an axis of the world.
            LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.5f, -0.4f, 0.3f),
        };
        var spriteEntity = new Entity();
        spriteEntity.Load(SpriteNode(Mode.Blended));
        var plate = (StaticSpriteComponent)spriteEntity.RootComponent!;
        spriteEntity.RootComponent = null;
        plate.LocalPosition = new Vector3(0f, 0f, -PlateDistance);
        plate.LocalScale = new Vector3(scale, scale, 1f);
        camera.AddChildComponent(plate);
        var cameraEntity = new Entity { Name = "camera", RootComponent = camera };
        harness.Initialise(cameraEntity);
        camera.FarPlane = 1000f;
        camera.NearPlane = 1f;
        camera.OnScreenResized(1280, 720);
        return (harness, camera, plate);
    }

    [Fact]
    public void ASpriteChildOfATiltedCamera_LiesInAPlaneOfTheCamera_AndFacesIt()
    {
        var (harness, camera, plate) = PlaceUnderATiltedCamera(new Rectangle(0, 0, 64, 48), new Point(32, 24), 1.5f, new Vector3(500f, 80f, 300f));

        plate.Submit(Rectangle.Empty);

        Vector3[] queued = QueuedCorners(harness);
        var inView = new Vector3[queued.Length];
        for (int index = 0; index < queued.Length; index++)
        {
            inView[index] = Vector3.Transform(queued[index], camera.ViewMatrix);
            AssertClose(-PlateDistance, inView[index].Z, $"corner {index} depth");
        }

        //  The edges of the quad run along the x and the y of the camera: the picture is upright in the frame.
        AssertPoint(new Vector3(64f * 1.5f, 0f, 0f), inView[1] - inView[0], "top edge");
        AssertPoint(new Vector3(0f, 48f * 1.5f, 0f), inView[0] - inView[3], "left edge");
        //  Seen from the camera the quad winds as the unit quad does: it is not a back face.
        Vector3 normal = Vector3.Cross(inView[1] - inView[0], inView[3] - inView[0]);
        Vector3 unitNormal = Vector3.Cross(LocalCorners[1] - LocalCorners[0], LocalCorners[3] - LocalCorners[0]);
        Assert.True(MathF.Sign(normal.Z) == MathF.Sign(unitNormal.Z), $"normal {normal}, unit quad normal {unitNormal}");
    }

    //  The scale that gives one pixel of the picture per pixel of the frame, at a distance of the camera.
    private static float PixelScale(PerspectiveCameraComponent camera, float distance, float viewportHeight)
    {
        return 2f * distance * MathF.Tan(camera.FieldOfView * 0.5f) / viewportHeight;
    }

    private static Vector2[] ProjectToPixels(PerspectiveCameraComponent camera, Vector3[] corners)
    {
        var pixels = new Vector2[corners.Length];
        Matrix viewProjection = camera.ViewMatrix * camera.ProjectionMatrix;
        for (int index = 0; index < corners.Length; index++)
        {
            Vector4 clip = Vector4.Transform(new Vector4(corners[index], 1f), viewProjection);
            pixels[index] = new Vector2((clip.X / clip.W + 1f) * 0.5f * 1280f, (1f - clip.Y / clip.W) * 0.5f * 720f);
        }

        return pixels;
    }

    [Fact]
    public void AtThePixelScale_APictureOfTheHeightOfTheViewport_CoversTheHeightOfTheFrame()
    {
        //  A picture of 640 x 720 with its origin at its centre, under a camera of 1280 x 720.
        var probe = new PerspectiveCameraComponent();
        float scale = PixelScale(probe, PlateDistance, 720f);
        var (harness, camera, plate) = PlaceUnderATiltedCamera(new Rectangle(0, 0, 640, 720), new Point(320, 360), scale, new Vector3(500f, 80f, 300f));

        plate.Submit(Rectangle.Empty);

        Vector2[] pixels = ProjectToPixels(camera, QueuedCorners(harness));
        //  Top left, top right, bottom right, bottom left: one pixel of the picture per pixel of the frame.
        Assert.Equal(320f, pixels[0].X, 0.05f);
        Assert.Equal(0f, pixels[0].Y, 0.05f);
        Assert.Equal(960f, pixels[1].X, 0.05f);
        Assert.Equal(0f, pixels[1].Y, 0.05f);
        Assert.Equal(960f, pixels[2].X, 0.05f);
        Assert.Equal(720f, pixels[2].Y, 0.05f);
        Assert.Equal(320f, pixels[3].X, 0.05f);
        Assert.Equal(720f, pixels[3].Y, 0.05f);
    }

    [Fact]
    public void ThePictureOffsetOfTheCamera_ShiftsTheSpriteByTheOffsetInPixels()
    {
        var probe = new PerspectiveCameraComponent();
        float scale = PixelScale(probe, PlateDistance, 720f);
        var (harness, camera, plate) = PlaceUnderATiltedCamera(new Rectangle(0, 0, 640, 720), new Point(320, 360), scale, new Vector3(500f, 80f, 300f));
        plate.Submit(Rectangle.Empty);
        Vector3[] corners = QueuedCorners(harness);
        Vector2[] before = ProjectToPixels(camera, corners);

        //  A quarter of the width to the right, a tenth of the height up.
        camera.PictureOffset = new Vector2(0.25f, -0.1f);

        Vector2[] after = ProjectToPixels(camera, corners);
        for (int index = 0; index < before.Length; index++)
        {
            Assert.Equal(before[index].X + 320f, after[index].X, 0.05f);
            Assert.Equal(before[index].Y - 72f, after[index].Y, 0.05f);
        }
    }

    [Fact]
    public void ASpriteChildOfACameraFarFromTheOrigin_IsReturnedForTheFrustumOfThatCamera_AndIsQueued()
    {
        //  The camera stands far from the origin of the world and looks away from it.
        var (harness, camera, plate) = PlaceUnderATiltedCamera(new Rectangle(0, 0, 64, 48), new Point(32, 24), 1f, new Vector3(5000f, 800f, 3000f));
        Entity cameraEntity = camera.Owner;
        Assert.Equal(ContainmentType.Disjoint, new BoundingFrustum(camera.ViewMatrix * camera.ProjectionMatrix).Contains(Vector3.Zero));
        harness.World.SpatialServices.WorldIndex.Add(cameraEntity, cameraEntity.GetBoundingBox());

        var visible = new List<Entity>();
        harness.World.SpatialServices.WorldIndex.Query(new BoundingFrustum(camera.ViewMatrix * camera.ProjectionMatrix), visible);

        Assert.Contains(cameraEntity, visible);
        plate.Submit(Rectangle.Empty);
        Assert.Single(harness.Queue);
    }

    [Fact]
    public void Submit_AllocatesNothing()
    {
        var (harness, _, plate) = PlaceUnderATiltedCamera(new Rectangle(0, 0, 64, 48), new Point(32, 24), 1f, new Vector3(500f, 80f, 300f));
        //  Warm up: the queue grows to its size, then is emptied as a flush does.
        for (int index = 0; index < 256; index++)
        {
            plate.Submit(Rectangle.Empty);
        }

        harness.Queue.Clear();

        long before = AllocationWindow.Start();
        for (int index = 0; index < 200; index++)
        {
            plate.Submit(Rectangle.Empty);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    // ---- The renderer: a sprite submitted with a world transform and its settings ----

    private static readonly Matrix SomeWorld =
        Matrix.CreateScale(2f, 3f, 1f)
        * Matrix.CreateFromYawPitchRoll(0.6f, -0.3f, 0.25f)
        * Matrix.CreateTranslation(40f, -15f, 7f);

    //  What the renderer builds before it applies the world transform: the quad sized by the source rectangle and placed
    //  by the origin of the sprite.
    private static Matrix LocalQuad(Rectangle source, Point origin)
    {
        return Matrix.CreateScale(source.Width, source.Height, 1f)
            * Matrix.CreateTranslation(-origin.X + source.Width / 2f, origin.Y - source.Height / 2f, 0f);
    }

    [Fact]
    public void TheRenderer_PlacesTheQuadByTheWorldTransform_AndKeepsTheSettings()
    {
        _source = new Rectangle(8, 4, 48, 32);
        _origin = new Point(24, 16);
        var harness = new Harness();
        Sprite sprite = harness.SpriteOf(harness.Place(Placement.Root, Mode.Opaque, Vector3.Zero, Vector3.One, Vector3.Zero));
        var scissor = new Rectangle(1, 2, 30, 40);

        harness.Renderer.DrawSprite(sprite, in SomeWorld, Color.Coral, SpriteBlendMode.Additive, drawOrder: 5, scissor, drawDebug: false);

        object entry = harness.SingleEntry();
        AssertMatrix(LocalQuad(_source, _origin) * SomeWorld, Harness.Read<Matrix>(entry, "WorldMatrix"));
        Assert.Equal(Color.Coral, Harness.Read<Color>(entry, "Color"));
        Assert.Equal(SpriteBlendMode.Additive, Harness.Read<SpriteBlendMode>(entry, "BlendMode"));
        Assert.Equal(5, Harness.Read<int>(entry, "DrawOrder"));
        Assert.Equal(scissor, Harness.Read<Rectangle>(entry, "ScissorRectangle"));
        Assert.False(Harness.Read<bool>(entry, "HasSortKey"));
        Assert.False(Harness.Read<bool>(entry, "IgnoresDepth"));
        Assert.False(Harness.Read<bool>(entry, "NoCull"));
    }

    [Fact]
    public void TheRenderer_WithASortKey_KeepsTheKey()
    {
        _source = new Rectangle(0, 0, 16, 16);
        _origin = Point.Zero;
        var harness = new Harness();
        Sprite sprite = harness.SpriteOf(harness.Place(Placement.Root, Mode.Opaque, Vector3.Zero, Vector3.One, Vector3.Zero));
        var key = new RenderSortKey2D(3, 2, 1, 0, 42, 0, 7);

        harness.Renderer.DrawSprite(sprite, in SomeWorld, Color.White, in key, SpriteBlendMode.AlphaBlend, Rectangle.Empty, drawDebug: false);

        object entry = harness.SingleEntry();
        AssertMatrix(LocalQuad(_source, _origin) * SomeWorld, Harness.Read<Matrix>(entry, "WorldMatrix"));
        Assert.True(Harness.Read<bool>(entry, "HasSortKey"));
        Assert.Equal(key, Harness.Read<RenderSortKey2D>(entry, "SortKey"));
        Assert.Equal(SpriteBlendMode.AlphaBlend, Harness.Read<SpriteBlendMode>(entry, "BlendMode"));
    }

    [Theory]
    [InlineData(1f, false)]
    [InlineData(-1f, true)]
    public void Submit_DrawsAMirroredSpriteTwoSided_ThenRestoresTheRenderer(float scaleX, bool twoSided)
    {
        _source = new Rectangle(0, 0, 16, 16);
        _origin = Point.Zero;
        var harness = new Harness();
        var sprite = harness.Place(Placement.Root, Mode.Opaque, Vector3.Zero, new Vector3(scaleX, 1f, 1f), Vector3.Zero);

        sprite.Submit(Rectangle.Empty);

        Assert.Equal(twoSided, Harness.Read<bool>(harness.SingleEntry(), "NoCull"));
        Assert.False(harness.Renderer.SubmissionTwoSided);
    }

    private static void AssertMatrix(Matrix expected, Matrix actual)
    {
        float[] expectedTerms = Matrix.ToFloatArray(expected);
        float[] actualTerms = Matrix.ToFloatArray(actual);
        for (int index = 0; index < expectedTerms.Length; index++)
        {
            AssertClose(expectedTerms[index], actualTerms[index], $"term {index}");
        }
    }

    // ---- ADR-0452: a sprite that faces the camera of the view ----

    //  The matrix the renderer poses for the single queued entry in a view of `view`.
    private static Matrix DrawnMatrix(Harness harness, in Matrix view)
    {
        object entry = harness.SingleEntry();
        if (!Harness.Read<bool>(entry, "FaceCamera"))
        {
            return Harness.Read<Matrix>(entry, "WorldMatrix");
        }

        Matrix rotation = SpriteRendererComponent.GetCameraRotation(in view);
        return SpriteRendererComponent.GetFaceCameraWorld(Harness.Read<Matrix>(entry, "QuadMatrix"),
            Harness.Read<Vector3>(entry, "FaceCameraScale"), in rotation, Harness.Read<Vector3>(entry, "FaceCameraPosition"));
    }

    [Theory]
    [InlineData(Mode.Opaque)]
    [InlineData(Mode.Blended)]
    [InlineData(Mode.OpaqueWithSortKey)]
    public void AFacingSprite_QueuesItsPlainMatrix_ForTheSortKey_AndItsScaleAndPosition(Mode mode)
    {
        _source = new Rectangle(8, 4, 48, 32);
        _origin = new Point(10, 6);
        var harness = new Harness();
        var orientation = Quaternion.CreateFromYawPitchRoll(0.6f, -0.3f, 0.25f);
        StaticSpriteComponent sprite = harness.Place(Placement.Root, mode, new Vector3(40f, -15f, 7f), new Vector3(2f, 3f, 1f), Vector3.Zero, orientation);
        sprite.Billboard = SpriteBillboardMode.FaceCamera;

        sprite.Submit(Rectangle.Empty);

        object entry = harness.SingleEntry();
        Assert.True(Harness.Read<bool>(entry, "FaceCamera"));
        //  The plain product is kept: the z of its translation orders the entry as before.
        AssertMatrix(LocalQuad(_source, _origin) * sprite.WorldMatrixWithScale, Harness.Read<Matrix>(entry, "WorldMatrix"));
        AssertPoint(new Vector3(2f, 3f, 1f), Harness.Read<Vector3>(entry, "FaceCameraScale"), "scale");
        AssertPoint(new Vector3(40f, -15f, 7f), Harness.Read<Vector3>(entry, "FaceCameraPosition"), "position");
        Assert.Equal(mode == Mode.OpaqueWithSortKey, Harness.Read<bool>(entry, "HasSortKey"));
    }

    [Theory]
    [InlineData(1f, 1f, 1f, 1f, false)]
    [InlineData(-1f, 1f, 1f, 1f, false)]
    [InlineData(1f, -1f, 1f, 1f, false)]
    [InlineData(-1f, -1f, 1f, 1f, false)]
    [InlineData(1f, 1f, -1f, 1f, false)]
    [InlineData(1f, 1f, 1f, -1f, false)]
    [InlineData(-1f, 1f, -1f, 1f, false)]
    [InlineData(-1f, 1f, 1f, -1f, false)]
    [InlineData(1f, 1f, -1f, 1f, true)]
    [InlineData(1f, -1f, -1f, 1f, true)]
    public void AFacingSprite_KeepsTheMirrorsOfItsScaleChain_ForEachView(float x, float y, float parentX, float parentY, bool turned)
    {
        _source = new Rectangle(0, 0, 16, 16);
        _origin = new Point(4, 4);
        var harness = new Harness();
        StaticSpriteComponent sprite = harness.Place(Placement.ChildEntity, Mode.Opaque, Vector3.Zero, new Vector3(2f * x, 3f * y, 1f),
            Vector3.Zero, turned ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.8f) : null,
            turned ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f) : null);
        sprite.SpatialParent!.LocalScale = new Vector3(parentX, parentY, 1f);
        sprite.Billboard = SpriteBillboardMode.FaceCamera;
        float signX = x * parentX;
        float signY = y * parentY;

        sprite.Submit(Rectangle.Empty);

        object entry = harness.SingleEntry();
        Assert.Equal(signX * signY < 0f, Harness.Read<bool>(entry, "NoCull"));
        Assert.False(harness.Renderer.SubmissionTwoSided);
        foreach (Vector3 eye in new[] { new Vector3(0f, 0f, 50f), new Vector3(30f, 10f, -50f) })
        {
            Matrix view = Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up);
            Matrix camera = SpriteRendererComponent.GetCameraRotation(in view);
            Matrix drawn = DrawnMatrix(harness, in view);
            AssertPoint(camera.Right * (signX * 16f * 2f), drawn.Right, "right axis");
            AssertPoint(camera.Up * (signY * 16f * 3f), drawn.Up, "up axis");
        }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AFacingSpriteUnderAnAttachmentOfAbsoluteScale_TakesNoMirrorFromAbove(bool absoluteScale, bool mirrored)
    {
        _source = new Rectangle(0, 0, 16, 16);
        _origin = Point.Zero;
        var harness = new Harness();
        StaticSpriteComponent sprite = harness.Place(Placement.Root, Mode.Opaque, Vector3.Zero, Vector3.One, Vector3.Zero);
        var attachment = new BoneAttachmentComponent { AbsoluteScale = absoluteScale };
        new TransformComponent { LocalScale = new Vector3(-1f, 1f, 1f) }.AddChildComponent(attachment);
        attachment.AddChildComponent(sprite);
        sprite.Billboard = SpriteBillboardMode.FaceCamera;

        sprite.Submit(Rectangle.Empty);

        Assert.Equal(mirrored, Harness.Read<Vector3>(harness.SingleEntry(), "FaceCameraScale").X < 0f);
    }

    [Fact]
    public void WithoutTheMode_TheEntryIsDrawnByItsWorldMatrix_AsBefore()
    {
        _source = new Rectangle(0, 0, 16, 16);
        _origin = new Point(8, 8);
        var harness = new Harness();
        StaticSpriteComponent sprite = harness.Place(Placement.Root, Mode.Opaque, new Vector3(4f, 5f, 6f), Vector3.One, Vector3.Zero,
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1f));

        sprite.Submit(Rectangle.Empty);

        object entry = harness.SingleEntry();
        Assert.False(Harness.Read<bool>(entry, "FaceCamera"));
        AssertMatrix(LocalQuad(_source, _origin) * sprite.WorldMatrixWithScale,
            DrawnMatrix(harness, Matrix.CreateLookAt(new Vector3(0f, 0f, 50f), Vector3.Zero, Vector3.Up)));
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(0.5f, -0.4f, 0.3f)]
    [InlineData(2.8f, 0.9f, -1.2f)]
    [InlineData(-1.7f, 0.2f, 2.4f)]
    public void AFacingSprite_IsDrawnAsASpriteChildOfTheCamera(float yaw, float pitch, float roll)
    {
        //  The reference: a picture child of a turned camera, which lies in a plane of the camera and faces it.
        var (childHarness, camera, plate) = PlaceUnderATiltedCamera(new Rectangle(0, 0, 64, 48), new Point(20, 30), 1.5f, new Vector3(500f, 80f, 300f));
        camera.LocalOrientation = Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll);
        plate.Submit(Rectangle.Empty);
        Matrix reference = childHarness.SingleWorldMatrix();

        //  The same picture in the world, at the place of the plate, turned its own way, in the mode.
        var harness = new Harness();
        StaticSpriteComponent sprite = harness.Place(Placement.Root, Mode.Blended, plate.WorldMatrixWithScale.Translation,
            new Vector3(1.5f, 1.5f, 1f), Vector3.Zero, Quaternion.CreateFromYawPitchRoll(1.1f, 0.7f, -0.5f));
        sprite.Billboard = SpriteBillboardMode.FaceCamera;
        sprite.Submit(Rectangle.Empty);

        AssertMatrix(reference, DrawnMatrix(harness, camera.ViewMatrix));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1.3f)]
    [InlineData(-2.6f)]
    public void AFacingSpriteUnderATurningParent_FollowsItsPosition_AndKeepsItsOrientationOnTheScreen(float parentTurn)
    {
        _source = new Rectangle(0, 0, 16, 16);
        _origin = new Point(8, 8);
        var harness = new Harness();
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, parentTurn);
        StaticSpriteComponent sprite = harness.Place(Placement.ChildEntity, Mode.Opaque, new Vector3(10f, 0f, 0f), new Vector3(2f, 2f, 1f),
            new Vector3(100f, 0f, 0f), parentOrientation: turn);
        sprite.Billboard = SpriteBillboardMode.FaceCamera;
        Matrix view = Matrix.CreateLookAt(new Vector3(100f, 40f, 200f), new Vector3(100f, 0f, 0f), Vector3.Up);

        sprite.Submit(Rectangle.Empty);
        Matrix drawn = DrawnMatrix(harness, view);

        //  The position follows the parent: 10 units along its turned x.
        Vector3 centre = Vector3.Transform(Vector3.Zero, drawn);
        AssertPoint(new Vector3(100f, 0f, 0f) + Vector3.Transform(new Vector3(10f, 0f, 0f), turn), centre, "centre");
        //  In the view, the quad keeps the axes of the camera whatever the turn of the parent.
        Vector3 right = Vector3.TransformNormal(Vector3.UnitX, drawn * view);
        Vector3 up = Vector3.TransformNormal(Vector3.UnitY, drawn * view);
        AssertPoint(new Vector3(32f, 0f, 0f), right, "right edge");
        AssertPoint(new Vector3(0f, 32f, 0f), up, "up edge");
    }

    [Fact]
    public void TheMode_DoesNotChangeTheTransformOfTheComponent()
    {
        _source = new Rectangle(0, 0, 16, 16);
        _origin = new Point(8, 8);
        var harness = new Harness();
        var orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.9f);
        StaticSpriteComponent sprite = harness.Place(Placement.Root, Mode.Opaque, new Vector3(1f, 2f, 3f), Vector3.One, Vector3.Zero, orientation);
        Matrix before = sprite.WorldMatrixWithScale;
        Vector3 position = sprite.Position;
        Quaternion worldOrientation = sprite.Orientation;

        sprite.Billboard = SpriteBillboardMode.FaceCamera;
        sprite.Submit(Rectangle.Empty);

        //  The collision bodies are placed from Position, Orientation and Scale (StaticSpriteComponent.Update): unchanged.
        Assert.Equal(orientation, sprite.LocalOrientation);
        Assert.Equal(before, sprite.WorldMatrixWithScale);
        Assert.Equal(position, sprite.Position);
        Assert.Equal(worldOrientation, sprite.Orientation);
    }

    [Fact]
    public void SubmittingAFacingSprite_AndBuildingItsDrawnMatrix_AllocateNothing()
    {
        var (harness, camera, plate) = PlaceUnderATiltedCamera(new Rectangle(0, 0, 64, 48), new Point(32, 24), 1f, new Vector3(500f, 80f, 300f));
        plate.Billboard = SpriteBillboardMode.FaceCamera;
        Matrix view = camera.ViewMatrix;
        for (int index = 0; index < 256; index++)
        {
            plate.Submit(Rectangle.Empty);
        }

        harness.Queue.Clear();
        var quad = Matrix.CreateScale(64f, 48f, 1f);
        Matrix drawn = default;

        long before = AllocationWindow.Start();
        for (int index = 0; index < 200; index++)
        {
            plate.Submit(Rectangle.Empty);
            Matrix rotation = SpriteRendererComponent.GetCameraRotation(in view);
            drawn = SpriteRendererComponent.GetFaceCameraWorld(in quad, Vector3.One, in rotation, new Vector3(index, 0f, 0f));
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.NotEqual(default, drawn);
    }

    // ---- Harness ----

    private static JObject SpriteNode(Mode mode)
    {
        bool blended = mode is Mode.Blended or Mode.BlendedWithDrawOrder or Mode.BlendedWithSortKey;
        bool withDrawOrder = mode is Mode.OpaqueWithDrawOrder or Mode.BlendedWithDrawOrder;
        var sprite = new StaticSpriteComponent { DrawOrder = withDrawOrder ? 3 : 0 };
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { Name = "Unit", RootComponent = sprite }, node);
        var root = (JObject)node["root_component"]!;
        root["spriteDataName"] = SpriteName;
        if (blended)
        {
            root["blend_mode"] = "AlphaBlend";
        }

        return node;
    }

    private sealed class SpriteDataLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
            => new SpriteData { SpriteSheetAssetId = SheetId, PositionInTexture = _source, Origin = _origin };

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class SheetLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => new Texture(ImageId, null);

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class ImageLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
            => RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class Harness
    {
        private readonly World _world;
        private readonly SpriteRendererComponent _renderer;

        public Harness()
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(componentsField);
            componentsField!.SetValue(game, new GameComponentCollection());

            var manager = new AssetContentManager();
            manager.RegisterAssetLoader(typeof(SpriteData), new SpriteDataLoader());
            manager.RegisterAssetLoader(typeof(Texture), new SheetLoader());
            manager.RegisterAssetLoader(typeof(Texture2D), new ImageLoader());
            SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), manager);
            //  An editor policy: the screen size then comes from two fields, so a camera can join the world with no device.
            game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, 1280);
            typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, 720);

            _renderer = new SpriteRendererComponent(game);
            _world = new World();
            SetBackingField(_world, nameof(World.Game), game);
        }

        public World World => _world;

        public SpriteRendererComponent Renderer => _renderer;

        public Sprite SpriteOf(StaticSpriteComponent component)
        {
            var field = typeof(StaticSpriteComponent).GetField("_sprite", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            return (Sprite)field!.GetValue(component)!;
        }

        public object SingleEntry()
        {
            Assert.Single(Queue);
            return Queue[0]!;
        }

        public static T Read<T>(object entry, string name)
        {
            var field = entry.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(field);
            return (T)field!.GetValue(entry)!;
        }

        public System.Collections.IList Queue
        {
            get
            {
                var field = typeof(SpriteRendererComponent).GetField("_spriteDatas", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(field);
                return (System.Collections.IList)field!.GetValue(_renderer)!;
            }
        }

        public Matrix SingleWorldMatrix()
        {
            Assert.Single(Queue);
            object entry = Queue[0]!;
            var field = entry.GetType().GetField("WorldMatrix", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(field);
            return (Matrix)field!.GetValue(entry)!;
        }

        /// <summary>
        /// Builds the sprite at its place: root of its entity, child component of an inert root, or root of an entity
        /// that is the child of another entity. The parents carry a position only.
        /// </summary>
        public StaticSpriteComponent Place(Placement placement, Mode mode, Vector3 position, Vector3 scale, Vector3 parentPosition,
            Quaternion? orientation = null, Quaternion? parentOrientation = null)
        {
            var spriteEntity = new Entity();
            spriteEntity.Load(SpriteNode(mode));
            var sprite = (StaticSpriteComponent)spriteEntity.RootComponent!;
            sprite.LocalPosition = position;
            sprite.LocalScale = scale;
            if (orientation.HasValue)
            {
                sprite.LocalOrientation = orientation.Value;
            }
            if (mode is Mode.OpaqueWithSortKey or Mode.BlendedWithSortKey)
            {
                spriteEntity.AddComponent(new DepthSortable2DComponent());
            }

            switch (placement)
            {
                case Placement.Root:
                    Initialise(spriteEntity);
                    return sprite;

                case Placement.ChildComponent:
                {
                    spriteEntity.RootComponent = null;
                    var root = new TransformComponent { LocalPosition = parentPosition };
                    var entity = new Entity { Name = "Holder", RootComponent = root };
                    root.AddChildComponent(sprite);
                    Initialise(entity);
                    return sprite;
                }

                default:
                {
                    var parentRoot = new TransformComponent { LocalPosition = parentPosition };
                    if (parentOrientation.HasValue)
                    {
                        parentRoot.LocalOrientation = parentOrientation.Value;
                    }

                    var parent = new Entity { Name = "Parent", RootComponent = parentRoot };
                    parent.AddChild(spriteEntity);
                    Initialise(parent);
                    return sprite;
                }
            }
        }

        public void Initialise(Entity entity)
        {
            entity.Initialize();
            entity.InitializeWithWorld(_world);
        }

        private static void SetBackingField(object instance, string propertyName, object value)
        {
            var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            field!.SetValue(instance, value);
        }
    }
}
