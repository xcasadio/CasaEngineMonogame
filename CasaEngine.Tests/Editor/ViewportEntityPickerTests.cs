#nullable enable
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Editor.Runtime;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0592: the entities drawn under a ray, nearest first.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportEntityPickerTests
{
    private readonly World _world = new();
    private readonly List<Entity> _hits = [];

    private static Ray Down(float x, float y = 0f, float from = 50f) => new(new Vector3(x, y, from), -Vector3.UnitZ);

    private Entity[] Pick(Ray ray, bool includeHidden = true)
    {
        ViewportEntityPicker.Pick(_world, in ray, includeHidden, _hits);
        return [.. _hits];
    }

    private Entity Add(SceneComponent root, Vector3 position = default, string name = "entity")
    {
        var entity = new Entity { Name = name, RootComponent = root };
        root.LocalPosition = position;
        _world.Entities.Add(entity);
        return entity;
    }

    // A point added by a click in a preview rests on what is under the entity, not on the entity that the path moves.
    [Fact]
    public void TheNearestSurface_LooksThroughTheIgnoredEntityAndItsChildren()
    {
        Add(Model(0f), name: "ground");
        Entity moved = Add(Model(0f), new Vector3(0f, 0f, 2f), "moved");
        var child = new Entity { Name = "carried", RootComponent = Model(0f) };
        child.RootComponent.LocalPosition = new Vector3(0f, 0f, 1f);
        moved.AddChild(child);
        Ray ray = Down(0f);

        Assert.Equal(47f, ViewportEntityPicker.NearestSurfaceDistance(_world, in ray, false)!.Value, 3);
        Assert.Equal(50f, ViewportEntityPicker.NearestSurfaceDistance(_world, in ray, false, ignored: moved)!.Value, 3);
    }

    // A unit quad facing +Z, centred on (x, 0, 0).
    internal static StaticModelMesh Quad(float x)
    {
        var vertices = new[] { (-0.5f, -0.5f), (0.5f, -0.5f), (0.5f, 0.5f), (-0.5f, 0.5f) }
            .Select(corner => new VertexPositionNormalTexture(new Vector3(x + corner.Item1, corner.Item2, 0f), Vector3.UnitZ, Vector2.Zero))
            .ToArray();
        var mesh = new StaticModelMesh();
        mesh.SubMeshes.Add(new SubMesh { IndexStart = 0, PrimitiveCount = 2 });
        // Clockwise seen from +Z: the face the renderer draws.
        mesh.SetData(vertices, new uint[] { 0, 2, 1, 0, 3, 2 });
        return mesh;
    }

    private static StaticModelComponent Model(params float[] quads)
    {
        var model = new StaticModelComponent { StaticModel = new StaticModel() };
        foreach (float x in quads)
        {
            var mesh = Quad(x);
            model.StaticModel.Meshes.Add(mesh);
            model.AddChildComponent(new StaticModelSubMeshComponent { ModelMesh = mesh, IsGeneratedFromModel = true });
        }

        return model;
    }

    [Fact]
    public void ARotatedBar_IsTakenOnItsTriangles_NotInsideItsBox()
    {
        var model = Model(-1f, 0f, 1f);
        var bar = Add(model);
        model.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver4);

        Assert.Equal([bar], Pick(Down(0f)));
        Assert.Empty(Pick(Down(1f, -1f)));
    }

    [Fact]
    public void AHoleOfAModel_LetsTheRayThrough()
    {
        Add(Model(-2f, 2f));

        Assert.Empty(Pick(Down(0f)));
    }

    [Fact]
    public void ACulledFace_IsNotTaken_AndAMirroringScaleReversesIt()
    {
        var model = Model(0f);
        var wall = Add(model);
        var up = new Ray(new Vector3(0, 0, -10), Vector3.UnitZ);

        Assert.Empty(Pick(up));

        model.Scale = new Vector3(-1f, 1f, 1f);

        Assert.Empty(Pick(Down(0f)));
        Assert.Equal([wall], Pick(up));
    }

    [Fact]
    public void AMeshFarFromItsRoot_AndAMeshUnderAPhysicsBody_AreTakenWhereTheyAreDrawn()
    {
        var far = Model(20f);
        var root = new TransformComponent();
        var offset = Add(root);
        root.AddChildComponent(far);
        var body = new CollisionComponent();
        var physical = Add(body, new Vector3(0, 10, 0));
        body.AddChildComponent(Model(0f));

        Assert.Equal([offset], Pick(Down(20f)));
        Assert.Equal([physical], Pick(Down(0f, 10f)));
        // The marker of the root does not count: the entity draws something.
        Assert.Empty(Pick(Down(0f)));
    }

    [Fact]
    public void ABoxThatHoldsTheCamera_IsIgnored_AndARoomIsMetBehindItsFurniture()
    {
        var volume = new TransformComponent();
        Add(volume).RootComponent!.Scale = new Vector3(100f);
        var room = Add(Model(0f), new Vector3(0, 0, -10));
        room.RootComponent!.Scale = new Vector3(20f, 20f, 1f);
        var chair = Add(Model(0f));

        Assert.Equal([chair, room], Pick(Down(0f)));
    }

    [Fact]
    public void AnAnimatedMesh_IsTakenByTheBoxesOfItsJoints_InItsPose()
    {
        var mesh = UIWorldAnchorReaderTests.NewMesh();
        var rigged = mesh.RiggedModel!;
        rigged.Meshes =
        [
            new RiggedModel.RiggedModelMesh
            {
                NodeRefContainingAnimatedTransform = rigged.RootNodeOfTree,
                Vertices = [Vertex(-0.5f, -0.5f), Vertex(0.5f, -0.5f), Vertex(0.5f, 0.5f)],
                Indices = [0, 1, 2],
                Min = new Vector3(-0.5f, -0.5f, 0f),
                Max = new Vector3(0.5f, 0.5f, 0f),
            },
        ];
        var component = new SkinnedMeshComponent { SkinnedMesh = mesh };
        var walker = Add(component);
        var runtime = (SkinnedMeshAnimationRuntime?)ViewportSelectionRig.Get(component, "_animationRuntime");
        var palette = runtime?.SkinningPalette ?? rigged.GlobalShaderMatrixs;
        palette[0] = Matrix.CreateTranslation(10f, 0f, 0f);

        Assert.Equal([walker], Pick(Down(10f)));
        Assert.Empty(Pick(Down(0f)));

        static VertexPositionTextureNormalTangentWeights Vertex(float x, float y) => new()
        {
            Position = new Vector3(x, y, 0f),
            BlendIndices = Vector4.Zero,
            BlendWeights = new Vector4(1f, 0f, 0f, 0f),
        };
    }

    [Fact]
    public void ASprite_IsTakenByItsWholeBox()
    {
        var component = new StaticSpriteComponent();
        ViewportSelectionRig.Set(component, "_spriteData", new SpriteData { PositionInTexture = new Rectangle(0, 0, 8, 8) });
        var sprite = Add(component);

        // Far from the unit marker, inside the eight pixels of the sprite.
        Assert.Equal([sprite], Pick(Down(7f, -7f)));
    }

    [Fact]
    public void ATileMap_IsTakenByItsWholeBox()
    {
        var component = new TileMapComponent
        {
            TileMapData = new TileMapData { MapSize = new CasaEngine.Core.Math.Size(4, 4) },
            TileSetData = new TileSetData { TileSize = new CasaEngine.Core.Math.Size(8, 8) },
        };
        var map = Add(component);

        Assert.Equal([map], Pick(Down(30f, -30f)));
    }

    [Fact]
    public void AnEntityWhoseAssetIsMissing_KeepsItsMarker()
    {
        var model = Add(new StaticModelComponent(), new Vector3(0, 0, 0), "model");
        var animated = Add(new SkinnedMeshComponent(), new Vector3(5, 0, 0), "animated");
        var sprite = Add(new StaticSpriteComponent(), new Vector3(10, 0, 0), "sprite");

        Assert.Equal([model], Pick(Down(0f)));
        Assert.Equal([animated], Pick(Down(5f)));
        Assert.Equal([sprite], Pick(Down(10f)));
    }

    [Fact]
    public void AChildEntity_IsFound_AndAHiddenEntityIsLeftOutWithItsChildren()
    {
        var parent = Add(new TransformComponent(), new Vector3(100, 0, 0), "parent");
        var child = new Entity { Name = "child", RootComponent = Model(0f) };
        parent.AddChild(child);
        child.RootComponent.LocalPosition = new Vector3(3, 0, 0);

        Assert.Equal([child], Pick(Down(103f)));

        parent.IsVisible = false;

        Assert.Empty(Pick(Down(103f), includeHidden: false));
        Assert.Equal([child], Pick(Down(103f)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADisabledEntity_IsNotTaken_UntilItIsEnabledAgain(bool includeHidden)
    {
        var front = Add(Model(0f), new Vector3(0, 0, 10), "front");
        var behind = Add(Model(0f), name: "behind");
        front.IsEnabled = false;

        Assert.Equal([behind], Pick(Down(0f), includeHidden));

        front.IsEnabled = true;

        Assert.Equal([front, behind], Pick(Down(0f), includeHidden));
    }

    [Fact]
    public void AChildOfADisabledEntity_IsNotTaken()
    {
        var parent = Add(new TransformComponent(), new Vector3(100, 0, 0), "parent");
        var child = new Entity { Name = "child", RootComponent = Model(0f) };
        parent.AddChild(child);
        child.RootComponent.LocalPosition = new Vector3(3, 0, 0);
        parent.IsEnabled = false;

        Assert.Empty(Pick(Down(103f)));

        parent.IsEnabled = true;

        Assert.Equal([child], Pick(Down(103f)));
    }

    [Fact]
    public void AnOrthographicRay_FindsWhatIsUnderThePointer()
    {
        var entity = Add(Model(3f));
        var viewport = new Viewport(0, 0, 800, 600);
        var view = Matrix.CreateLookAt(new Vector3(0, 0, 50), Vector3.Zero, Vector3.Up);
        var projection = Matrix.CreateOrthographic(80f, 60f, 0.1f, 1000f);

        Assert.Equal([entity], Pick(RayHelper.CalculateRayFromScreenCoordinate(new Vector2(430, 300), projection, view, viewport)));
    }

    [Fact]
    public void Entities_ComeNearestFirst_AndTheLastOfTheWorldFirstAtTheSameDistance()
    {
        var far = Add(Model(0f), name: "far");
        var first = Add(Model(0f), new Vector3(0, 0, 5), "first");
        var second = Add(Model(0f), new Vector3(0, 0, 5), "second");

        Assert.Equal([second, first, far], Pick(Down(0f)));
    }

    private Entity Sprite(string name, int drawOrder = 0, float z = 0f, DepthSortable2DComponent? sortable = null)
    {
        var component = new StaticSpriteComponent { DrawOrder = drawOrder };
        ViewportSelectionRig.Set(component, "_spriteData", new SpriteData { PositionInTexture = new Rectangle(0, 0, 8, 8) });
        var entity = Add(component, new Vector3(0, 0, z), name);
        if (sortable != null)
        {
            entity.AddComponent(sortable);
        }

        return entity;
    }

    private static Ray OnTheSprites => Down(4f, -4f);

    // As the renderer: the larger draw order is drawn over the others, whatever the order of the world.
    [Fact]
    public void AtTheSameZ_TheSpriteDrawnOverTheOthersComesFirst()
    {
        var red = Sprite("red", drawOrder: 2);
        var blue = Sprite("blue", drawOrder: 0);
        var green = Sprite("green", drawOrder: 1);

        Assert.Equal([red, green, blue], Pick(OnTheSprites));
    }

    [Fact]
    public void ATranslucentSprite_IsDrawnOverAnOpaqueOneOfTheSameZ()
    {
        var wall = Sprite("wall", drawOrder: 5);
        var glass = Sprite("glass");
        ((StaticSpriteComponent)glass.RootComponent!).Translucent = true;

        Assert.Equal([glass, wall], Pick(OnTheSprites));
    }

    private Entity Translucent(string name, int drawOrder, float z, DepthSortable2DComponent? sortable = null)
    {
        var entity = Sprite(name, drawOrder, z, sortable);
        ((StaticSpriteComponent)entity.RootComponent!).Translucent = true;
        return entity;
    }

    // The renderer sorts the translucent sprites by draw order before their depth, and they write none.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATranslucentSpriteOfALargerDrawOrder_IsOverANearerOne(bool keyed)
    {
        DepthSortable2DComponent? Key() => keyed ? new DepthSortable2DComponent { SortMode = DepthSortMode2D.None, StableId = 1 } : null;
        var near = Translucent("near", 0, 5f, Key());
        var far = Translucent("far", keyed ? 0 : 1, 0f, keyed ? new DepthSortable2DComponent { OrderInLayer = 1 } : null);

        Assert.Equal([far, near], Pick(OnTheSprites));
    }

    [Fact]
    public void ATranslucentSprite_StaysBehindWhatIsOpaqueInFrontOfIt()
    {
        var glass = Translucent("glass", 9, 0f);
        var wall = Sprite("wall", z: 5f);
        var front = Translucent("front", 0, 10f);

        Assert.Equal([front, wall, glass], Pick(OnTheSprites));
    }

    // Drawn later by its key, the opaque sprite passes the depth the translucent one did not write.
    [Fact]
    public void AnOpaqueSpriteOfALaterKey_CoversANearerTranslucentOne()
    {
        var glass = Translucent("glass", 0, 5f, new DepthSortable2DComponent { OrderInLayer = 1 });
        var cover = Sprite("cover", z: 0f, sortable: new DepthSortable2DComponent { OrderInLayer = 2 });

        Assert.Equal([cover, glass], Pick(OnTheSprites));
    }

    [Fact]
    public void AnEntityOfSeveralSprites_CountsByTheOneOnTop()
    {
        var two = Sprite("two", drawOrder: 0);
        var above = new StaticSpriteComponent { DrawOrder = 5 };
        ViewportSelectionRig.Set(above, "_spriteData", new SpriteData { PositionInTexture = new Rectangle(0, 0, 8, 8) });
        two.RootComponent!.AddChildComponent(above);
        var one = Sprite("one", drawOrder: 3);

        Assert.Equal([two, one], Pick(OnTheSprites));
    }

    // The renderer draws the parts of an animated sprite in the plane XY, whatever the entity is turned by.
    [Fact]
    public void AnAnimatedSpriteOfATurnedEntity_IsTakenWhereItIsDrawn()
    {
        var spriteId = Guid.NewGuid();
        var animation = new Animation2dData();
        animation.Parts.Add(new Animation2dPartData { Id = "body", DefaultSpriteId = spriteId });
        var component = new AnimatedSpriteComponent();
        var entity = Add(component, name: "animated");
        component.AddAnimation(new Animation2d(animation));
        component.SetCurrentAnimation(0, true);
        var data = (Dictionary<Guid, SpriteData>)ViewportSelectionRig.Get(component, "_spriteDataById")!;
        data[spriteId] = new SpriteData { PositionInTexture = new Rectangle(0, 0, 8, 8) };
        component.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2);

        Assert.Equal([entity], Pick(OnTheSprites));
    }

    // Under a flattened parent the matrix of a turned mesh is singular only up to rounding.
    [Fact]
    public void AModelTurnedUnderAFlattenedParent_IsStillTaken()
    {
        for (int degrees = 1; degrees < 80; degrees += 3)
        {
            _world.Entities.Clear();
            var parent = new TransformComponent
            {
                LocalScale = new Vector3(1, 1, 0),
                LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.3f, 0.2f, MathHelper.ToRadians(degrees)),
            };
            var model = Model(0f);
            var entity = Add(parent);
            parent.AddChildComponent(model);
            model.LocalOrientation = Quaternion.CreateFromYawPitchRoll(
                MathHelper.ToRadians(degrees), MathHelper.ToRadians(degrees * 0.7f), MathHelper.ToRadians(degrees * 0.3f));

            Assert.True(Pick(Down(0.01f, 0.01f)).SequenceEqual([entity]), $"{degrees} degrees");
        }
    }

    [Fact]
    public void TheSortKeyOfTwoDimensions_DecidesBeforeTheDrawOrder()
    {
        var middle = Sprite("middle", sortable: new DepthSortable2DComponent { OrderInLayer = 2 });
        var top = Sprite("top", sortable: new DepthSortable2DComponent { OrderInLayer = 3 });
        var bottom = Sprite("bottom", drawOrder: 9, sortable: new DepthSortable2DComponent { OrderInLayer = 1 });

        Assert.Equal([top, middle, bottom], Pick(OnTheSprites));
    }

    [Fact]
    public void TheThicknessOfASprite_DoesNotGrowWithItsScale()
    {
        var thick = Sprite("thick");
        thick.RootComponent!.LocalScale = new Vector3(1, 1, 10);
        var front = Sprite("front", z: 0.5f);

        Assert.Equal([front, thick], Pick(OnTheSprites));
    }

    [Fact]
    public void ABackgroundModel_ComesAfterEverythingElse_ByItsPriority()
    {
        var sky = Add(Background(0), new Vector3(0, 0, 40), "sky");
        var far = Add(Background(1), new Vector3(0, 0, -5), "far");
        var subject = Add(Model(0f), name: "object");

        Assert.Equal([subject, far, sky], Pick(Down(0f)));
    }

    private static StaticModelComponent Background(int priority)
    {
        var model = Model(0f);
        model.RenderLayer = MeshRenderLayer.Background;
        model.BackgroundPriority = priority;
        return model;
    }

    [Fact]
    public void AFlattenedModel_IsStillTaken()
    {
        var flat = Add(Model(0f), name: "flat");
        flat.RootComponent!.LocalScale = new Vector3(1, 1, 0);

        Assert.Equal([flat], Pick(Down(0f)));
    }

    public static TheoryData<Type> SceneComponentKinds()
    {
        var data = new TheoryData<Type>();
        foreach (var type in typeof(SceneComponent).Assembly.GetTypes()
                     .Where(type => type.IsSubclassOf(typeof(SceneComponent)) && !type.IsAbstract && type.IsPublic)
                     .OrderBy(type => type.Name, StringComparer.Ordinal))
        {
            data.Add(type);
        }

        return data;
    }

    // A kind added without a rule of its own fails here when a click cannot take an entity that only has it.
    [Theory]
    [MemberData(nameof(SceneComponentKinds))]
    public void AnEntityWithOnlyThisComponent_IsTakenByAClickOnItsCentre(Type kind)
    {
        var entity = Add((SceneComponent)Activator.CreateInstance(kind)!);
        var box = entity.RootComponent!.BoundingBox;
        var centre = (box.Min + box.Max) * 0.5f;

        Assert.Equal([entity], Pick(Down(centre.X, centre.Y)));
    }
}
