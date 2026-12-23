using System.Globalization;
using System.Reflection;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework.Graphics;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Video;

/// <summary>
/// A world over the video harness with a camera track asset served from a JSON text, a catalogued film, and camera entities
/// that join the world as an entity of a loaded world does. The asset catalogue is global state: the tests that use this rig
/// run in a serial collection.
/// </summary>
/// <summary>The pose of a version 1 test track at a frame, read in seconds since the keys are seconds (ADR-0393).</summary>
internal static class CameraTrackFrames
{
    /// <summary>The pose at <paramref name="frame"/>, at the time frame × d / n of the display rate n / d of the track.</summary>
    public static bool TrySampleFrame(this CameraTrackAsset asset, double frame, out CameraTrackPose pose)
    {
        CameraTrackFrameRate rate = asset.DisplayFrameRate!.Value;
        return asset.TrySampleAt(frame * rate.Denominator / rate.Numerator, out pose);
    }
}

internal sealed class CameraTrackTestRig : IDisposable
{
    public const string TrackName = "unit-track";
    public const string FilmName = "unit-track-film";

    public static readonly Guid TrackId = Guid.Parse("d6000000-0000-4000-8000-000000000001");
    private static readonly Guid FilmId = Guid.Parse("d6000000-0000-4000-8000-000000000002");

    private const int ScreenSize = 64;

    private readonly TrackLoader _loader;

    public CameraTrackTestRig(string trackJson, string videoPath = null, GraphicsDevice device = null)
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(TrackId) { Name = TrackName, FileName = "unit.cameratrack", AssetType = "cameratrack" });
        AssetCatalog.AddInternal(new AssetInfo(FilmId) { Name = FilmName, FileName = "unit.mdecvideo", AssetType = "mdecvideo" });

        Harness = new WorldVideoHarness(videoPath == null ? null : new WorldVideoTestFiles.Loader(videoPath), device);

        // A camera reads the size of the screen when it joins a world: the editor policy takes it from these fields.
        Harness.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Harness.Game, ScreenSize);
        typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Harness.Game, ScreenSize);

        _loader = new TrackLoader(trackJson);
        Harness.Manager.RegisterAssetLoader(typeof(CameraTrackAsset), _loader);
    }

    /// <summary>
    /// Catalogues one more camera track, served from <paramref name="json"/>, under <paramref name="name"/>. Returns its id.
    /// </summary>
    public Guid AddTrack(string name, string json)
    {
        var info = new AssetInfo { Name = name, FileName = name + ".cameratrack", AssetType = "cameratrack" };
        AssetCatalog.AddInternal(info);
        _loader.Add(info.FileName, json);
        return info.Id;
    }

    /// <summary>The number of holds on the asset <paramref name="id"/> in the asset cache: 0 when nobody holds it.</summary>
    public int HandleCount(Guid id)
    {
        var leases = (System.Collections.IDictionary)typeof(AssetContentManager)
            .GetField("_leases", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(Harness.Manager)!;
        if (!leases.Contains(id))
        {
            return 0;
        }

        var lease = leases[id]!;
        return (int)lease.GetType().GetField("HandleCount")!.GetValue(lease)!;
    }

    public WorldVideoHarness Harness { get; }

    public World World => Harness.World;

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
    }

    /// <summary>One key per frame: the position is (10 * (frame + 1), 0, 0), the field of view 0.5 + 0.01 * frame.</summary>
    public static string TrackJson(int[] frames, string interpolation = "step", bool depthRange = false, uint rateNumerator = 10)
    {
        var keys = string.Join(",", frames.Select(frame =>
        {
            var key = FormattableString.Invariant(
                $"{{\"frame\": {frame}, \"position\": [{10 * (frame + 1)}, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": {0.5f + 0.01f * frame}");
            if (depthRange)
            {
                key += FormattableString.Invariant($", \"near_plane\": {0.5f + frame}, \"far_plane\": {100 * (frame + 1)}");
            }

            return key + "}";
        }));
        return $"{{\"frame_rate\": {{\"numerator\": {rateNumerator}, \"denominator\": 1}}, \"interpolation\": \"{interpolation}\", \"keys\": [{keys}]}}";
    }

    /// <summary>A visible film entity, added to the world.</summary>
    public Entity AddFilm(string name = "Film")
    {
        var component = new VideoSpriteComponent { VideoName = FilmName };
        var entity = new Entity { Name = name, RootComponent = component };
        World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
        return entity;
    }

    /// <summary>
    /// A camera entity whose track follows the film named <paramref name="clock"/>, or its own time when null. Its own track
    /// is <paramref name="track"/>: blank for a camera that plays only the tracks it is given.
    /// </summary>
    public Entity AddCamera(string clock, string name = "Camera", string track = TrackName)
    {
        var entity = new Entity { Name = name, RootComponent = new PerspectiveCameraComponent() };
        entity.AddComponent(new CameraTrackComponent { Track = track, Clock = clock ?? string.Empty });
        World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
        return entity;
    }

    public static PerspectiveCameraComponent Camera(Entity entity) => (PerspectiveCameraComponent)entity.RootComponent!;

    public static CameraTrackComponent Track(Entity entity) => entity.GetComponent<CameraTrackComponent>()!;

    public static VideoSpriteComponent Film(Entity entity) => (VideoSpriteComponent)entity.RootComponent!;

    private sealed class TrackLoader : IAssetLoader
    {
        private readonly string _json;
        private readonly Dictionary<string, string> _jsonByFileName = new();

        public TrackLoader(string json) => _json = json;

        public void Add(string fileName, string json) => _jsonByFileName[fileName] = json;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            foreach (var pair in _jsonByFileName)
            {
                if (fileName.EndsWith(pair.Key, StringComparison.Ordinal))
                {
                    return CameraTrackAsset.Parse(pair.Value, fileName);
                }
            }

            return CameraTrackAsset.Parse(_json, fileName);
        }

        public bool IsFileSupported(string fileName) => true;
    }
}
