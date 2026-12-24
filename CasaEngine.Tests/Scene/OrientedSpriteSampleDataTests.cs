using System.Drawing;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// Guards the data of Projects/OrientedSpriteSample (ADR-0151, ADR-0152): a tilted, rolled perspective camera posed far from
/// the origin of the world, two sprites that are its child components (a far picture and a near picture with a cut-out), a box
/// and a turned sprite standing in the world between the two pictures. Running it in the Launcher proves the drawing; this
/// proves the data hangs together: the committed images hold the pixels of the generator, the camera is the root component of
/// its entity and does not see the origin of the world, the recorded scale of each picture is the one the formula gives for the
/// field of view and the height of the frame, the box lies between the two pictures and shows through the cut-out, the turned
/// sprite is seen from the front, and every reference resolves in the sample's own catalogue.
/// </summary>
public class OrientedSpriteSampleDataTests
{
    private const string ProjectFolder = "OrientedSpriteSample";

    [Fact]
    public void TheCommittedImages_HoldThePixelsOfTheGenerator()
    {
        AssertPixels("far.png", OrientedSpriteSampleImages.PictureWidth, OrientedSpriteSampleImages.PictureHeight,
            OrientedSpriteSampleImages.FarPixel);
        AssertPixels("near.png", OrientedSpriteSampleImages.PictureWidth, OrientedSpriteSampleImages.PictureHeight,
            OrientedSpriteSampleImages.NearPixel);
        AssertPixels("turned.png", OrientedSpriteSampleImages.TurnedSize, OrientedSpriteSampleImages.TurnedSize,
            OrientedSpriteSampleImages.TurnedPixel);
        AssertPixels("box.png", OrientedSpriteSampleImages.BoxTextureSize, OrientedSpriteSampleImages.BoxTextureSize,
            OrientedSpriteSampleImages.BoxPixel);
        AssertPixels("figure.png", OrientedSpriteSampleImages.FigureSheetWidth, OrientedSpriteSampleImages.FigureStepHeight,
            OrientedSpriteSampleImages.FigurePixel);
    }

    [Fact]
    public void TheNearPicture_IsOpaqueAroundACutOutThatIsFullyTransparent()
    {
        for (var y = 0; y < OrientedSpriteSampleImages.PictureHeight; y++)
        {
            for (var x = 0; x < OrientedSpriteSampleImages.PictureWidth; x++)
            {
                bool inCutout = x >= OrientedSpriteSampleImages.CutoutLeft && x < OrientedSpriteSampleImages.CutoutLeft + OrientedSpriteSampleImages.CutoutWidth
                    && y >= OrientedSpriteSampleImages.CutoutTop && y < OrientedSpriteSampleImages.CutoutTop + OrientedSpriteSampleImages.CutoutHeight;
                Assert.Equal(inCutout ? 0 : 255, OrientedSpriteSampleImages.NearPixel(x, y).A);
            }
        }
    }

    [Fact]
    public void TheCamera_IsTheRootComponentOfItsEntity_AndLoadsAsAPerspectiveCamera()
    {
        var root = (JObject)Entities()["camera"]["root_component"]!;
        var camera = LoadCamera();

        Assert.Equal("PerspectiveCameraComponent", (string?)root["type"]);
        Assert.Equal(PerspectiveCameraComponent.DefaultFieldOfView, camera.FieldOfView, 1e-6f);
        Assert.Equal(Vector2.Zero, camera.PictureOffset);
        Assert.Equal(OrientedSpriteSampleImages.FrameWidth, camera.Viewport.Width);
        Assert.Equal(OrientedSpriteSampleImages.FrameHeight, camera.Viewport.Height);
    }

    [Fact]
    public void TheProject_AsksForTheResolutionTheScalesAreComputedFor()
    {
        var project = Project();

        Assert.Equal(OrientedSpriteSampleImages.FrameWidth, (int)project["DebugWidth"]!);
        Assert.Equal(OrientedSpriteSampleImages.FrameHeight, (int)project["DebugHeight"]!);
    }

    [Fact]
    public void TheCamera_HasYawPitchAndRoll_SoThatNoneOfItsAxesIsAnAxisOfTheWorld()
    {
        var orientation = LoadCamera().LocalOrientation;
        var right = Vector3.Transform(Vector3.Right, orientation);
        var up = Vector3.Transform(Vector3.Up, orientation);
        var forward = Vector3.Transform(Vector3.Forward, orientation);

        foreach (var axis in new[] { right, up, forward })
        {
            Assert.True(MathF.Max(MathF.Abs(axis.X), MathF.Max(MathF.Abs(axis.Y), MathF.Abs(axis.Z))) < 0.95f, axis.ToString());
        }

        Assert.True(MathF.Abs(forward.X) > 0.1f || MathF.Abs(forward.Z) > 0.1f, "yaw");
        Assert.True(MathF.Abs(forward.Y) > 0.1f, "pitch");
        Assert.True(MathF.Abs(right.Y) > 0.1f, "roll");
    }

    [Fact]
    public void TheOriginOfTheWorld_IsOutsideTheFrustumOfTheCamera()
    {
        var camera = LoadCamera();
        var frustum = new BoundingFrustum(camera.ViewMatrix * camera.ProjectionMatrix);

        Assert.Equal(ContainmentType.Disjoint, frustum.Contains(Vector3.Zero));
        Assert.True(camera.LocalPosition.Length() > 500f, "The camera must stand far from the origin of the world.");
    }

