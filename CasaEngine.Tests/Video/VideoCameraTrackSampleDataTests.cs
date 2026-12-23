using System.Drawing;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Scene;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// Guards the data of Projects/VideoCameraTrackSample, a project with no gameplay DLL whose startup cutscene plays a video as
/// the background of the 3D view while a camera track poses the camera on the clock of that video (ADR-0265, ADR-0266).
/// Running it in the Launcher proves the drawing; this proves the data hangs together: the committed clip, track and texture
/// are what the generators produce, the track looks at the scene on every picture of the clip, the cutscene validates, and
/// every reference resolves in the catalogue of the sample.
/// </summary>
public class VideoCameraTrackSampleDataTests
{
    private const string VideoEntity = "clip";
    private const string CameraEntity = "camera";
    private const string WorldFile = "CameraTrackWorld.world";

    [Fact]
    public void TheCommittedClip_IsByteForByteTheOutputOfTheTestEncoderAndTheCopyOfTheVideoSampleClip()
    {
        var committed = File.ReadAllBytes(Path.Combine(ProjectPath(), "Videos", "clip.mdecvideo"));
        var videoSample = File.ReadAllBytes(Path.Combine(RepositoryRoot(), "Projects", "VideoSample", "Videos", "clip.mdecvideo"));

        Assert.True(VideoSampleClip.Build().AsSpan().SequenceEqual(committed), "Videos/clip.mdecvideo differs from VideoSampleClip.Build().");
        Assert.True(videoSample.AsSpan().SequenceEqual(committed));
    }

    [Fact]
    public void TheCommittedTrack_IsByteForByteTheOutputOfTheGenerator()
    {
        // A checkout with automatic line ending conversion turns the line feeds into carriage return and line feed pairs.
        var committed = File.ReadAllBytes(Path.Combine(ProjectPath(), "Tracks", "orbit.cameratrack")).Where(value => value != 13).ToArray();

        Assert.True(VideoCameraTrackSampleTrack.Build().AsSpan().SequenceEqual(committed), "Tracks/orbit.cameratrack differs from VideoCameraTrackSampleTrack.Build().");
    }

    [Fact]
    public void TheCommittedSmoothTrack_IsByteForByteTheOutputOfTheGenerator()
    {
        var committed = File.ReadAllBytes(Path.Combine(ProjectPath(), "Tracks", "orbit-smooth.cameratrack")).Where(value => value != 13).ToArray();

        Assert.True(VideoCameraTrackSampleTrack.BuildSmooth().AsSpan().SequenceEqual(committed), "Tracks/orbit-smooth.cameratrack differs from VideoCameraTrackSampleTrack.BuildSmooth().");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheVersion2Track_ReadsBackBitForBitEqualToTheUpgradeOfTheVersion1FileItReplaces(bool smooth)
    {
        var version1 = CameraTrackAsset.Parse(System.Text.Encoding.UTF8.GetString(smooth ? VideoCameraTrackSampleTrack.BuildSmoothVersion1() : VideoCameraTrackSampleTrack.BuildVersion1()), "version 1");
        var version2 = CameraTrackAsset.Parse(System.Text.Encoding.UTF8.GetString(smooth ? VideoCameraTrackSampleTrack.BuildSmooth() : VideoCameraTrackSampleTrack.Build()), "version 2");

        Assert.Equal((int?)1, version1.UpgradedFrom);
        Assert.Null(version2.UpgradedFrom);
        Assert.Equal(BitConverter.DoubleToInt64Bits(version1.DurationSeconds), BitConverter.DoubleToInt64Bits(version2.DurationSeconds));
        Assert.Equal(version1.KeyCount, version2.KeyCount);
        for (int index = 0; index < version1.KeyCount; index++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(version1.GetKey(index).TimeSeconds), BitConverter.DoubleToInt64Bits(version2.GetKey(index).TimeSeconds));
        }

        for (int sample = 0; sample <= 600; sample++)
        {
            double seconds = version1.DurationSeconds * sample / 600;
            Assert.True(version1.TrySampleAt(seconds, out var expected));
            Assert.True(version2.TrySampleAt(seconds, out var actual));
            Assert.Equal(expected.Position, actual.Position);
            Assert.Equal(expected.Rotation, actual.Rotation);
            Assert.Equal(expected.FieldOfView, actual.FieldOfView);
            Assert.Equal(expected.NearPlane, actual.NearPlane);
            Assert.Equal(expected.FarPlane, actual.FarPlane);
        }
    }

