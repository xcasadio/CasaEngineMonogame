using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.CameraOcclusion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Scenery that gives way to the camera (ADR-0394). A cutscene camera rises from under a high beam to above it while it aims at
/// a character: on the way the face of the beam passes just in front of the eye and fills the picture, then the beam stands
/// between the eye and the character.
/// The beams and a ring between the eye and the character carry a <see cref="CameraOccluderComponent"/>: each one is hidden in
/// the views where it touches the camera volume or crosses the segment from the eye to the aimed point (the focus of the
/// camera shot), and keeps its shadow.
/// <para/>
/// Modes: no marker (the scenery is always drawn: the face fills the picture, then the beam hides the character), hidden by
/// boxes (the ring gives way for as long as the segment crosses its box), hidden by triangles (the ring stays, since the segment
/// passes through its hole), dithered by triangles (the scenery fades out and in through a screen-door dither in
/// <see cref="DitherFadeSeconds"/>; the camera volume still hides at once). <c>CASAENGINE_CAMERA_OCCLUDER_DEMO_MODE</c>
/// (<c>None</c>, <c>HideBounds</c>, <c>HideTriangles</c>, <c>Dither</c>) chooses the first mode; <c>CASAENGINE_CAMERA_OCCLUDER_DEMO_TIME</c> (seconds) freezes the cutscene at that time, for a
/// capture; <c>CASAENGINE_CAMERA_OCCLUDER_DEMO_DEBUG=1</c> turns the debug drawing on. All durations are in seconds.
/// <para/>
/// Types to look at: <see cref="CameraOccluderComponent"/>, <see cref="CameraOccluderSystem"/>,
/// <see cref="CameraShotCutsceneActionData"/> (its focus is the aimed point).
/// </summary>
public sealed class CameraOccluderDemo : Demo
{
    /// <summary>The scenery modes of the demo.</summary>
    public enum DemoMode
    {
        None,
        HideBounds,
        HideTriangles,
        Dither,
    }

    /// <summary>The fade times of the markers in the <see cref="DemoMode.Dither"/> mode, longer than the defaults to be seen.</summary>
    public const float DitherFadeSeconds = 0.5f;

    private const int StepsPerSecond = 60;
    private const float RestartDelaySeconds = 1f;
    private const float StartHoldSeconds = 1f;
    private const float RiseSeconds = 4f;
    private const float EndHoldSeconds = 1f;
    private const string CameraName = "OccluderCamera";
    private const string TargetName = "OccluderTarget";
    private const string HighBeamName = "HighBeam";
    private const string LowBeamName = "LowBeam";
    private const string RingName = "Ring";
    private const string ModeVariable = "CASAENGINE_CAMERA_OCCLUDER_DEMO_MODE";
    private const string TimeVariable = "CASAENGINE_CAMERA_OCCLUDER_DEMO_TIME";
    private const string DebugVariable = "CASAENGINE_CAMERA_OCCLUDER_DEMO_DEBUG";

    // The eye rises at x = 0, 0.15 behind the face of the high beam that looks at it (the near plane is at 0.1, so the face is
    // drawn and fills the picture); the character stands at the origin.
    private static readonly Vector3 StartEye = new(0f, 1.8f, 4.45f);
    private static readonly Vector3 EndEye = new(0f, 4.6f, 4.45f);
    private const float NearPlane = 0.1f;

    // The high beam widens its camera volume by this many world units: it gives way as soon as the eye comes within reach of it.
    private const float HighBeamCameraRadius = 0.1f;
    private static readonly Vector3 FocusOffset = new(0f, 1.2f, 0f);

    // The high beam the eye passes: 6 wide, 0.4 high, 0.6 deep; its faces are at y 2.8 and 3.2, z 3.7 and 4.3.
    private static readonly Vector3 HighBeamCenter = new(0f, 3f, 4f);
    private static readonly Vector3 HighBeamSize = new(6f, 0.4f, 0.6f);

    // The colour of the high beam is used by no other surface, so that its share of a capture can be counted.
    public static readonly Color HighBeamColor = new(220, 40, 200);

    private readonly StringBuilder _hudText = new(512);
    private readonly List<(Entity Entity, CameraOccluderComponent Marker)> _occluders = new();
    private CasaEngineGame _game;
    private World _world;
    private CutsceneDirector _director;
    private CutsceneAsset _asset;
    private Entity _cameraEntity;
    private PerspectiveCameraComponent _camera;
    private SkinnedMeshComponent _target;
    private DemoMode _mode = DemoMode.HideTriangles;
    private double _accumulatedSeconds;
    private double _restartSeconds = -1d;
    private double? _frozenSeconds;
    private bool _autoPlayPending;

    public override string Title => "Camera occluder demo";