    [Fact]
    public void TheTwoPictures_AreChildComponentsOfTheCamera_AtMinusDOnItsViewingAxis()
    {
        var children = ChildSprites();

        Assert.Equal(2, children.Count);
        foreach (var child in children.Values)
        {
            var position = ReadVector(child["coordinates"]!["position"]!);
            Assert.Equal(0f, position.X);
            Assert.Equal(0f, position.Y);
            Assert.True(position.Z < 0f);
            Assert.Equal(Quaternion.Identity, ReadQuaternion(child["coordinates"]!["rotation"]!));
            Assert.Equal("Opaque", (string?)child["blend_mode"]);
        }

        Assert.True(Distance(children["far-picture"]) > Distance(children["near-picture"]));
        Assert.True(Distance(children["near-picture"]) > 1f, "The near picture must be beyond the near plane.");
        Assert.True(Distance(children["far-picture"]) < LoadCamera().FarPlane);

        // They load as the child components of the camera.
        var camera = LoadCamera();
        Assert.Equal(2, camera.Children.OfType<StaticSpriteComponent>().Count());
    }

    [Fact]
    public void TheScaleOfEachPicture_IsOnePictureOnePixelPerFramePixel()
    {
        var camera = LoadCamera();
        var children = ChildSprites();

        foreach (var (spriteName, child) in children)
        {
            float distance = Distance(child);
            float expected = 2f * distance * MathF.Tan(camera.FieldOfView * 0.5f) / OrientedSpriteSampleImages.FrameHeight;
            var scale = ReadVector(child["coordinates"]!["scale"]!);
            var sprite = LoadSprite(spriteName);

            Assert.True(MathF.Abs(scale.X - expected) <= 1e-4f * expected, $"{spriteName}: scale x {scale.X}, expected {expected}");
            Assert.True(MathF.Abs(scale.Y - expected) <= 1e-4f * expected, $"{spriteName}: scale y {scale.Y}, expected {expected}");
            Assert.Equal(1f, scale.Z);

            // Larger than the frame in both directions, and centred on its origin.
            Assert.True((int)sprite["location"]!["w"]! > OrientedSpriteSampleImages.FrameWidth);
            Assert.True((int)sprite["location"]!["h"]! > OrientedSpriteSampleImages.FrameHeight);
            Assert.Equal((int)sprite["location"]!["w"]! / 2, (int)sprite["hotspot"]!["x"]!);
            Assert.Equal((int)sprite["location"]!["h"]! / 2, (int)sprite["hotspot"]!["y"]!);
        }
    }

    [Fact]
    public void TheBox_LiesBetweenTheTwoPictures_AlongTheViewingAxis_AndShowsThroughTheCutOut()
    {
        var camera = LoadCamera();
        var children = ChildSprites();
        var box = Entities()["box"]["root_component"]!["coordinates"]!;
        var boxPosition = ReadVector(box["position"]!);
        float boxSize = (float)box["scale"]!["x"]!;
        var forward = Vector3.Transform(Vector3.Forward, camera.LocalOrientation);

        float depth = Vector3.Dot(boxPosition - camera.LocalPosition, forward);
        float halfDiagonal = boxSize * 0.5f * MathF.Sqrt(3f);

        Assert.True(depth > Distance(children["near-picture"]));
        Assert.True(depth < Distance(children["far-picture"]));
        // The whole box, not only its centre.
        Assert.True(depth - halfDiagonal > Distance(children["near-picture"]));
        Assert.True(depth + halfDiagonal < Distance(children["far-picture"]));

        AssertShowsThroughTheCutOut(camera, boxPosition, boxSize);
    }

    [Fact]
    public void TheTurnedSprite_IsATurnedRootComponent_SeenFromItsFront_ThroughTheCutOut()
    {
        var camera = LoadCamera();
        var children = ChildSprites();
        var node = Entities()["turned-sprite"]["root_component"]!;
        var position = ReadVector(node["coordinates"]!["position"]!);
        var orientation = ReadQuaternion(node["coordinates"]!["rotation"]!);
        var forward = Vector3.Transform(Vector3.Forward, camera.LocalOrientation);

        Assert.Equal("StaticSpriteComponent", (string?)node["type"]);
        Assert.Empty((JArray)node["children_component"]!);
        Assert.NotEqual(Quaternion.Identity, orientation);
        Assert.True(MathF.Abs(orientation.W) < 0.999f, "The rotation must be a real turn.");

        // The quad of a sprite faces its local +Z; the faces that look away from the camera are culled.
        var normal = Vector3.Transform(Vector3.UnitZ, orientation);
        var towardsCamera = Vector3.Normalize(camera.LocalPosition - position);
        Assert.True(Vector3.Dot(normal, towardsCamera) > 0.2f, "The turned sprite must be seen from its front.");

        float depth = Vector3.Dot(position - camera.LocalPosition, forward);
        Assert.True(depth > Distance(children["near-picture"]));
        Assert.True(depth < Distance(children["far-picture"]));

        float size = OrientedSpriteSampleImages.TurnedSize * (float)node["coordinates"]!["scale"]!["x"]!;
        AssertShowsThroughTheCutOut(camera, position, size);
    }

    [Fact]
    public void EveryReference_ResolvesInTheCatalogue()
    {
        var catalog = Catalog();
        var entities = Entities();

        var spriteNames = ChildSprites().Keys
            .Append((string)entities["turned-sprite"]["root_component"]!["spriteDataName"]!)
            .ToList();
        Assert.Equal(3, spriteNames.Distinct().Count());

        foreach (var spriteName in spriteNames)
        {
            var sprite = LoadCatalogued(catalog, info => (string?)info["name"] == spriteName, "sprite");
            var sheet = LoadCatalogued(catalog, info => (string?)info["id"] == (string?)sprite["sprite_sheet_asset_id"], "texture");
            AssertCatalogued(catalog, (string?)sheet["texture_asset_id"], "png");
        }

        var boxRoot = entities["box"]["root_component"]!;
        AssertCatalogued(catalog, (string?)boxRoot["static_model_asset_id"], "staticmodel");
        var materialId = (string?)boxRoot["material_slot_overrides"]![0]!["material_asset_id"];
        var material = LoadCatalogued(catalog, info => (string?)info["id"] == materialId, "material");
        Assert.Equal("unlit-texture", (string?)material["definition_id"]);
        var texture = LoadCatalogued(catalog, info => (string?)info["id"] == (string?)material["properties"]!["base_color_texture"], "texture");
        AssertCatalogued(catalog, (string?)texture["texture_asset_id"], "png");
    }

