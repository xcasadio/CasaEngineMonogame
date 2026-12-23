using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Camera tracks played by a game-driven director, chained on one camera, and a move that turns (ADR-0352, ADR-0353, ADR-0354).
/// One cutscene, built in code, is played by a director on a clock the demo advances at 15 steps per second. A skinned model
/// runs along a line (a looping clip and a <c>MoveBy</c>), then an instant <c>MoveBy</c> jumps it sideways and turns it by
/// -90 degrees (<c>turn_degrees</c>), and it runs on in its new direction. One camera plays three
/// <c>PlayCameraTrack</c> pieces back to back, each naming its track with <c>track</c>: a tracking shot beside the model, a piece
/// that follows the head bone (<c>follow</c> and <c>bone</c>) and swings around the model after its jump, and a closing shot
/// from in front.
/// <para/>
/// The director poses the camera at each of its steps, after the model of that step, so the camera that follows the head never
/// lags the model by one update of the world (ADR-0352 P1). The model and the camera are drawn interpolated between their steps
/// (ADR-0350): the directors attach the model, the demo attaches the camera to the same <see cref="RenderInterpolationClock"/>,
/// and the demo commits that clock right after its steps. The start of each piece is a cut, not a movement to draw (ADR-0352 P7).
/// <para/>
/// The standalone comparison advances the Hermite track once before committing a batch of steps (ADR-0370).
/// The reticle marks the drawn head joint and a child disk follows the drawn foot XZ when the demo's opt-ins are enabled.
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
    private const string FootBone = "mixamorig:LeftFoot";
    private const string RunClip = "Run";
    private const float RunDistance = 6f;
    private const float RunSeconds = 3f;
    private const float SecondRunDistance = 4f;
    private const float SecondRunSeconds = 3f;
    private const float JumpSideways = 3f;
    private const float JumpTurnDegrees = -90f;
    private const int RestartDelaySteps = 20;
    private const int TraceLineCount = 6;
    private const int CatchUpAfterStep = 19;

    private static readonly Vector3 ModelStart = new(0f, 0f, 3f);

    private readonly List<string> _trace = [];
    private readonly StringBuilder _traceText = new(512);
    private CasaEngineGame _game;
    private World _world;
    private RenderInterpolationClock _clock;
    private CutsceneDirector _director;
    private CutsceneAsset _asset;
    private CameraTrackAsset _followTrack;
    private SkinnedMeshComponent _model;
    private RiggedModel _diskModel;
    private SkinnedMeshComponent _drawnDisk;
    private SkinnedMeshComponent _logicDisk;
    private PerspectiveCameraComponent _camera;
    private SteppedCameraTrack _cameraTrack;
    private Texture2D _pixel;
    private int _headJoint;
    private int _footJoint;
    private bool _standalone;
    private int _standaloneStep;
    private DisplaySettings _previousDisplay;
    private long _rateWindowStart;
    private int _rateWindowFrames;
    private double _measuredFramesPerSecond;
    private (float Fov, float Near, float Far) _logicOptics;
    private Vector3 _logicEye;
    private bool _followingHead;
    private double _accumulatedSeconds;
    private bool _autoPlayPending;
    private int _restartCountdown = -1;
    private string _poseText = string.Empty;
    private string _catchUpText = string.Empty;

    public override string Title => "Cutscene driven camera demo";

    public override string Description =>
        "Compare a driven head follow through its final interval with a standalone Hermite track that catches up two steps " +
        "in one update. The cyan disk can follow the drawn foot; the orange disk always shows the logic placement.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the play from the start", "Cutscene.Restart"),
        DemoControl.ForActions("stop the play where it is", "Cutscene.Stop"),
        DemoControl.ForActions("switch between driven and standalone tracks and restart", "Cutscene.Reset"),
        DemoControl.ForActions("toggle render-time track sampling and drawn child placement", "ColorPipeline.Mode"),
        DemoControl.ForActions("turn the render interpolation off or on", "Ik.Toggle"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "A director on a game-driven clock plays PlayCameraTrack: the camera is posed at each step, after the model of that step.",
        "One camera plays three pieces in a row, each naming its track with the key track; no piece is lost between two of them.",
        "The second piece follows the head bone and swings around the model while it jumps sideways and turns.",
        "The cyan reticle tracks the same head joint the renderer draws, using the same view as the scene.",
        "The standalone track advances once for a catch-up batch. The overlay compares the drawn eye and optics with logic.",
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

        var modelEntity = new Entity { Name = ModelName, RootComponent = _model };
        if (_model.SkeletonDefinition?.TryGetJointIndex(FootBone, out _footJoint) == true)
        {
            AddFootDisks(game.GraphicsDevice);
        }
        else
        {
            Logs.WriteWarning($"[CutsceneDrivenCameraDemo] The model has no '{FootBone}' joint for the foot disks.");
        }

        _world.AddEntity(modelEntity);
        _followTrack = game.AssetContentManager.LoadFromFile<CameraTrackAsset>($@"Cameras\{FollowTrackName}.cameratrack");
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
            _model.AttachRenderInterpolation(_clock);
            UpdateDiskBinding();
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
            UpdateDiskBinding();
        }

        if (DemoInput.WasPressed(_game, "Ik.Toggle"))
        {
            _clock.IsEnabled = !_clock.IsEnabled;
        }

        // The game's own clock: whole steps of 1/15 s, the remainder kept for the next frame.
        _accumulatedSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        _clock.Advance(gameTime.ElapsedGameTime.TotalSeconds);

        int pendingSteps = (int)(_accumulatedSeconds / StepSeconds);
        bool advanceStandalone = _standalone && _cameraTrack.IsPlaying && pendingSteps > 0;
        if (advanceStandalone && _standaloneStep == CatchUpAfterStep && pendingSteps == 1)
        {
            // Hold one due step so the next update must catch up without a draw between its commits.
            return;
        }

        double firstCommit = 0d;
        if (advanceStandalone)
        {
            _cameraTrack.Advance(pendingSteps * StepSeconds);
            firstCommit = _clock.TimeSeconds - _accumulatedSeconds + StepSeconds;
        }

        for (int step = 0; step < pendingSteps; step++)
        {
            _accumulatedSeconds -= StepSeconds;
            StepOnce(advanceStandalone);
            PlaceLogicDisks();

            // Both the skeleton and camera are final for this step, even when another step runs before drawing.
            _clock.Commit(_accumulatedSeconds);
        }

        if (advanceStandalone && pendingSteps > 1)
        {
            _catchUpText = string.Create(CultureInfo.InvariantCulture,
                $"Catch-up through step {_standaloneStep}: commits {firstCommit:0.000} to {_clock.TimeSeconds - _accumulatedSeconds:0.000} s | 1 track advance, {pendingSteps} commits");
            Logs.WriteInfo($"[CutsceneDrivenCameraDemo] {_catchUpText}");
        }

        if (advanceStandalone && _cameraTrack.IsEnded)
        {
            _restartCountdown = RestartDelaySteps;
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
            .Append(_camera.SampleCameraTrackAtRenderTime ? " | Track sample + child binding ON" : " | Track sample + child binding OFF")
            .AppendLine(CultureInfo.InvariantCulture, $" | alpha {_clock.Alpha:0.00}");
        _traceText.Append(CultureInfo.InvariantCulture,
            $"FOV (deg) / near / far: drawn {MathHelper.ToDegrees(_camera.FieldOfView):0.00} / {_camera.NearPlane:0.00} / {_camera.FarPlane:0.00}");
        _traceText.AppendLine(CultureInfo.InvariantCulture, $"   logic {_logicOptics.Fov:0.00} / {_logicOptics.Near:0.00} / {_logicOptics.Far:0.00}");
        _traceText.AppendLine(_poseText);
        Vector3 drawnEye = _camera.Position;
        _traceText.AppendLine(CultureInfo.InvariantCulture,
            $"Eye drawn {Format(drawnEye)} | logic {Format(_logicEye)} | gap {Vector3.Distance(drawnEye, _logicEye):0.0000} m");
        if (_drawnDisk != null && _model.TryGetDrawnJoint(_footJoint, out var foot))
        {
            _traceText.AppendLine(CultureInfo.InvariantCulture,
                $"Foot XZ drawn ({foot.M41:0.000}, {foot.M43:0.000}) | orange logic disk ({_logicDisk.LocalPosition.X:0.000}, {_logicDisk.LocalPosition.Z:0.000})");
        }

        if (_standalone)
        {
            _traceText.AppendLine(_catchUpText);
        }
        else if (_followingHead && _cameraTrack.IsEnded && _model.TryGetDrawnJoint(_headJoint, out var head)
                 && _followTrack.TrySampleAt(
                     _followTrack.GetKey(_followTrack.KeyCount - 1).TimeSeconds - ((1d - _clock.Alpha) / StepsPerSecond), out var key))
        {
            Vector3 headWorld = Vector3.Transform(head.Translation, _model.WorldMatrixWithScale);
            _traceText.AppendLine(CultureInfo.InvariantCulture,
                $"Final follow interval (logic ended): eye - key - drawn head = {(drawnEye - key.Position - headWorld).Length():0.0000} m");
        }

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
        _diskModel?.Dispose();
        _diskModel = null;
        _logicDisk = null;
        _drawnDisk = null;
        _followTrack = null;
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

    private void StepOnce(bool advanceStandalone)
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
        else if (advanceStandalone)
        {
            _standaloneStep++;
            _model.SeekAnimation((float)(_standaloneStep * StepSeconds));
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
        _followingHead = false;
        _catchUpText = string.Empty;
        _trace.Clear();
        _director.Stop();
        _cameraTrack.Stop();
        ResetPose();
        if (_standalone)
        {
            _model.AnimationPlaybackSpeed = 0f;
            if (!_model.PlayAnimation(RunClip))
            {
                Logs.WriteWarning($"[CutsceneDrivenCameraDemo] Clip '{RunClip}' not found for the standalone comparison.");
            }

            _cameraTrack.Play();
            _cameraTrack.AlignPresentationClock(_clock, _clock.TimeSeconds - _accumulatedSeconds, 0d);
            _model.ResetInterpolation();
        }
        else
        {
            _model.AnimationPlaybackSpeed = 1f;
            InitializeCamera(_camera);
            _camera.FieldOfView = PerspectiveCameraComponent.DefaultFieldOfView;
            _camera.NearPlane = CameraComponent.DefaultNearPlane;
            _camera.FarPlane = CameraComponent.DefaultFarPlane;
            _director.Play(_asset);
        }

        PlaceLogicDisks();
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
        _logicEye = _camera.Position;
        float yaw = MathHelper.ToDegrees(MathF.Atan2(-_model.WorldMatrixWithScale.Forward.X, -_model.WorldMatrixWithScale.Forward.Z));
        _poseText = $"model {Format(model)}  turned {yaw:0}";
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
        if (notification.Name == "piece 2: follows the head")
        {
            _followingHead = true;
        }
        else if (notification.Name == "piece 3: from in front")
        {
            _followingHead = false;
        }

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

        private void AddFootDisks(GraphicsDevice device)
        {
            var cylinder = new CylinderPrimitive(height: 0.02f, diameter: 0.32f);
            var vertices = new VertexPositionTextureNormalTangentWeights[cylinder.Vertices.Count];
            for (int index = 0; index < vertices.Length; index++)
            {
                var vertex = cylinder.Vertices[index];
                vertices[index] = new VertexPositionTextureNormalTangentWeights
                {
                    Position = vertex.Position,
                    Normal = vertex.Normal,
                    TextureCoordinate = vertex.TextureCoordinate,
                    Color = Vector4.One,
                    BlendWeights = Vector4.UnitX,
                };
            }

            var node = new RiggedModel.RiggedModelNode { Name = "Disk", IsThisARealBone = true, BoneShaderFinalTransformIndex = 0 };
            _diskModel = new RiggedModel
            {
                RootNodeOfTree = node,
                Meshes =
                [
                    new RiggedModel.RiggedModelMesh
                    {
                        Vertices = vertices,
                        Indices = cylinder.Indices.ConvertAll(static index => (int)index).ToArray(),
                        NodeRefContainingAnimatedTransform = node,
                        Min = new Vector3(-0.16f, -0.01f, -0.16f),
                        Max = new Vector3(0.16f, 0.01f, 0.16f),
                        MeshInitialTransformFromNodeMg = Matrix.Identity,
                    },
                ],
            };
            _diskModel.FlatListToAllNodes.Add(node);
            _diskModel.InitializeRuntimeAnimation();
            _diskModel.Initialize(device);
            var mesh = new SkinnedMesh();
            mesh.SetRiggedModel(_diskModel);

            _logicDisk = new SkinnedMeshComponent { SkinnedMesh = mesh, TintColor = Color.Orange.ToVector3(), TintAmount = 1f };
            _logicDisk.LocalPosition = new Vector3(0f, 0.025f, 0f);
            _model.Owner.AddChild(new Entity { Name = "LogicFootDisk", RootComponent = _logicDisk });
            _drawnDisk = new SkinnedMeshComponent { SkinnedMesh = mesh, TintColor = Color.Cyan.ToVector3(), TintAmount = 1f };
            _drawnDisk.LocalPosition = new Vector3(0f, 0.055f, 0f);
            _drawnDisk.LocalScale = new Vector3(0.65f, 1f, 0.65f);
            _model.Owner.AddChild(new Entity { Name = "DrawnFootDisk", RootComponent = _drawnDisk });
        }

        private void UpdateDiskBinding()
        {
            if (_drawnDisk == null)
            {
                return;
            }

            if (_camera.SampleCameraTrackAtRenderTime)
            {
                _drawnDisk.BindDrawnJointXZ(_model, _footJoint);
            }
            else
            {
                _drawnDisk.ClearDrawnJointXZ();
            }
        }

        private void PlaceLogicDisks()
        {
            if (_logicDisk == null || _model.CurrentModelPose is not { } pose)
            {
                return;
            }

            Vector3 foot = pose.GetTransform(_footJoint).Translation;
            _logicDisk.LocalPosition = new Vector3(foot.X, _logicDisk.LocalPosition.Y, foot.Z);
            _drawnDisk.LocalPosition = new Vector3(foot.X, _drawnDisk.LocalPosition.Y, foot.Z);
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

        public void Advance(double seconds) => base.Update((float)seconds);
    }
}