    public override string Description =>
        "A cutscene camera rises through a high beam while it aims at a character. Marked scenery is hidden in the views where it " +
        "touches the camera volume or stands between the eye and the aimed point, and keeps its shadow; without the marker the " +
        "face of the beam fills the picture, then the beam hides the character.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("next mode: no marker, hidden by boxes, hidden by triangles, dithered", "CameraOccluder.Mode"),
        DemoControl.ForActions("debug drawing on or off (segment, camera volume, touched boxes)", "CameraOccluder.Debug"),
        DemoControl.ForActions("restart the rise", "Cutscene.Restart"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The camera is posed by a CameraShot; its focus, on the chest of the character, is the point the camera aims at.",
        "No marker: when the eye passes the beam, its face fills the picture; above it, the beam hides the character.",
        "Hidden: the high beam gives way while the eye is within its camera radius of it (red box) or stands between the eye and the character (orange box).",
        "By boxes the ring between the eye and the character gives way all along; by triangles it stays, the eye sees through its hole.",
        "The low beam beside the path never touches the camera: it is always drawn. A hidden beam keeps its shadow.",
    };

    public override string DocumentationPath => "docs/engine/camera-occluders.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        _mode = ReadMode();
        _frozenSeconds = ReadFrozenSeconds();
        _world.DisplayCameraOccluders = Environment.GetEnvironmentVariable(DebugVariable) == "1";

        AddScenery(game.GraphicsDevice);
        _target = AddCharacter(game);
        ApplyMode();