    [Fact]
    public void EveryCataloguedFile_ExistsAndEveryIdAndNameIsUnique()
    {
        var catalog = Catalog();

        foreach (var info in catalog)
        {
            Assert.True(File.Exists(Path.Combine(ProjectPath(), (string)info["file_name"]!)), (string?)info["file_name"]);
            if ((string?)info["asset_type"] != "png")
            {
                var file = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), (string)info["file_name"]!)));
                Assert.Equal((string?)info["id"], (string?)file["id"]);
                Assert.Equal((string?)info["name"], (string?)file["name"]);
            }
        }

        Assert.Equal(catalog.Count(), catalog.Select(info => (string?)info["id"]).Distinct().Count());
        Assert.Equal(catalog.Count(), catalog.Select(info => (string?)info["name"]).Distinct().Count());
    }

    [Fact]
    public void TheProject_ReusesTheGameplayDllOfThePerspectiveCameraSample_AndCopiesItNextToItself()
    {
        var project = Project();
        var catalog = Catalog();
        var scriptName = (string)Entities()["camera"]["script_class_name"]!;
        var dllName = (string)project["GameplayDllName"]!;
        var root = FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "Projects", "CasaEngine.PerspectiveCameraSample", "PictureOffsetKeys.cs"));
        var projectFile = File.ReadAllText(Path.Combine(root, "Projects", "CasaEngine.PerspectiveCameraSample", "CasaEngine.PerspectiveCameraSample.csproj"));
        var gitignore = File.ReadAllText(Path.Combine(root, ".gitignore"));

        Assert.Equal("CasaEngine.PerspectiveCameraSample.dll", dllName);
        Assert.Equal(string.Empty, (string?)project["FirstScreenName"]);
        Assert.Contains(catalog, info => (string?)info["file_name"] == (string?)project["FirstWorldLoaded"] && (string?)info["asset_type"] == "world");
        Assert.Equal(Path.GetFileNameWithoutExtension(dllName) + ".PictureOffsetKeys", scriptName);
        Assert.Contains("namespace CasaEngine.PerspectiveCameraSample;", source);
        Assert.Contains("public class PictureOffsetKeys : GameplayProxy", source);
        Assert.Contains($@"..\{ProjectFolder}\CasaEngine.PerspectiveCameraSample.dll", projectFile);
        Assert.Contains($@"..\{ProjectFolder}\CasaEngine.PerspectiveCameraSample.pdb", projectFile);
        Assert.Contains($"Projects/{ProjectFolder}/*.dll", gitignore);
        Assert.Contains($"Projects/{ProjectFolder}/*.pdb", gitignore);
    }

    // The thing of the given size, seen from the camera, must stand inside the cut-out of the near picture, as the frame
    // shows it (the picture is centred on the frame).
    private static void AssertShowsThroughTheCutOut(PerspectiveCameraComponent camera, Vector3 worldPosition, float worldSize)
    {
        var view = camera.ViewMatrix;
        var inView = Vector3.Transform(worldPosition, view);
        Assert.True(inView.Z < 0f, "The thing must be in front of the camera.");

        var clip = Vector4.Transform(new Vector4(worldPosition, 1f), view * camera.ProjectionMatrix);
        float ndcX = clip.X / clip.W;
        float ndcY = clip.Y / clip.W;
        float frameX = (ndcX * 0.5f + 0.5f) * OrientedSpriteSampleImages.FrameWidth;
        float frameY = (0.5f - ndcY * 0.5f) * OrientedSpriteSampleImages.FrameHeight;

        // Pixels per world unit at that depth, to size the thing on screen.
        float pixelsPerUnit = OrientedSpriteSampleImages.FrameHeight / (2f * -inView.Z * MathF.Tan(camera.FieldOfView * 0.5f));
        float halfSize = worldSize * 0.5f * pixelsPerUnit;

        // The near picture is centred on the frame.
        float pictureX = frameX + (OrientedSpriteSampleImages.PictureWidth - OrientedSpriteSampleImages.FrameWidth) * 0.5f;
        float pictureY = frameY + (OrientedSpriteSampleImages.PictureHeight - OrientedSpriteSampleImages.FrameHeight) * 0.5f;

        Assert.True(pictureX - halfSize >= OrientedSpriteSampleImages.CutoutLeft, $"left edge {pictureX - halfSize}");
        Assert.True(pictureX + halfSize <= OrientedSpriteSampleImages.CutoutLeft + OrientedSpriteSampleImages.CutoutWidth, $"right edge {pictureX + halfSize}");
        Assert.True(pictureY - halfSize >= OrientedSpriteSampleImages.CutoutTop, $"top edge {pictureY - halfSize}");
        Assert.True(pictureY + halfSize <= OrientedSpriteSampleImages.CutoutTop + OrientedSpriteSampleImages.CutoutHeight, $"bottom edge {pictureY + halfSize}");
    }

    private static PerspectiveCameraComponent LoadCamera()
    {
        var node = (JObject)Entities()["camera"]["root_component"]!;
        return Assert.IsType<PerspectiveCameraComponent>(ElementFactory.LoadComponent<SceneComponent>(node));
    }

    // The two sprites of the children_component of the camera, by sprite name.
    private static Dictionary<string, JToken> ChildSprites()
    {
        var children = (JArray)Entities()["camera"]["root_component"]!["children_component"]!;
        foreach (var child in children)
        {
            Assert.Equal("StaticSpriteComponent", (string?)child["type"]);
        }

        return children.ToDictionary(child => (string)child["spriteDataName"]!, child => child);
    }

    private static float Distance(JToken child) => -ReadVector(child["coordinates"]!["position"]!).Z;

    private static Vector3 ReadVector(JToken node) => new((float)node["x"]!, (float)node["y"]!, (float)node["z"]!);

    private static Quaternion ReadQuaternion(JToken node) => new((float)node["x"]!, (float)node["y"]!, (float)node["z"]!, (float)node["w"]!);

    private static JObject LoadSprite(string spriteName)
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Images", spriteName.Replace("-picture", string.Empty) + ".sprite")));

    private static void AssertPixels(string fileName, int width, int height, Func<int, int, Microsoft.Xna.Framework.Color> pixel)
    {
        using var bitmap = new Bitmap(Path.Combine(ProjectPath(), "Images", fileName));

        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var actual = bitmap.GetPixel(x, y);
                var color = pixel(x, y);
                Assert.True(
                    actual.A == color.A && actual.R == color.R && actual.G == color.G && actual.B == color.B,
                    $"{fileName} differs at ({x}, {y}): committed ({actual.R},{actual.G},{actual.B},{actual.A}), generated ({color.R},{color.G},{color.B},{color.A}).");
            }
        }
    }

    // ---- DistantWorld: the same scene, fifty times farther from its camera (ADR-0153) ---------------------------

    private const float DistantFactor = 50f;

    [Fact]
    public void TheDistantWorld_IsCatalogued_AndItsCameraCarriesItsOwnDepthRange()
    {
        var world = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "DistantWorld.world")));
        AssertCatalogued(Catalog(), (string?)world["id"], "world");

        var camera = LoadDistantCamera();

        // Loaded only: the planes of the file. CameraDepthRangeTests shows that joining a world keeps them.
        Assert.Equal(100f, camera.NearPlane);
        Assert.Equal(40000f, camera.FarPlane);
        Assert.True(CameraComponent.IsValidDepthRange(camera.NearPlane, camera.FarPlane));
        Assert.Equal(LoadCamera().LocalPosition, camera.LocalPosition);
        Assert.Equal(LoadCamera().LocalOrientation, camera.LocalOrientation);
        Assert.Equal(LoadCamera().FieldOfView, camera.FieldOfView);
    }

    [Fact]
    public void TheDistantWorld_HoldsTheSceneOfTheOrientedWorld_FiftyTimesFartherAndFiftyTimesLarger()
    {
        var near = Entities();
        var far = DistantEntities();
        var camera = LoadDistantCamera();
        var forward = Vector3.Transform(Vector3.Forward, camera.LocalOrientation);
        Assert.Equal(near.Keys.OrderBy(name => name), far.Keys.OrderBy(name => name));

        var nearChildren = (JArray)near["camera"]["root_component"]!["children_component"]!;
        var farChildren = (JArray)far["camera"]["root_component"]!["children_component"]!;
        Assert.Equal(nearChildren.Count, farChildren.Count);
        for (var i = 0; i < nearChildren.Count; i++)
        {
            var nearPosition = ReadVector(nearChildren[i]["coordinates"]!["position"]!);
            var farPosition = ReadVector(farChildren[i]["coordinates"]!["position"]!);
            AssertClose(nearPosition * DistantFactor, farPosition);
            AssertClose(
                (float)nearChildren[i]["coordinates"]!["scale"]!["x"]! * DistantFactor,
                (float)farChildren[i]["coordinates"]!["scale"]!["x"]!);
            AssertInsideTheDistantDepthRange(-farPosition.Z, camera);
        }

        foreach (string name in new[] { "box", "turned-sprite" })
        {
            var nearPosition = ReadVector(near[name]["root_component"]!["coordinates"]!["position"]!);
            var farPosition = ReadVector(far[name]["root_component"]!["coordinates"]!["position"]!);
            AssertClose(camera.LocalPosition + (nearPosition - camera.LocalPosition) * DistantFactor, farPosition);
            AssertClose(
                (float)near[name]["root_component"]!["coordinates"]!["scale"]!["x"]! * DistantFactor,
                (float)far[name]["root_component"]!["coordinates"]!["scale"]!["x"]!);
            AssertInsideTheDistantDepthRange(Vector3.Dot(farPosition - camera.LocalPosition, forward), camera);
        }
    }

    // Every object stands beyond the default far plane, 1000: the scene shows only with the planes of its camera.
    private static void AssertInsideTheDistantDepthRange(float depth, CameraComponent camera)
    {
        Assert.True(depth > CameraComponent.DefaultFarPlane, $"Depth {depth} must be beyond the default far plane.");
        Assert.True(depth > camera.NearPlane && depth < camera.FarPlane, $"Depth {depth} must be inside the depth range of the camera.");
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) <= 0.05f, $"Expected {expected}, got {actual}.");
    }

    private static void AssertClose(float expected, float actual)
    {
        Assert.True(MathF.Abs(expected - actual) <= 0.001f * MathF.Abs(expected), $"Expected {expected}, got {actual}.");
    }

    private static Dictionary<string, JToken> DistantEntities()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "DistantWorld.world")))["entity_references"]!
            .ToDictionary(reference => (string)reference["entity"]!["name"]!, reference => reference["entity"]!);

    private static PerspectiveCameraComponent LoadDistantCamera()
    {
        var node = (JObject)DistantEntities()["camera"]["root_component"]!;
        return Assert.IsType<PerspectiveCameraComponent>(ElementFactory.LoadComponent<SceneComponent>(node));
    }

    // ---- FacingWorld: the orientation modes of the sprites around a cube, seen by a camera that turns (ADR-0467) ----

    [Theory]
    [InlineData("animated-Planar", SpriteOrientationMode.Planar)]
    [InlineData("animated-World", SpriteOrientationMode.World)]
    [InlineData("animated-FaceCamera", SpriteOrientationMode.FaceCamera)]
    [InlineData("animated-FaceCameraUpright", SpriteOrientationMode.FaceCameraUpright)]
    public void TheFacingWorld_HoldsOneAnimatedSpritePerMode_ThatPlaysTheFigure(string entityName, SpriteOrientationMode mode)
    {
        var sprite = Assert.IsType<AnimatedSpriteComponent>(LoadFacing(entityName).RootComponent);

        Assert.Equal(mode, sprite.OrientationMode);
        var clip = LoadCatalogued(Catalog(), info => (string?)info["id"] == Assert.Single(sprite.AnimationAssetIds).ToString(), "anim2d");
        var animation = new Animation2dData();
        animation.Load(clip);
        Assert.Equal(AnimationType.Loop, animation.AnimationType);
        Assert.Equal(2, animation.Parts.Count);
        var spriteIds = animation.Parts.Select(part => part.DefaultSpriteId)
            .Concat(animation.Tracks.SelectMany(track => track.SpriteKeyframes).Select(key => key.Value)).Distinct().ToList();
        Assert.Equal(3, spriteIds.Count);
        foreach (var id in spriteIds)
        {
            var data = LoadCatalogued(Catalog(), info => (string?)info["id"] == id.ToString(), "sprite");
            var sheet = LoadCatalogued(Catalog(), info => (string?)info["id"] == (string?)data["sprite_sheet_asset_id"], "texture");
            AssertCatalogued(Catalog(), (string?)sheet["texture_asset_id"], "png");
        }
    }

    [Fact]
    public void TheFacingWorld_HoldsAStaticSpriteThatFacesTheCamera_AndACubeInTheMiddle()
    {
        var sprite = Assert.IsType<StaticSpriteComponent>(LoadFacing("static-FaceCamera").RootComponent);
        var cube = Assert.IsType<StaticModelComponent>(LoadFacing("box").RootComponent);

        Assert.Equal(SpriteOrientationMode.FaceCamera, sprite.OrientationMode);
        Assert.Contains(Catalog(), info => (string?)info["name"] == sprite.PendingSpriteDataName && (string?)info["asset_type"] == "sprite");
        Assert.Equal(0f, cube.LocalPosition.X);
        Assert.Equal(0f, cube.LocalPosition.Z);
    }

    [Fact]
    public void TheCameraOfTheFacingWorld_TurnsAroundTheCube_AndTheProjectFileStartsOnThatWorld()
    {
        var camera = LoadFacing("camera");
        var orbit = camera.GetComponent<OrbitCameraComponent>();
        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "FacingWorldSample.json")));
        var script = (string?)FacingEntities()["camera"]["script_class_name"];
        var source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "Projects", "CasaEngine.PerspectiveCameraSample", "TurningCamera.cs"));

        Assert.IsType<PerspectiveCameraComponent>(camera.RootComponent);
        Assert.NotNull(orbit);
        Assert.Equal(new Vector2(0f, 0f), new Vector2(orbit.Target.X, orbit.Target.Z));
        Assert.True(orbit.Pitch < -0.2f, "The camera must look down, or FaceCamera and FaceCameraUpright look the same.");
        Assert.Equal("CasaEngine.PerspectiveCameraSample.TurningCamera", script);
        Assert.Contains("public class TurningCamera : GameplayProxy", source);
        Assert.Equal("FacingWorld.world", (string?)project["FirstWorldLoaded"]);
        Assert.Equal((string?)Project()["GameplayDllName"], (string?)project["GameplayDllName"]);
    }

    // ---- GroundWorld: sprites whose picture goes below the ground, with and without a depth offset (ADR-0470) ----

    [Theory]
    [InlineData("FaceCamera", SpriteOrientationMode.FaceCamera)]
    [InlineData("FaceCameraUpright", SpriteOrientationMode.FaceCameraUpright)]
    public void TheGroundWorld_HoldsTheSameSprite_CutByTheGround_AndWholeThroughItsOffset(string suffix, SpriteOrientationMode mode)
    {
        var entities = GroundEntities();
        var cut = Assert.IsType<AnimatedSpriteComponent>(LoadEntity(entities, "cut-" + suffix).RootComponent);
        var whole = Assert.IsType<AnimatedSpriteComponent>(LoadEntity(entities, "whole-" + suffix).RootComponent);
        var ground = Assert.IsType<StaticModelComponent>(LoadEntity(entities, "ground").RootComponent);
        var smallBox = LoadEntity(entities, "small-box-of-whole-" + suffix).RootComponent!;
        var orbit = LoadEntity(entities, "camera").GetComponent<OrbitCameraComponent>()!;

        Assert.Equal(mode, cut.OrientationMode);
        Assert.Equal(mode, whole.OrientationMode);
        Assert.Equal(0f, cut.DepthOffset);
        Assert.Equal(0f, ground.LocalPosition.Y + ground.LocalScale.Y * 0.5f);
        Assert.True(cut.LocalPosition.Y < 0f && whole.LocalPosition.Y == cut.LocalPosition.Y, "The feet of both figures are below the ground.");

        for (int degrees = 0; degrees < 360; degrees += 5)
        {
            float yaw = MathHelper.ToRadians(degrees);
            Vector3 camera = orbit.Target
                + new Vector3(MathF.Sin(yaw) * MathF.Cos(orbit.Pitch), -MathF.Sin(orbit.Pitch), MathF.Cos(yaw) * MathF.Cos(orbit.Pitch)) * orbit.Distance;
            Vector3 forward = Vector3.Normalize(orbit.Target - camera);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
            foreach (float side in new[] { -32f, 32f })
            {
                //  From a foot to the camera, the line of sight leaves the ground after this distance in depth.
                Vector3 foot = whole.LocalPosition + right * side;
                Vector3 toCamera = camera - foot;
                float needed = Vector3.Dot(toCamera, -forward) * (-foot.Y / toCamera.Y);
                Assert.True(needed < whole.DepthOffset, $"yaw {degrees}: {needed} needed");
            }
        }

        float toSmallBox = (whole.LocalPosition - smallBox.LocalPosition with { Y = whole.LocalPosition.Y }).Length();
        Assert.True(toSmallBox + smallBox.LocalScale.X < whole.DepthOffset, "The small box is within the offset: the sprite covers it.");
        Assert.True((whole.LocalPosition with { Y = 0f }).Length() - 30f * MathF.Sqrt(2f) > whole.DepthOffset, "The large box is beyond it.");
    }

    [Fact]
    public void TheGroundProject_StartsOnItsWorld_WithTheTurningCamera()
    {
        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "GroundWorldSample.json")));

        Assert.Equal("GroundWorld.world", (string?)project["FirstWorldLoaded"]);
        Assert.Equal((string?)Project()["GameplayDllName"], (string?)project["GameplayDllName"]);
        Assert.Equal("CasaEngine.PerspectiveCameraSample.TurningCamera", (string?)GroundEntities()["camera"]["script_class_name"]);
        Assert.Contains(Catalog(), info => (string?)info["file_name"] == "GroundWorld.world" && (string?)info["asset_type"] == "world");
    }

    // ---- BlendWorld: the same figure opaque, alpha blended and additive (ADR-0471) ----

    [Theory]
    [InlineData("opaque", SpriteBlendMode.Opaque, false)]
    [InlineData("alpha", SpriteBlendMode.AlphaBlend, true)]
    [InlineData("additive", SpriteBlendMode.Additive, true)]
    public void TheBlendWorld_HoldsOneFigurePerBlending(string name, SpriteBlendMode blendMode, bool translucent)
    {
        var entities = BlendEntities();
        var figure = Assert.IsType<AnimatedSpriteComponent>(LoadEntity(entities, name).RootComponent);
        var opaque = Assert.IsType<AnimatedSpriteComponent>(LoadEntity(entities, "opaque").RootComponent);

        Assert.Equal(blendMode, figure.BlendMode);
        Assert.Equal(translucent, figure.Translucent);
        Assert.Equal(blendMode == SpriteBlendMode.AlphaBlend, figure.Color.A == 128);
        Assert.Equal(SpriteOrientationMode.FaceCameraUpright, figure.OrientationMode);
        Assert.Equal(opaque.AnimationAssetIds, figure.AnimationAssetIds);
        AssertCatalogued(Catalog(), Assert.Single(figure.AnimationAssetIds).ToString(), "anim2d");
        Assert.IsType<StaticModelComponent>(LoadEntity(entities, "box").RootComponent);
        Assert.IsType<StaticModelComponent>(LoadEntity(entities, "ground").RootComponent);
    }

    [Fact]
    public void TheBlendProject_StartsOnItsWorld_WithTheTurningCamera()
    {
        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "BlendWorldSample.json")));

        Assert.Equal("BlendWorld.world", (string?)project["FirstWorldLoaded"]);
        Assert.Equal((string?)Project()["GameplayDllName"], (string?)project["GameplayDllName"]);
        Assert.Equal("CasaEngine.PerspectiveCameraSample.TurningCamera", (string?)BlendEntities()["camera"]["script_class_name"]);
        Assert.Contains(Catalog(), info => (string?)info["file_name"] == "BlendWorld.world" && (string?)info["asset_type"] == "world");
    }

    // ---- DirectionalWorld: a walker drawn from eight angles, seen by a camera that turns ----

    [Fact]
    public void TheWalker_HasEightDirections_ThreeOfThemMirrored_AndEveryReferenceResolves()
    {
        AssertPixels("walker.png", OrientedSpriteSampleImages.WalkerSheetWidth, OrientedSpriteSampleImages.WalkerSheetHeight,
            OrientedSpriteSampleImages.WalkerPixel);

        var set = LoadWalkerSet();
        var errors = new List<string>();
        set.CollectErrors(id => Catalog().Any(info => (string?)info["id"] == id.ToString() && (string?)info["asset_type"] == "anim2d"), errors);
        Assert.Empty(errors);
        Assert.Equal(Enumerable.Range(0, 8).Select(index => index * 45f), set.Directions.Select(direction => direction.AngleDegrees));
        Assert.Equal(new[] { 225f, 270f, 315f }, set.Directions.Where(direction => direction.FlipX).Select(direction => direction.AngleDegrees));

        var sprites = new HashSet<Guid>();
        foreach (var direction in set.Directions)
        {
            // A mirrored direction shows the animation of the opposite side.
            Assert.Equal(set.Directions[direction.FlipX ? 8 - (int)(direction.AngleDegrees / 45f) : (int)(direction.AngleDegrees / 45f)].AnimationId, direction.AnimationId);
            var animation = new Animation2dData();
            animation.Load(LoadCatalogued(Catalog(), info => (string?)info["id"] == direction.AnimationId.ToString(), "anim2d"));
            Assert.Equal(AnimationType.Loop, animation.AnimationType);
            Assert.Equal(0.6f, animation.GetDurationSeconds());
            sprites.UnionWith(animation.Parts.Select(part => part.DefaultSpriteId));
            sprites.UnionWith(animation.Tracks.SelectMany(track => track.SpriteKeyframes).Select(key => key.Value));
        }

        Assert.Equal(2 * OrientedSpriteSampleImages.WalkerViewCount + 1, sprites.Count);
        foreach (var id in sprites)
        {
            var data = LoadCatalogued(Catalog(), info => (string?)info["id"] == id.ToString(), "sprite");
            var sheet = LoadCatalogued(Catalog(), info => (string?)info["id"] == (string?)data["sprite_sheet_asset_id"], "texture");
            AssertCatalogued(Catalog(), (string?)sheet["texture_asset_id"], "png");
        }
    }

    [Theory]
    [InlineData("still-walker", null)]
    [InlineData("turning-walker", "TurningEntity")]
    public void TheDirectionalWorld_HoldsAWalkerWithATargetInFrontOfIt(string name, string? script)
    {
        // The pivot draws its children; an animated sprite would not draw the target.
        var pivot = Assert.IsType<StaticModelComponent>(LoadEntity(DirectionalEntities(), name).RootComponent);
        Assert.Equal(2, pivot.Children.Count);
        var walker = Assert.Single(pivot.Children.OfType<AnimatedSpriteComponent>());

        Assert.Equal(SpriteOrientationMode.FaceCameraUpright, walker.OrientationMode);
        Assert.Equal(LoadWalkerSet().Id, Assert.Single(walker.DirectionalAnimationAssetIds));
        Assert.Empty(walker.AnimationAssetIds);
        Assert.Equal(Vector3.Zero, walker.LocalPosition);
        var target = Assert.Single(pivot.Children.OfType<StaticModelComponent>());
        Assert.Equal(0f, target.LocalPosition.X);
        Assert.True(target.LocalPosition.Z < 0f, "The target must stand on the forward axis of the walker.");

        Assert.Equal(script == null ? null : "CasaEngine.PerspectiveCameraSample." + script, (string?)DirectionalEntities()[name]["script_class_name"]);
        if (script != null)
        {
            Assert.Contains($"public class {script} : GameplayProxy",
                File.ReadAllText(Path.Combine(FindRepositoryRoot(), "Projects", "CasaEngine.PerspectiveCameraSample", script + ".cs")));
        }
    }

    [Fact]
    public void ATurnOfTheCamera_ShowsEachDirectionOfTheStillWalkerOnce()
    {
        var camera = LoadEntity(DirectionalEntities(), "camera").GetComponent<OrbitCameraComponent>();
        var walker = LoadEntity(DirectionalEntities(), "still-walker").RootComponent;
        var directions = LoadWalkerSet().Directions;
        var projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 640f / 480f, 1f, 2000f);
        var shown = new List<int>();

        // The steps of a 60 Hz game, at the speed of TurningCamera.
        const float step = 0.4f / 60f;
        for (var yaw = 0f; yaw < MathHelper.TwoPi; yaw += step)
        {
            var look = new Vector3(MathF.Sin(yaw) * MathF.Cos(camera.Pitch), MathF.Sin(camera.Pitch), -MathF.Cos(yaw) * MathF.Cos(camera.Pitch));
            var view = new CasaEngine.Framework.Rendering.ViewBasis(Matrix.CreateLookAt(camera.Target - look * camera.Distance, camera.Target, Vector3.Up));
            var angle = DirectionalSpriteView.ComputeAngleDegrees(Matrix.Identity, walker.LocalPosition, in view, in projection, Vector3.Up);
            var index = DirectionalAnimation2dAngles.FindNearest(directions, angle);
            if (shown.Count == 0 || shown[^1] != index)
            {
                shown.Add(index);
            }
        }

        // Nine: the turn starts and ends in the middle of the same direction. More would be a flicker.
        Assert.Equal(9, shown.Count);
        Assert.Equal(shown[0], shown[^1]);
        Assert.Equal(8, shown.Distinct().Count());
    }

    [Fact]
    public void TheDirectionalProject_StartsOnItsWorld()
    {
        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "DirectionalWorldSample.json")));

        Assert.Equal("DirectionalWorld.world", (string?)project["FirstWorldLoaded"]);
        Assert.Equal((string?)Project()["GameplayDllName"], (string?)project["GameplayDllName"]);
        Assert.Contains(Catalog(), info => (string?)info["file_name"] == "DirectionalWorld.world");
    }

    // ---- CutsceneWorld: a walker whose animations and colour are played by a cutscene ----

    [Fact]
    public void TheCutsceneWorld_StartsACutsceneThatPlaysTheTwoAnimationsOfItsWalker()
    {
        var world = CutsceneWorld();
        var cutscene = LoadWalkerCutscene();
        Assert.Equal((string?)world["startup_cutscene_asset_id"], (string?)Assert.Single(Catalog(), info => (string?)info["name"] == "WalkerCutscene")["id"]);
        Assert.Empty(cutscene.Validate().Messages);

        var walker = LoadEntity(CutsceneEntities(), "walker").GetComponent<AnimatedSpriteComponent>();
        var turn = Assert.IsType<RepeatCutsceneActionData>(cutscene.RootAction);
        Assert.Equal(0, turn.Count);
        var plays = turn.Actions.OfType<PlaySpriteAnimationCutsceneActionData>().ToList();
        Assert.Equal(new[] { "walker", "walker-greet", "walker-greet" }, plays.Select(play => play.Animation));
        Assert.All(plays, play => Assert.Equal("walker", play.EntityName));
        Assert.All(plays, play => Assert.Contains(LoadWalkerSet(play.Animation).Id, walker.DirectionalAnimationAssetIds));
        Assert.Equal(2, turn.Actions.OfType<TintSpriteCutsceneActionData>().Count());

        // The walk loops, so the cutscene does not wait for it; the greeting plays once, so it does.
        Assert.Equal(new[] { PlayClipWait.None, PlayClipWait.End, PlayClipWait.End }, plays.Select(play => play.Wait));
        foreach (var direction in LoadWalkerSet("walker-greet").Directions)
        {
            var animation = new Animation2dData();
            animation.Load(LoadCatalogued(Catalog(), info => (string?)info["id"] == direction.AnimationId.ToString(), "anim2d"));
            Assert.Equal(AnimationType.Once, animation.AnimationType);
            Assert.Equal(1.2f, animation.GetDurationSeconds());
        }

        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "CutsceneWorldSample.json")));
        Assert.Equal("CutsceneWorld.world", (string?)project["FirstWorldLoaded"]);
    }

    [Fact]
    public void TheCutsceneOfTheWalker_FollowsATrackRelativeToTheBox()
    {
        var action = Assert.Single(((RepeatCutsceneActionData)LoadWalkerCutscene().RootAction).Actions.OfType<PlayTransformTrackCutsceneActionData>());
        Assert.Equal("walker", action.EntityName);
        Assert.Equal("stage", action.RelativeToName);
        Assert.Equal(PlayClipWait.End, action.Wait);
        Assert.Contains("stage", CutsceneEntities().Keys);

        var info = Assert.Single(Catalog(), entry => (string?)entry["name"] == action.TrackName);
        Assert.Equal("transformtrack", (string?)info["asset_type"]);
        var track = TransformTrackAsset.Load(Path.Combine(ProjectPath(), (string)info["file_name"]!));
        Assert.True(track.HasPosition && track.HasRotation && track.HasScale);
        Assert.Equal(4.9, track.DurationSeconds, 6);

        // The walker is small when it jumps back to its start, and has its own size at both ends.
        var cursor = new TransformTrackCursor();
        var start = track.Sample(0, ref cursor);
        Assert.Equal(Vector3.One, start.Scale);
        Assert.Equal(0.1f, track.Sample(4.39, ref cursor).Scale.X);
        var back = track.Sample(4.41, ref cursor);
        Assert.True(back.HasJumped);
        Assert.Equal(start.Position, back.Position);
        Assert.Equal(Vector3.One, track.Sample(4.9, ref cursor).Scale);
    }

    private static JObject CutsceneWorld() => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "CutsceneWorld.world")));

    private static Dictionary<string, JToken> CutsceneEntities()
        => CutsceneWorld()["entity_references"]!.ToDictionary(reference => (string)reference["entity"]!["name"]!, reference => reference["entity"]!);

    private static CutsceneAsset LoadWalkerCutscene()
    {
        var cutscene = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(cutscene, LoadCatalogued(Catalog(), info => (string?)info["name"] == "WalkerCutscene", "cutscene"));
        return cutscene;
    }

    private static DirectionalAnimation2dData LoadWalkerSet(string name = "walker")
    {
        var set = new DirectionalAnimation2dData();
        set.Load(LoadCatalogued(Catalog(), info => (string?)info["name"] == name, "directionalanim2d"));
        return set;
    }

    private static Dictionary<string, JToken> DirectionalEntities()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "DirectionalWorld.world")))["entity_references"]!
            .ToDictionary(reference => (string)reference["entity"]!["name"]!, reference => reference["entity"]!);

    private static Dictionary<string, JToken> FacingEntities()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "FacingWorld.world")))["entity_references"]!
            .ToDictionary(reference => (string)reference["entity"]!["name"]!, reference => reference["entity"]!);

    private static Dictionary<string, JToken> GroundEntities()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "GroundWorld.world")))["entity_references"]!
            .ToDictionary(reference => (string)reference["entity"]!["name"]!, reference => reference["entity"]!);

    private static Dictionary<string, JToken> BlendEntities()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "BlendWorld.world")))["entity_references"]!
            .ToDictionary(reference => (string)reference["entity"]!["name"]!, reference => reference["entity"]!);

    private static Entity LoadFacing(string name) => LoadEntity(FacingEntities(), name);

    private static Entity LoadEntity(Dictionary<string, JToken> entities, string name)
    {
        // The script is a type of the gameplay DLL, which the tests do not load.
        var node = (JObject)entities[name].DeepClone();
        node["script_class_name"] = null;
        var entity = new Entity();
        entity.Load(node);
        return entity;
    }

    private static JObject LoadCatalogued(JToken catalog, Predicate<JToken> match, string assetType)
    {
        var info = Assert.Single(catalog, match);
        Assert.Equal(assetType, (string?)info["asset_type"]);
        return JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), (string)info["file_name"]!)));
    }

    private static void AssertCatalogued(JToken catalog, string? id, string assetType)
    {
        var info = Assert.Single(catalog, candidate => (string?)candidate["id"] == id);
        Assert.Equal(assetType, (string?)info["asset_type"]);
    }

    private static JObject Project()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "OrientedSpriteSample.json")));

    private static Dictionary<string, JToken> Entities()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "OrientedWorld.world")))["entity_references"]!
            .ToDictionary(reference => (string)reference["entity"]!["name"]!, reference => reference["entity"]!);

    private static JToken Catalog()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "AssetInfos.json")))["asset_infos"]!;

    private static string ProjectPath() => Path.Combine(FindRepositoryRoot(), "Projects", ProjectFolder);

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }
}
