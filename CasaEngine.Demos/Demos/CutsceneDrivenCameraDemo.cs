using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Camera tracks played by a game-driven director, chained on one camera, and a move that turns (ADR-0325, ADR-0326, ADR-0327).
/// One cutscene, built in code, is played by a director on a clock the demo advances at 15 steps per second. A skinned model
/// runs along a line (a looping clip and a <c>MoveBy</c>), then an instant <c>MoveBy</c> jumps it sideways and turns it by
/// -90 degrees (<c>turn_degrees</c>), and it runs on in its new direction. One camera plays three
/// <c>PlayCameraTrack</c> pieces back to back, each naming its track with <c>track</c>: a tracking shot beside the model, a piece
/// that follows the head bone (<c>follow</c> and <c>bone</c>) and swings around the model after its jump, and a closing shot
/// from in front.
/// <para/>
/// The director poses the camera at each of its steps, after the model of that step, so the camera that follows the head never
/// lags the model by one update of the world (ADR-0325 P1). The model and the camera are drawn interpolated between their steps
/// (ADR-0323): the directors attach the model, the demo attaches the camera to the same <see cref="RenderInterpolationClock"/>,
/// and the demo commits that clock right after its steps. The start of each piece is a cut, not a movement to draw (ADR-0325 P7).
/// <para/>
/// The standalone comparison plays the camera's own Hermite track at the same logic rate. Either mode can opt in to drawing
/// from the fractional track position (ADR-0342). The reticle projects the drawn head joint through the active view's camera.
/// <para/>
/// Types to look at: <see cref="CutsceneDirector"/> (<see cref="CutsceneDirector.Step"/>),
/// <see cref="PlayCameraTrackCutsceneActionData"/> (<see cref="PlayCameraTrackCutsceneActionData.TrackName"/>,
/// <see cref="PlayCameraTrackCutsceneActionData.FollowName"/>, <see cref="PlayCameraTrackCutsceneActionData.Bone"/>),
/// <see cref="MoveByCutsceneActionData"/> (<see cref="MoveByCutsceneActionData.TurnDegrees"/>), <see cref="CameraTrackComponent"/>,
/// <see cref="RenderInterpolationClock"/>.
/// </summary>
public sealed class CutsceneDrivenCameraDemo : Demo
{
    private const int StepsPerSecond = 15;
    private const double StepSeconds = 1d / StepsPerSecond;
    private const double TargetFramesPerSecond = 60d;
    private const string ModelName = "DrivenModel";
    private const string CameraName = "DrivenCamera";
    private const string StandaloneTrackName = "driven_demo_optics";
    private const string SideTrackName = "driven_side_tracking";
    private const string FollowTrackName = "driven_follow_orbit";
    private const string FrontTrackName = "driven_front_hold";
    private const string HeadBone = "mixamorig:Head";
    private const string RunClip = "Run";
    private const float RunDistance = 6f;
    private const float RunSeconds = 3f;
    private const float SecondRunDistance = 4f;
    private const float SecondRunSeconds = 3f;
    private const float JumpSideways = 3f;
    private const float JumpTurnDegrees = -90f;
    private const int RestartDelaySteps = 20;
    private const int TraceLineCount = 6;

    private static readonly Vector3 ModelStart = new(0f, 0f, 3f);

    private readonly List<string> _trace = [];
    private readonly StringBuilder _traceText = new(512);
    private CasaEngineGame _game;
    private World _world;
    private RenderInterpolationClock _clock;
    private CutsceneDirector _director;
    private CutsceneAsset _asset;
    private SkinnedMeshComponent _model;
    private PerspectiveCameraComponent _camera;
    private SteppedCameraTrack _cameraTrack;
    private Texture2D _pixel;
    private int _headJoint;
    private bool _standalone;
    private int _standaloneStep;
    private DisplaySettings _previousDisplay;
    private long _rateWindowStart;
    private int _rateWindowFrames;
    private double _measuredFramesPerSecond;
    private (float Fov, float Near, float Far) _logicOptics;
    private double _accumulatedSeconds;
    private bool _autoPlayPending;
    private int _restartCountdown = -1;
    private string _poseText = string.Empty;

    public override string Title => "Cutscene driven camera demo";