        _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, sampleClipAnchorPoses: false);
        _director.Ended += OnEnded;
        _asset = CreateAsset();
        _autoPlayPending = true;
    }

    // Shadows on, from a key light that throws the shadow of the high beam on the ground behind the character, where the camera
    // sees it: a hidden beam keeps its shadow (ADR-0394 D10). A fill light without shadow keeps the unlit sides readable.
    public override void ConfigureSceneLighting(World world)
    {
        DemoSceneLightRig.AddDirectionalLight(world, "OccluderKeyLight", new Vector3(0.1f, -0.5f, -0.86f), new Color(0.95f, 0.93f, 0.88f), Color.White, 1.0f, castShadows: true);
        DemoSceneLightRig.AddDirectionalLight(world, "OccluderFillLight", new Vector3(-0.6f, -0.4f, 0.69f), new Color(0.45f, 0.5f, 0.6f), Color.Black, 1.0f);

        // Shadows are off by default in the engine: the world turns them on.
        var settings = world.EnvironmentSettings;
        settings.Shadows.Enabled = true;
        settings.Shadows.Resolution = 2048;
        settings.Shadows.MaxDistance = 30f;
        settings.MarkDirty();
    }

    // A camera shot needs a camera without a parent that carries a perspective camera component (ADR-0355 P9). The near plane
    // is close, as for a camera that frames characters among scenery.
    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = CameraName };
        // The far plane first: the near plane is clamped below it, and a camera created by code starts with a far plane of 0.
        _camera = new PerspectiveCameraComponent { FarPlane = CameraComponent.DefaultFarPlane, NearPlane = NearPlane };
        entity.RootComponent = _camera;
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        _cameraEntity = entity;
        return _camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        if (camera is PerspectiveCameraComponent perspective)
        {
            perspective.SetPositionAndTarget(StartEye, FocusOffset);
        }
    }

    public override void Update(GameTime gameTime)
    {
        if (_director == null)
        {
            return;
        }

        if (_autoPlayPending && _target?.Owner?.World != null && _cameraEntity?.World != null)
        {
            _autoPlayPending = false;
            PlayFromStart();
            if (_frozenSeconds is double frozen)
            {
                // A frozen time: the cutscene is stepped to that time once, then no more.
                long steps = (long)Math.Round(frozen * StepsPerSecond);
                for (long step = 0; step < steps && _director.IsPlaying; step++)
                {
                    _director.Step();
                }

                Logs.WriteInfo($"[CameraOccluderDemo] frozen at {frozen.ToString("0.000", CultureInfo.InvariantCulture)} s, mode {_mode}.");
            }
        }

        if (DemoInput.WasPressed(_game, "CameraOccluder.Mode"))
        {
            _mode = _mode == DemoMode.Dither ? DemoMode.None : _mode + 1;
            ApplyMode();
        }

        if (DemoInput.WasPressed(_game, "CameraOccluder.Debug"))
        {
            _world.DisplayCameraOccluders = !_world.DisplayCameraOccluders;
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            PlayFromStart();
        }

        if (_frozenSeconds.HasValue)
        {
            return;
        }

        double elapsed = gameTime.ElapsedGameTime.TotalSeconds;
        if (_restartSeconds >= 0d)
        {
            _restartSeconds -= elapsed;
            if (_restartSeconds < 0d)
            {
                PlayFromStart();
            }

            return;
        }

        // The game's own clock: whole steps, the remainder kept for the next frame.
        _accumulatedSeconds += elapsed;
        double stepSeconds = 1d / StepsPerSecond;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            _director.Step();
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _director == null || _camera == null)
        {
            return;
        }

        CameraOccluderSystem system = _world.RuntimeSystems.CameraOccluders;
        Vector3 eye = _camera.WorldMatrixWithScale.Translation;
        Vector3 halfSize = HighBeamSize * 0.5f;
        float distance = MathF.Sqrt(CameraOcclusionGeometry.DistanceSquaredToBox(eye, HighBeamCenter - halfSize, HighBeamCenter + halfSize));

        float highBeamVisibility = 1f;
        for (int index = 0; index < _occluders.Count; index++)
        {
            if (_occluders[index].Entity.Name == HighBeamName)
            {
                highBeamVisibility = system.GetVisibility(_occluders[index].Marker, _camera);
            }
        }

        _hudText.Clear();
        _hudText.Append("=== Camera occluders, mode ").Append(ModeLabel(_mode)).AppendLine(" ===");
        _hudText.Append("cutscene time ").Append(_director.PlayElapsedSeconds.ToString("0.000", CultureInfo.InvariantCulture)).Append(" s")
            .AppendLine(_frozenSeconds.HasValue ? " (frozen)" : string.Empty);
        _hudText.Append("eye ").Append(Format(eye)).Append("  distance to the high beam ")
            .Append(distance.ToString("0.000", CultureInfo.InvariantCulture))
            .Append("  near plane ").Append(_camera.NearPlane.ToString("0.000", CultureInfo.InvariantCulture)).AppendLine();
        _hudText.Append("last view: markers tested ").Append(system.LastViewOccludersTested)
            .Append(", triangles tested ").Append(system.LastViewTrianglesTested)
            .Append(", markers hidden ").Append(system.LastViewOccludersHidden)
            .Append(", markers fading ").Append(system.LastViewOccludersFaded).AppendLine();
        _hudText.Append("high beam visibility ").Append(highBeamVisibility.ToString("0.000", CultureInfo.InvariantCulture)).AppendLine();
        _hudText.Append("debug drawing ").Append(_world.DisplayCameraOccluders ? "on" : "off");

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudText.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean: the director stays registered and is released here.
        if (_director != null)
        {
            _director.Ended -= OnEnded;
            _director.Stop();
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_director);
        }

        if (_world != null)
        {
            _world.DisplayCameraOccluders = false;
        }

        _occluders.Clear();
        _director = null;
        _asset = null;
        _cameraEntity = null;
        _camera = null;
        _target = null;
        _world = null;
        _game = null;
        _accumulatedSeconds = 0d;
        _restartSeconds = -1d;
        _frozenSeconds = null;
        _autoPlayPending = false;
        _mode = DemoMode.HideTriangles;
    }

    // The rise, in seconds only: a cut to the start eye with the focus on the chest of the character, a hold, a linear rise of the
    // eye while the focus follows the character, a hold.
    private static CutsceneAsset CreateAsset()
    {
        var startEye = new CameraShotPointData { Position = StartEye };
        startEye.Transition.Curve = CameraShotCurve.Cut;
        var focus = new CameraShotPointData { Target = TargetName, Offset = FocusOffset, Follow = true };
        focus.Transition.Curve = CameraShotCurve.Cut;

        var endEye = new CameraShotPointData { Position = EndEye };
        endEye.Transition.Curve = CameraShotCurve.Linear;
        endEye.Transition.Seconds = RiseSeconds;

        return new CutsceneAsset
        {
            Name = "CameraOccluderRise",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlayClipCutsceneActionData { EntityName = TargetName, Clip = "Idle", Loop = true, Wait = PlayClipWait.None },
                    new CameraShotCutsceneActionData { EntityName = CameraName, Eye = startEye, Focus = focus },
                    new AtCutsceneActionData
                    {
                        Seconds = StartHoldSeconds,
                        Actions =
                        {
                            new CameraShotCutsceneActionData { EntityName = CameraName, Eye = endEye },
                        },
                    },
                    new WaitCutsceneActionData { Seconds = EndHoldSeconds },
                },
            },
        };
    }

    private void PlayFromStart()
    {
        if (_director == null || _asset == null)
        {
            return;
        }

        _restartSeconds = -1d;
        _accumulatedSeconds = 0d;
        _director.Stop();
        _director.Play(_asset);
    }

    private void OnEnded(object sender, CutsceneEndedEventArgs args)
    {
        if (args.State == CutsceneRuntimeState.Completed)
        {
            _restartSeconds = RestartDelaySeconds;
        }
        else if (args.State != CutsceneRuntimeState.Stopped)
        {
            Logs.WriteWarning($"[CameraOccluderDemo] the cutscene ended as {args.State}.");
        }
    }

    // No marker removes the markers from the scenery; the other modes put them back with the test of the mode.
    private void ApplyMode()
    {
        for (int index = 0; index < _occluders.Count; index++)
        {
            (Entity entity, CameraOccluderComponent marker) = _occluders[index];
            bool attached = ReferenceEquals(marker.Owner, entity);
            if (_mode == DemoMode.None)
            {
                if (attached)
                {
                    entity.RemoveComponent(marker);
                }

                continue;
            }

            marker.Test = _mode == DemoMode.HideBounds ? CameraOccluderTest.Bounds : CameraOccluderTest.Triangles;
            marker.Response = _mode == DemoMode.Dither ? CameraOccluderResponse.Dither : CameraOccluderResponse.Hide;
            marker.FadeOutSeconds = DitherFadeSeconds;
            marker.FadeInSeconds = DitherFadeSeconds;
            if (!attached)
            {
                entity.AddComponent(marker);
            }
        }
    }

    private static DemoMode ReadMode()
    {
        string text = Environment.GetEnvironmentVariable(ModeVariable);
        if (string.IsNullOrWhiteSpace(text))
        {
            return DemoMode.HideTriangles;
        }

        if (Enum.TryParse(text, ignoreCase: true, out DemoMode mode) && Enum.IsDefined(mode))
        {
            return mode;
        }

        Logs.WriteWarning($"[CameraOccluderDemo] {ModeVariable} '{text}' is not None, HideBounds, HideTriangles or Dither; HideTriangles is used.");
        return DemoMode.HideTriangles;
    }

    private static double? ReadFrozenSeconds()
    {
        string text = Environment.GetEnvironmentVariable(TimeVariable);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) && double.IsFinite(seconds) && seconds >= 0d)
        {
            return seconds;
        }

        Logs.WriteWarning($"[CameraOccluderDemo] {TimeVariable} '{text}' is not a number of seconds; the cutscene runs.");
        return null;
    }

    private static string ModeLabel(DemoMode mode) => mode switch
    {
        DemoMode.None => "no marker",
        DemoMode.HideBounds => "hidden, by boxes",
        DemoMode.Dither => "dithered, by triangles",
        _ => "hidden, by triangles",
    };

    private static string Format(Vector3 value)
        => string.Create(CultureInfo.InvariantCulture, $"({value.X:0.00}, {value.Y:0.00}, {value.Z:0.00})");

    private SkinnedMeshComponent AddCharacter(CasaEngineGame game)
    {
        var riggedModel = game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb");
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);

        var model = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
        _world.AddEntity(new Entity { Name = TargetName, RootComponent = model });
        return model;
    }

    // A ground, the high beam the eye passes, a low beam beside the path, and a ring between the eye and the character whose hole
    // the segment from the eye to the chest passes through all along the rise.
    private void AddScenery(GraphicsDevice graphicsDevice)
    {
        _world.AddEntity(CreateShape(graphicsDevice, "OccluderGround", new BoxPrimitive(22f, 0.08f, 16f), new Vector3(0f, -0.04f, 0f), Quaternion.Identity, new Color(86, 96, 118)));
        AddOccluder(CreateShape(graphicsDevice, HighBeamName, new BoxPrimitive(HighBeamSize.X, HighBeamSize.Y, HighBeamSize.Z), HighBeamCenter, Quaternion.Identity, HighBeamColor), HighBeamCameraRadius);
        AddOccluder(CreateShape(graphicsDevice, LowBeamName, new BoxPrimitive(2.5f, 0.3f, 0.3f), new Vector3(3f, 1.5f, 2.5f), Quaternion.Identity, new Color(90, 150, 180)));
        AddOccluder(CreateShape(graphicsDevice, RingName, new TorusPrimitive(2f, 0.2f, 32), new Vector3(0f, 2.2f, 2.2f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2), new Color(230, 170, 60)));
    }

    private void AddOccluder(Entity entity, float cameraRadius = 0f)
    {
        _world.AddEntity(entity);
        _occluders.Add((entity, new CameraOccluderComponent { CameraRadius = cameraRadius }));
    }

    private static Entity CreateShape(GraphicsDevice graphicsDevice, string name, GeometricPrimitive primitive, Vector3 position, Quaternion orientation, Color color)
    {
        var entity = new Entity { Name = name };
        var component = new StaticModelComponent { CastShadows = true, ReceiveShadows = true };
        component.StaticModel = StaticModel.CreateFromPrimitive(primitive);
        component.StaticModel.Meshes[0].Initialize(graphicsDevice);
        component.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };
        component.Position = position;
        component.Orientation = orientation;
        entity.RootComponent = component;
        return entity;
    }
}
