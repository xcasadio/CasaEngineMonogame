using System;
using System.Collections.Generic;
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
/// -90 degrees (<c>turn_degrees</c>), and it runs on in its new direction. One camera, with no track of its own, plays three
/// <c>PlayCameraTrack</c> pieces back to back, each naming its track with <c>track</c>: a tracking shot beside the model, a piece
/// that follows the head bone (<c>follow</c> and <c>bone</c>) and swings around the model after its jump, and a closing shot
/// from in front.
/// <para/>
/// The director poses the camera at each of its steps, after the model of that step, so the camera that follows the head never
/// lags the model by one update of the world (ADR-0325 P1). The model and the camera are drawn interpolated between their steps
/// (ADR-0323): the directors attach the model, the demo attaches the camera to the same <see cref="RenderInterpolationClock"/>,
/// and the demo commits that clock right after its steps. The start of each piece is a cut, not a movement to draw (ADR-0325 P7).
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
    private const string ModelName = "DrivenModel";
    private const string CameraName = "DrivenCamera";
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
    private Entity _cameraEntity;
    private double _accumulatedSeconds;
    private bool _autoPlayPending;
    private bool _cameraAttached;
    private int _restartCountdown = -1;
    private string _poseText = string.Empty;

    public override string Title => "Cutscene driven camera demo";

    public override string Description =>
        "One cutscene on a clock the demo advances at 15 steps per second: a model runs, jumps sideways and turns by -90 degrees " +
        "(MoveBy with turn_degrees), while one camera with no track of its own plays three tracks in a row (PlayCameraTrack with " +
        "track), the second following the head of the model. The director poses the camera at its own steps.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the play from the start", "Cutscene.Restart"),
        DemoControl.ForActions("stop the play where it is", "Cutscene.Stop"),
        DemoControl.ForActions("turn the render interpolation off or on", "Ik.Toggle"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "A director on a game-driven clock plays PlayCameraTrack: the camera is posed at each step, after the model of that step.",
        "One camera plays three pieces in a row, each naming its track with the key track; no piece is lost between two of them.",
        "The second piece follows the head bone and swings around the model while it jumps sideways and turns.",
        "The jump is an instant MoveBy with turn_degrees -90: the model lands a few metres to its right and faces that way.",
        "Interpolated, the model and the camera move smoothly; the start of each piece and the jump are cuts, not slides.",
    };

    public override string DocumentationPath => "docs/engine/cutscene_commandes_sequentielles_async_coroutine.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;

        var riggedModel = game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb");
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);

        _model = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
        _world.AddEntity(new Entity { Name = ModelName, RootComponent = _model });
        AddScenery(game.GraphicsDevice);

        // The clock the model and the camera are drawn on: advanced and committed by the demo, never by the world.
        _clock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / StepsPerSecond);
        _clock.AdvancesWithWorld = false;
        _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        _director.RenderInterpolationClock = _clock;
        _director.EventRaised += OnEvent;
        _director.Ended += OnEnded;

        _asset = CreateAsset();
        ResetPose();
        _autoPlayPending = true;
    }

    // Created after Initialize, so the camera entity comes after the model in the world. The camera component names no track of
    // its own: every piece names its track (ADR-0326).
    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = CameraName };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;
        entity.AddComponent(new CameraTrackComponent());
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        _cameraEntity = entity;
        return camera;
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

        if (_autoPlayPending && _model?.Owner?.World != null && _cameraEntity?.World != null)
        {
            _autoPlayPending = false;

            // A director attaches the models it poses, never a camera: the owner of the clock attaches it, once the entity is in the world.
            _cameraEntity.RootComponent!.AttachRenderInterpolation(_clock);
            _cameraAttached = true;
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            _restartCountdown = -1;
            _director.Stop();
        }

        if (DemoInput.WasPressed(_game, "Ik.Toggle"))
        {
            _clock.IsEnabled = !_clock.IsEnabled;
        }

        // The game's own clock: whole steps of 1/15 s, the remainder kept for the next frame.
        _accumulatedSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        _clock.Advance(gameTime.ElapsedGameTime.TotalSeconds);
        double stepSeconds = 1d / StepsPerSecond;
        bool stepped = false;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            StepOnce();
            stepped = true;
        }

        // One commit per frame, after its steps, dated by what the accumulator still holds (ADR-0323). The director has already
        // posed the model and the camera in each step, so the commit needs nothing from the update of the world (ADR-0325 P1).
        if (stepped)
        {
            _clock.Commit(_accumulatedSeconds);
        }

        RefreshPoseText();
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _director == null)
        {
            return;
        }

        var font = game.FontSystem.GetFont(14);
        _traceText.Clear();
        _traceText.Append("=== Driven camera, ").Append(StepsPerSecond).Append(" steps per second, step ")
            .Append(_director.PlayElapsedFrames)
            .Append(_clock is { IsEnabled: true } ? ", interpolated ===" : ", by steps ===").AppendLine();
        _traceText.AppendLine(_poseText);
        for (int index = 0; index < _trace.Count; index++)
        {
            _traceText.AppendLine(_trace[index]);
        }

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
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

        _clock = null;
        _director = null;
        _asset = null;
        _model = null;
        _cameraEntity = null;
        _trace.Clear();
        _poseText = string.Empty;
        _world = null;
        _game = null;
        _accumulatedSeconds = 0d;
        _autoPlayPending = false;
        _cameraAttached = false;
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

        _director.Step();
    }

    private void PlayFromStart()
    {
        if (_world == null || _director == null || _asset == null)
        {
            return;
        }

        _restartCountdown = -1;
        _director.Stop();
        ResetPose();
        _director.Play(_asset);
    }

    private void ResetPose()
    {
        if (_model == null)
        {
            return;
        }

        _model.LocalPosition = ModelStart;
        _model.LocalOrientation = Quaternion.Identity;

        // A new play puts the model and the camera back: a jump, not a movement to draw.
        _model.ResetInterpolation();
        if (_cameraAttached)
        {
            _cameraEntity?.RootComponent?.ResetInterpolation();
        }
    }

    private void RefreshPoseText()
    {
        if (_model == null || _cameraEntity?.RootComponent == null)
        {
            return;
        }

        Vector3 model = _model.WorldMatrixWithScale.Translation;
        Vector3 camera = _cameraEntity.RootComponent.WorldMatrixWithScale.Translation;
        float yaw = MathHelper.ToDegrees(MathF.Atan2(-_model.WorldMatrixWithScale.Forward.X, -_model.WorldMatrixWithScale.Forward.Z));
        _poseText = $"model {Format(model)}  turned {yaw:0}  camera {Format(camera)}";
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
}