    public override string Description =>
        "A model runs and jumps through three camera tracks at 15 logic steps per second. The second track follows the head, " +
        "marked by a reticle from the drawn pose. Compare with a standalone Hermite track that animates the field of view and " +
        "clipping planes, and switch render-time track sampling on or off in either mode.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the play from the start", "Cutscene.Restart"),
        DemoControl.ForActions("stop the play where it is", "Cutscene.Stop"),
        DemoControl.ForActions("switch between driven and standalone tracks and restart", "Cutscene.Reset"),
        DemoControl.ForActions("turn render-time track sampling off or on", "ColorPipeline.Mode"),
        DemoControl.ForActions("turn the render interpolation off or on", "Ik.Toggle"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "A director on a game-driven clock plays PlayCameraTrack: the camera is posed at each step, after the model of that step.",
        "One camera plays three pieces in a row, each naming its track with the key track; no piece is lost between two of them.",
        "The second piece follows the head bone and swings around the model while it jumps sideways and turns.",
        "The cyan reticle tracks the same head joint the renderer draws, using the same view as the scene.",
        "The standalone track animates the lens and clipping planes; the overlay compares the drawn values with logic.",
        "The start of each piece and the jump are cuts, not slides.",
    };

    public override string DocumentationPath => "docs/engine/cutscene_commandes_sequentielles_async_coroutine.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        _standalone = Environment.GetEnvironmentVariable("CASAENGINE_DRIVEN_CAMERA_STANDALONE") == "1";
        _previousDisplay = game.GetDisplaySettings();
        game.ApplyDisplaySettings(_previousDisplay.WithVSync(false).WithRate(new DisplayRateSettings(true, TargetFramesPerSecond)),
            persistToProjectSettings: false);
        _rateWindowStart = Stopwatch.GetTimestamp();
        _rateWindowFrames = 0;
        _measuredFramesPerSecond = 0d;

        var riggedModel = game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb");
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);

        _model = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
        if (_model.SkeletonDefinition == null || !_model.SkeletonDefinition.TryGetJointIndex(HeadBone, out _headJoint))
        {
            _headJoint = -1;
            Logs.WriteWarning($"[CutsceneDrivenCameraDemo] The model has no '{HeadBone}' joint for the reticle.");
        }

        _world.AddEntity(new Entity { Name = ModelName, RootComponent = _model });
        AddScenery(game.GraphicsDevice);
        _pixel = new Texture2D(game.GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });

        // The clock the model and the camera are drawn on: advanced and committed by the demo, never by the world.
        _clock = _world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true);
        _clock.AdvancesWithWorld = false;
        _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        _director.RenderInterpolationClock = _clock;
        _director.EventRaised += OnEvent;
        _director.Ended += OnEnded;

        _asset = CreateAsset();
        ResetPose();
        _autoPlayPending = true;
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = CameraName };
        _camera = new PerspectiveCameraComponent
        {
            SampleCameraTrackAtRenderTime = Environment.GetEnvironmentVariable("CASAENGINE_DRIVEN_CAMERA_RENDER_SAMPLE") != "0",
        };
        _cameraTrack = new SteppedCameraTrack { Track = StandaloneTrackName };
        entity.RootComponent = _camera;
        entity.AddComponent(_cameraTrack);
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        return _camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        // Where the first piece puts the camera at its first key, before the play starts.
        camera.SetPositionAndTarget(new Vector3(4f, 1.4f, 3f), new Vector3(0f, 1.4f, 3f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_director == null || _clock == null)
        {
            return;
        }

        if (_autoPlayPending && _model?.Owner?.World != null && _camera?.Owner?.World != null)
        {
            _autoPlayPending = false;

            // A director attaches the models it poses, never a camera: the owner of the clock attaches it, once the entity is in the world.
            _camera.AttachRenderInterpolation(_clock);
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Reset"))
        {
            _standalone = !_standalone;
            PlayFromStart();
        }
        else if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            _restartCountdown = -1;
            _director.Stop();
            _cameraTrack.Stop();
        }

        if (DemoInput.WasPressed(_game, "ColorPipeline.Mode") && _camera != null)
        {
            _camera.SampleCameraTrackAtRenderTime = !_camera.SampleCameraTrackAtRenderTime;
        }

        if (DemoInput.WasPressed(_game, "Ik.Toggle"))
        {
            _clock.IsEnabled = !_clock.IsEnabled;
        }

        // The game's own clock: whole steps of 1/15 s, the remainder kept for the next frame.
        _accumulatedSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        _clock.Advance(gameTime.ElapsedGameTime.TotalSeconds);
        while (_accumulatedSeconds >= StepSeconds)
        {
            _accumulatedSeconds -= StepSeconds;
            StepOnce();

            // Both the skeleton and camera are final for this step, even when another step runs before drawing.
            _clock.Commit(_accumulatedSeconds);
        }

        RefreshPoseText();
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        var view = game.GameManager.ViewManager.ActiveView;
        if (spriteBatch == null || _director == null || _camera == null || view?.Camera != _camera)
        {
            return;
        }

        var font = game.FontSystem.GetFont(14);
        _rateWindowFrames++;
        double windowSeconds = Stopwatch.GetElapsedTime(_rateWindowStart).TotalSeconds;
        if (windowSeconds >= 1d)
        {
            _measuredFramesPerSecond = _rateWindowFrames / windowSeconds;
            _rateWindowFrames = 0;
            _rateWindowStart = Stopwatch.GetTimestamp();
        }

        _traceText.Clear();
        _traceText.Append(_standalone ? "Standalone Hermite track" : "Director-driven tracks")
            .Append(", ").Append(StepsPerSecond).Append(" steps/s, step ").Append(_standalone ? _standaloneStep : _director.PlayElapsedFrames)
            .Append(CultureInfo.InvariantCulture, $" | {_measuredFramesPerSecond:0.0} fps (target 60)\n");
        _traceText.Append(_clock.IsEnabled ? "Interpolation ON" : "Interpolation OFF")
            .AppendLine(_camera.SampleCameraTrackAtRenderTime ? " | Track sampling ON" : " | Track sampling OFF");
        _traceText.Append(CultureInfo.InvariantCulture,
            $"FOV (deg) / near / far: drawn {MathHelper.ToDegrees(_camera.FieldOfView):0.00} / {_camera.NearPlane:0.00} / {_camera.FarPlane:0.00}");
        _traceText.AppendLine(CultureInfo.InvariantCulture, $"   logic {_logicOptics.Fov:0.00} / {_logicOptics.Near:0.00} / {_logicOptics.Far:0.00}");
        _traceText.AppendLine(_poseText);
        for (int index = 0; index < _trace.Count; index++)
        {
            _traceText.AppendLine(_trace[index]);
        }

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        DrawJointMarker(spriteBatch, new Viewport(view.Surface.ViewportRect), game.GraphicsDevice.Viewport.Bounds.Location);
        font.DrawText(spriteBatch, _traceText.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean: the director stays registered and is released here.
        if (_director != null)
        {
            _director.EventRaised -= OnEvent;
            _director.Ended -= OnEnded;
            _director.Stop();
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_director);
        }

        if (_clock != null)
        {
            _world?.RuntimeSystems.ReleaseRenderInterpolationClock(_clock);
        }

        _pixel?.Dispose();
        _pixel = null;
        _game?.ApplyDisplaySettings(_previousDisplay, persistToProjectSettings: false);
        _clock = null;
        _director = null;
        _asset = null;
        _model = null;
        _camera = null;
        _cameraTrack = null;
        _trace.Clear();
        _poseText = string.Empty;
        _world = null;
        _game = null;
        _accumulatedSeconds = 0d;
        _autoPlayPending = false;
        _restartCountdown = -1;
    }

    // The whole cutscene, built in code. The model branch and the camera branch run in one Parallel; the events name the beats in
    // the trace. The three pieces name their tracks (Content/Cameras/driven_*.cameratrack, catalogued by name).
    private static CutsceneAsset CreateAsset()
    {
        return new CutsceneAsset
        {
            Name = "DrivenCamera",
            RootAction = new ParallelCutsceneActionData
            {
                Actions =
                {
                    new SequenceCutsceneActionData
                    {
                        Actions =
                        {
                            new PlayClipCutsceneActionData { EntityName = ModelName, Clip = RunClip, Loop = true, Wait = PlayClipWait.None },
                            new MoveByCutsceneActionData { EntityName = ModelName, Offset = new Vector3(0f, 0f, -RunDistance), Seconds = RunSeconds },
                            new EventCutsceneActionData { Name = "jump" },

                            // Instant: the offset is in the orientation the model has when the action starts, the turn is written at once.
                            new MoveByCutsceneActionData
                            {
                                EntityName = ModelName,
                                Offset = new Vector3(JumpSideways, 0f, 0f),
                                Seconds = 0f,
                                TurnDegrees = JumpTurnDegrees,
                            },
                            new MoveByCutsceneActionData { EntityName = ModelName, Offset = new Vector3(0f, 0f, -SecondRunDistance), Seconds = SecondRunSeconds },
                            new EventCutsceneActionData { Name = "run ended" },
                        },
                    },
                    new SequenceCutsceneActionData
                    {
                        Actions =
                        {
                            new EventCutsceneActionData { Name = "piece 1: tracking shot" },
                            new PlayCameraTrackCutsceneActionData { EntityName = CameraName, TrackName = SideTrackName },
                            new EventCutsceneActionData { Name = "piece 2: follows the head" },
                            new PlayCameraTrackCutsceneActionData
                            {
                                EntityName = CameraName,
                                TrackName = FollowTrackName,
                                FollowName = ModelName,
                                Bone = HeadBone,
                            },
                            new EventCutsceneActionData { Name = "piece 3: from in front" },
                            new PlayCameraTrackCutsceneActionData { EntityName = CameraName, TrackName = FrontTrackName },
                        },
                    },
                },
            },
        };
    }

    private void StepOnce()
    {
        if (_director == null)
        {
            return;
        }

        if (_restartCountdown >= 0 && --_restartCountdown < 0)
        {
            PlayFromStart();
            return;
        }

        if (!_standalone)
        {
            _director.Step();
        }
        else if (_cameraTrack.IsPlaying)
        {
            _cameraTrack.Step();
            _standaloneStep++;
            if (_cameraTrack.IsEnded)
            {
                _restartCountdown = RestartDelaySteps;
            }
        }
    }

    private void PlayFromStart()
    {
        if (_director == null || _camera?.RenderInterpolationClock == null)
        {
            return;
        }

        _restartCountdown = -1;
        _standaloneStep = 0;
        _trace.Clear();
        _director.Stop();
        _cameraTrack.Stop();
        ResetPose();
        if (_standalone)
        {
            _cameraTrack.Play();
        }
        else
        {
            InitializeCamera(_camera);
            _camera.FieldOfView = PerspectiveCameraComponent.DefaultFieldOfView;
            _camera.NearPlane = CameraComponent.DefaultNearPlane;
            _camera.FarPlane = CameraComponent.DefaultFarPlane;
            _director.Play(_asset);
        }

        _camera.ResetInterpolation();
    }

    private void ResetPose()
    {
        if (_model == null)
        {
            return;
        }

        _model.LocalPosition = ModelStart;
        _model.LocalOrientation = Quaternion.Identity;

        _model.ResetInterpolation();
    }

    private void RefreshPoseText()
    {
        if (_model == null || _camera == null)
        {
            return;
        }

        Vector3 model = _model.WorldMatrixWithScale.Translation;
        Vector3 camera = _camera.Position;
        float yaw = MathHelper.ToDegrees(MathF.Atan2(-_model.WorldMatrixWithScale.Forward.X, -_model.WorldMatrixWithScale.Forward.Z));
        _poseText = $"model {Format(model)}  turned {yaw:0}  camera {Format(camera)}";
        _logicOptics = (MathHelper.ToDegrees(_camera.FieldOfView), _camera.NearPlane, _camera.FarPlane);
    }

    private void DrawJointMarker(SpriteBatch spriteBatch, Viewport viewViewport, Point overlayOrigin)
    {
        if (!_model.TryGetDrawnJoint(_headJoint, out var joint))
        {
            return;
        }

        Vector3 screen = viewViewport.Project(joint.Translation, _camera.ProjectionMatrix, _camera.ViewMatrix, _model.WorldMatrixWithScale);
        if (!(screen.Z >= 0f && screen.Z <= 1f && viewViewport.Bounds.Contains(screen.X, screen.Y)))
        {
            return;
        }

        int x = (int)MathF.Round(screen.X) - overlayOrigin.X;
        int y = (int)MathF.Round(screen.Y) - overlayOrigin.Y;
        spriteBatch.Draw(_pixel, new Rectangle(x - 9, y - 2, 19, 5), Color.Black);
        spriteBatch.Draw(_pixel, new Rectangle(x - 2, y - 9, 5, 19), Color.Black);
        spriteBatch.Draw(_pixel, new Rectangle(x - 8, y - 1, 17, 3), Color.Cyan);
        spriteBatch.Draw(_pixel, new Rectangle(x - 1, y - 8, 3, 17), Color.Cyan);
    }

    private static string Format(Vector3 value)
        => string.Create(CultureInfo.InvariantCulture, $"({value.X:0.00}, {value.Y:0.00}, {value.Z:0.00})");

    private void OnEvent(in CutsceneEventNotification notification)
    {
        string line = $"'{notification.Name}' at step {notification.ElapsedFrames} ({notification.ElapsedSeconds:0.000} s)";
        Logs.WriteInfo($"[CutsceneDrivenCameraDemo] {line}");
        _trace.Add(line);
        while (_trace.Count > TraceLineCount)
        {
            _trace.RemoveAt(0);
        }
    }

    private void OnEnded(object sender, CutsceneEndedEventArgs args)
    {
        if (args.State == CutsceneRuntimeState.Completed)
        {
            // The pause before the next play is counted in steps of the same clock.
            _restartCountdown = RestartDelaySteps;
        }
        else if (args.State != CutsceneRuntimeState.Stopped)
        {
            Logs.WriteWarning($"[CutsceneDrivenCameraDemo] the cutscene ended as {args.State}.");
        }
    }

    // A wide ground and pillars along the two lanes of the model, so the camera shows the scenery sliding past.
    private void AddScenery(GraphicsDevice graphicsDevice)
    {
        _world!.AddEntity(CreateBox(graphicsDevice, "DrivenGround", new BoxPrimitive(22f, 0.08f, 16f), new Vector3(4f, -0.04f, 0f), new Color(86, 96, 118)));
        for (int index = 0; index < 5; index++)
        {
            float z = -4f + index * 2f;
            _world.AddEntity(CreateBox(graphicsDevice, $"DrivenPillarLeft{index}", new BoxPrimitive(0.35f, 1.4f, 0.35f), new Vector3(-1.8f, 0.7f, z), new Color(180, 120, 90)));
            _world.AddEntity(CreateBox(graphicsDevice, $"DrivenPillarRight{index}", new BoxPrimitive(0.35f, 1.4f, 0.35f), new Vector3(1.8f, 0.7f, z), new Color(90, 150, 180)));
        }

        for (int index = 0; index < 3; index++)
        {
            float x = 5f + index * 2f;
            _world.AddEntity(CreateBox(graphicsDevice, $"DrivenPillarNear{index}", new BoxPrimitive(0.35f, 1.4f, 0.35f), new Vector3(x, 0.7f, -1.2f), new Color(180, 120, 90)));
            _world.AddEntity(CreateBox(graphicsDevice, $"DrivenPillarFar{index}", new BoxPrimitive(0.35f, 1.4f, 0.35f), new Vector3(x, 0.7f, -4.8f), new Color(90, 150, 180)));
        }
    }

    private static Entity CreateBox(GraphicsDevice graphicsDevice, string name, BoxPrimitive box, Vector3 position, Color color)
    {
        var entity = new Entity { Name = name };
        var component = new StaticModelComponent();
        component.StaticModel = StaticModel.CreateFromPrimitive(box);
        component.StaticModel.Meshes[0].Initialize(graphicsDevice);
        component.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };
        component.Position = position;
        entity.RootComponent = component;
        return entity;
    }

    // Let the demo own the tick, without advancing an autonomous play a second time in World.Update.
    private sealed class SteppedCameraTrack : CameraTrackComponent
    {
        public override void Update(float elapsedTime) { }

        public void Step() => base.Update((float)StepSeconds);
    }
}