    [Fact]
    public void TheSmoothTrack_IsHermite_AndBetweenItsKeysStillLooksAtTheTargetFromAboutTheSameDistance()
    {
        var track = LoadTrack("orbit-smooth");
        var target = Target();
        var distance = MathF.Sqrt((float)(VideoCameraTrackSampleTrack.Radius * VideoCameraTrackSampleTrack.Radius
            + VideoCameraTrackSampleTrack.Height * VideoCameraTrackSampleTrack.Height));

        Assert.Equal(CameraTrackInterpolation.Hermite, track.Interpolation);
        Assert.Equal(VideoCameraTrackSampleTrack.SmoothKeyFrames.Select(frame => frame / (double)VideoSampleClip.FramesPerSecond),
            Enumerable.Range(0, track.KeyCount).Select(index => track.GetKey(index).TimeSeconds));

        // Four samples per picture: the camera faces the target within a degree and stays within 0.25 of the arc (the curve
        // through five keys cuts slightly inside the circle between them).
        for (var frame = 0.0; frame <= VideoSampleClip.FrameCount - 1; frame += 0.25)
        {
            Assert.True(track.TrySampleFrame(frame, out var pose));
            var forward = Vector3.Transform(Vector3.Forward, pose.Rotation);
            var toTarget = Vector3.Normalize(target - pose.Position);

            Assert.True(Vector3.Dot(forward, toTarget) > MathF.Cos(MathHelper.ToRadians(1f)), $"frame {frame} does not face the target.");
            Assert.InRange(Vector3.Distance(pose.Position, target), distance - 0.25f, distance + 0.25f);

            // The meshes (within 6 units of the target) stay inside the depth range, and the video entity beyond it.
            Assert.InRange(Vector3.Distance(pose.Position, target) - 6f, pose.NearPlane, pose.FarPlane);
            Assert.InRange(Vector3.Distance(pose.Position, target) + 6f, pose.NearPlane, pose.FarPlane);
            Assert.True(Vector3.Distance(pose.Position, VideoEntityPosition()) > pose.FarPlane, $"frame {frame}");
        }
    }

    [Fact]
    public void TheCommittedBoxTexture_HoldsThePixelsOfTheGenerator()
    {
        using var bitmap = new Bitmap(Path.Combine(ProjectPath(), "Images", "box.png"));

        Assert.Equal(PerspectiveCameraSampleImages.BoxTextureSize, bitmap.Width);
        Assert.Equal(PerspectiveCameraSampleImages.BoxTextureSize, bitmap.Height);
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var actual = bitmap.GetPixel(x, y);
                var color = PerspectiveCameraSampleImages.BoxPixel(x, y);
                Assert.True(
                    actual.A == color.A && actual.R == color.R && actual.G == color.G && actual.B == color.B,
                    $"box.png differs at ({x}, {y}).");
            }
        }
    }

    [Fact]
    public void TheTrack_HasOneKeyPerPictureOfTheClipAtItsRate()
    {
        var track = LoadTrack();

        Assert.Equal(VideoSampleClip.FrameCount, track.KeyCount);
        Assert.Equal(VideoSampleClip.FramesPerSecond, track.DisplayFrameRate!.Value.Numerator);
        Assert.Equal(1u, track.DisplayFrameRate.Value.Denominator);
        Assert.Equal(VideoSampleClip.FrameCount / (double)VideoSampleClip.FramesPerSecond, track.DurationSeconds);
        Assert.True(track.HasDepthRange);
        for (var index = 0; index < track.KeyCount; index++)
        {
            Assert.Equal(index / (double)VideoSampleClip.FramesPerSecond, track.GetKey(index).TimeSeconds);
        }
    }

    [Fact]
    public void TheTrack_LooksAtTheTargetOnEveryPictureFromTheSameDistance()
    {
        var track = LoadTrack();
        var target = Target();
        var distance = MathF.Sqrt((float)(VideoCameraTrackSampleTrack.Radius * VideoCameraTrackSampleTrack.Radius
            + VideoCameraTrackSampleTrack.Height * VideoCameraTrackSampleTrack.Height));

        for (var index = 0; index < track.KeyCount; index++)
        {
            var pose = track.GetKey(index).Pose;
            var forward = Vector3.Transform(Vector3.Forward, pose.Rotation);
            var toTarget = Vector3.Normalize(target - pose.Position);

            Assert.True(Vector3.Distance(forward, toTarget) < 1e-3f, $"key {index} does not face the target.");
            Assert.Equal(distance, Vector3.Distance(pose.Position, target), 1e-3f);
        }
    }

    [Fact]
    public void TheCameraMovesAlongTheArc_AndTheSceneStaysInsideTheDepthRange()
    {
        var track = LoadTrack();
        var first = track.GetKey(0).Pose;
        var last = track.GetKey(track.KeyCount - 1).Pose;

        // The arc is symmetric about the plane X = 0: the two ends are mirrored in X, and far apart.
        Assert.Equal(-first.Position.X, last.Position.X, 1e-3f);
        Assert.True(Vector3.Distance(first.Position, last.Position) > 10f);

        // The meshes of the world lie within 6 units of the target: they are between the planes of every key.
        var target = Target();
        for (var index = 0; index < track.KeyCount; index++)
        {
            var pose = track.GetKey(index).Pose;
            var distance = Vector3.Distance(pose.Position, target);
            Assert.InRange(distance - 6f, pose.NearPlane, pose.FarPlane);
            Assert.InRange(distance + 6f, pose.NearPlane, pose.FarPlane);
        }
    }

    [Fact]
    public void TheCamera_StartsOnThePoseOfTheFirstKey_AndNamesTheTrackAndTheVideoEntity()
    {
        var camera = LoadEntity(CameraEntity);
        var perspective = Assert.IsType<PerspectiveCameraComponent>(camera.RootComponent);
        var component = Assert.IsType<CameraTrackComponent>(camera.GetComponent<CameraTrackComponent>());
        var first = LoadTrack("orbit-smooth").GetKey(0).Pose;

        Assert.Equal("orbit-smooth", component.Track);
        Assert.Equal(VideoEntity, component.Clock);
        Assert.True(Vector3.Distance(first.Position, perspective.LocalPosition) < 1e-3f);
        Assert.True(Quaternion.Dot(first.Rotation, perspective.LocalOrientation) > 0.99999f);
    }

    [Fact]
    public void TheVideoEntity_IsHiddenAtLoad_IsABackgroundOfTheViewAndStandsOutsideEveryFrustumOfTheTrack()
    {
        var node = EntityNodes()[VideoEntity];
        var video = Assert.IsType<VideoSpriteComponent>(LoadEntity(VideoEntity).RootComponent);
        var track = LoadTrack();

        Assert.Equal(false, (bool?)node["is_visible"]);
        Assert.Equal("clip", video.VideoName);
        Assert.Equal(VideoPlacement.ViewBackground, video.Placement);

        // The sprite box of a video is at the position of its entity: the background must not depend on it.
        for (var index = 0; index < track.KeyCount; index++)
        {
            var pose = track.GetKey(index).Pose;
            Assert.True(Vector3.Distance(pose.Position, video.LocalPosition) > pose.FarPlane, $"key {index}");
        }
    }

    [Fact]
    public void TheMeshes_AreModelsOfTheCataloguedBoxWithItsMaterial()
    {
        var catalog = Catalog();
        var models = EntityNodes().Where(pair => (string?)pair.Value["root_component"]!["type"] == "StaticModelComponent").ToList();

        Assert.Equal(4, models.Count);
        foreach (var (name, node) in models)
        {
            var root = node["root_component"]!;
            AssertCatalogued(catalog, (string?)root["static_model_asset_id"], "staticmodel");
            var materialId = (string?)root["material_slot_overrides"]![0]!["material_asset_id"];
            var material = LoadCatalogued(catalog, info => (string?)info["id"] == materialId, "material");
            Assert.Equal("unlit-texture", (string?)material["definition_id"]);
            var texture = LoadCatalogued(catalog, info => (string?)info["id"] == (string?)material["properties"]!["base_color_texture"], "texture");
            AssertCatalogued(catalog, (string?)texture["texture_asset_id"], "png");
            Assert.NotNull(LoadEntity(name).RootComponent);
        }
    }

    [Fact]
    public void TheCutscene_ValidatesAndRepeatsAParallelOfTheStartedVideoAndThePlayedTrack()
    {
        var cutscene = LoadCutscene();

        var result = CutsceneValidator.Validate(cutscene);
        Assert.True(result.IsValid, string.Join("; ", result.Messages.Select(message => message.Message)));

        var repeat = Assert.IsType<RepeatCutsceneActionData>(cutscene.RootAction);
        Assert.Equal(0, repeat.Count);
        var parallel = Assert.Single(repeat.Actions.OfType<ParallelCutsceneActionData>());
        Assert.Equal(VideoEntity, Assert.Single(parallel.Actions.OfType<StartVideoSpriteCutsceneActionData>()).EntityName);
        Assert.Equal(CameraEntity, Assert.Single(parallel.Actions.OfType<PlayCameraTrackCutsceneActionData>()).EntityName);
    }

    [Fact]
    public void TheWorldNamesTheCataloguedStartupCutscene_AndTheProjectStartsOnItWithNoDllAndNoScreen()
    {
        var catalog = Catalog();
        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "VideoCameraTrackSample.json")));
        var cutsceneId = (string?)LoadWorld()["startup_cutscene_asset_id"];

        Assert.Contains(catalog, info => (string?)info["id"] == cutsceneId && (string?)info["asset_type"] == "cutscene");
        Assert.Equal(string.Empty, (string?)project["GameplayDllName"]);
        Assert.Equal(string.Empty, (string?)project["FirstScreenName"]);
        Assert.Equal(WorldFile, (string?)project["FirstWorldLoaded"]);
        Assert.Contains(catalog, info => (string?)info["file_name"] == WorldFile && (string?)info["asset_type"] == "world");
    }

    [Fact]
    public void TheVideoAndTheTrackTheDataNames_ResolveInTheCatalogue()
    {
        var catalog = Catalog();

        var video = Assert.IsType<VideoSpriteComponent>(LoadEntity(VideoEntity).RootComponent);
        var videoInfo = Assert.Single(catalog, info => (string?)info["name"] == video.VideoName);
        Assert.Equal("mdecvideo", (string?)videoInfo["asset_type"]);

        var track = Assert.IsType<CameraTrackComponent>(LoadEntity(CameraEntity).GetComponent<CameraTrackComponent>());
        var trackInfo = Assert.Single(catalog, info => (string?)info["name"] == track.Track);
        Assert.Equal("cameratrack", (string?)trackInfo["asset_type"]);
        Assert.Equal("Tracks\\orbit-smooth.cameratrack", (string?)trackInfo["file_name"]);
    }

    [Fact]
    public void EveryCataloguedFile_ExistsAndEveryIdAndNameIsUnique()
    {
        var catalog = Catalog();

        foreach (var info in catalog)
        {
            Assert.True(File.Exists(Path.Combine(ProjectPath(), (string)info["file_name"]!)), (string?)info["file_name"]);
        }

        foreach (var type in new[] { "material", "texture", "staticmodel" })
        {
            foreach (var info in catalog.Where(info => (string?)info["asset_type"] == type))
            {
                var file = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), (string)info["file_name"]!)));
                Assert.Equal((string?)info["id"], (string?)file["id"]);
                Assert.Equal((string?)info["name"], (string?)file["name"]);
            }
        }

        Assert.Equal(catalog.Count(), catalog.Select(info => (string?)info["id"]).Distinct().Count());
        Assert.Equal(catalog.Count(), catalog.Select(info => (string?)info["name"]).Distinct().Count());
    }

    private static Vector3 VideoEntityPosition() => LoadEntity(VideoEntity).RootComponent!.LocalPosition;

    private static Vector3 Target()
        => new((float)VideoCameraTrackSampleTrack.TargetX, (float)VideoCameraTrackSampleTrack.TargetY, (float)VideoCameraTrackSampleTrack.TargetZ);

    private static CameraTrackAsset LoadTrack(string name = "orbit") => CameraTrackAsset.Load(Path.Combine(ProjectPath(), "Tracks", name + ".cameratrack"));

    private static CutsceneAsset LoadCutscene()
    {
        var cutscene = new CutsceneAsset();
        cutscene.Load(JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Cutscenes", "play.cutscene"))));
        return cutscene;
    }

    private static Entity LoadEntity(string name)
    {
        var entity = new Entity();
        entity.Load((JObject)EntityNodes()[name]);
        return entity;
    }

    private static JObject LoadWorld() => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), WorldFile)));

    private static Dictionary<string, JToken> EntityNodes()
        => LoadWorld()["entity_references"]!.ToDictionary(reference => (string)reference["entity"]!["name"]!, reference => reference["entity"]!);

    private static JToken Catalog()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "AssetInfos.json")))["asset_infos"]!;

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

    private static string ProjectPath() => Path.Combine(RepositoryRoot(), "Projects", "VideoCameraTrackSample");

    private static string RepositoryRoot()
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
