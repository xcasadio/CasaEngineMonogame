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
/// A camera track that follows a bone (ADR-0320). A skinned model walks away along a line, posed by a director on a clock the demo
/// advances at 15 steps per second; the camera plays a track whose keys are offsets, in world axes, from the head of the model
/// (<c>PlayCameraTrack</c> with <c>follow</c> and <c>bone</c>), so the camera stays behind the head while the track
/// slowly dollies in and out.
/// <para/>
/// The model and the camera are drawn interpolated between their two last steps (ADR-0323): both roots are attached to one
/// <see cref="RenderInterpolationClock"/>. The rule that keeps them together is the order of the commit: the demo steps the model
/// before <c>World.Update</c>, the world updates the camera entity (which poses the camera from the logic pose of the bone), and
/// the demo commits the clock after that update, in <see cref="PostUpdate"/>, so the bone and the camera are captured in the same
/// step. Committing before the world update would capture the camera one commit late: it would shake against the model.
/// <para/>
/// Types to look at: <see cref="PlayCameraTrackCutsceneActionData"/> (<see cref="PlayCameraTrackCutsceneActionData.FollowName"/>,
/// <see cref="PlayCameraTrackCutsceneActionData.Bone"/>), <see cref="CameraTrackComponent"/>, <see cref="RenderInterpolationClock"/>.
/// </summary>
public sealed class CutsceneCameraFollowDemo : Demo
{
    private const int StepsPerSecond = 15;
    private const string ModelName = "FollowModel";
    private const string CameraName = "FollowCamera";
    private const string TrackName = "follow_dolly";
    private const string HeadBone = "mixamorig:Head";
    private const string WalkClip = "Walk";
    private const float WalkDistance = 6f;
    private const float WalkSeconds = 6f;
    private const int RestartDelaySteps = 20;
    private const int TraceLineCount = 4;

    private static readonly Vector3 ModelStart = new(0f, 0f, 3f);

    private readonly List<string> _trace = [];
    private readonly StringBuilder _traceText = new(512);
    private CasaEngineGame _game;
    private World _world;
    private RenderInterpolationClock _clock;
    private CutsceneDirector _modelDirector;
    private CutsceneAsset _walkAsset;
    private CutsceneAsset _trackAsset;
    private SkinnedMeshComponent _model;
    private Entity _cameraEntity;
    private double _accumulatedSeconds;
    private bool _steppedThisFrame;
    private bool _autoPlayPending;
    private bool _cameraAttached;
    private int _restartCountdown = -1;
    private string _poseText = string.Empty;

    public override string Title => "Cutscene camera follow demo";

    public override string Description =>
        "A camera that follows the head of a walking model. The track gives the camera an offset from the head, in world " +
        "axes (PlayCameraTrack with follow and bone), and the model is posed by a director on a clock the demo advances at 15 " +
        "steps per second. Both are drawn interpolated between their steps, which a key turns off and on.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the play from the start", "Cutscene.Restart"),
        DemoControl.ForActions("stop the play where it is", "Cutscene.Stop"),
        DemoControl.ForActions("turn the render interpolation off or on", "Ik.Toggle"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The camera plays a track of offsets from the head bone of the model: PlayCameraTrack with follow and bone.",
        "The model is posed by steps (15 per second) and the camera follows its logic pose at each update of the world.",
        "The demo commits the interpolation clock after the world update, so the bone and the camera are captured in the same step.",
        "Interpolated, the model and the camera move smoothly and the model stays still on the screen; off, both move by whole steps.",
        "The play starts again by itself after the model has walked its line.",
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
        _modelDirector = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        _modelDirector.RenderInterpolationClock = _clock;
        _modelDirector.EventRaised += OnEvent;
        _modelDirector.Ended += OnModelEnded;

        // The camera track is played by the director of the world: a director on a game-driven clock does not play it.
        _world.RuntimeSystems.CutsceneDirector.Ended += OnTrackEnded;

        _walkAsset = CreateWalkAsset();
        _trackAsset = CreateTrackAsset();
        ResetPose();
        _autoPlayPending = true;
    }

    // Created after Initialize, so the camera entity comes after the model in the world.
    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = CameraName };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;
        entity.AddComponent(new CameraTrackComponent { Track = TrackName });
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        _cameraEntity = entity;
        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        // Where the track puts the camera at its first key, before the play starts.
        camera.SetPositionAndTarget(new Vector3(0f, 1.6f, 6.4f), new Vector3(0f, 1.6f, 3f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_modelDirector == null || _clock == null)
        {
            return;
        }

        if (_autoPlayPending && _model?.Owner?.World != null && _cameraEntity?.World != null)
        {
            _autoPlayPending = false;

            // The directors attach the models they pose, never a camera: the owner of the clock attaches it, once the entity is in the world.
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
            _modelDirector.Stop();
            _world?.RuntimeSystems.CutsceneDirector.Stop();
        }

        if (DemoInput.WasPressed(_game, "Ik.Toggle"))
        {
            _clock.IsEnabled = !_clock.IsEnabled;
        }

        // The game's own clock: whole steps of 1/15 s, the remainder kept for the next frame. The steps come before the world
        // update: the world updates the camera entity, which reads the logic pose of the bone.
        _accumulatedSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        _clock.Advance(gameTime.ElapsedGameTime.TotalSeconds);
        double stepSeconds = 1d / StepsPerSecond;
        _steppedThisFrame = false;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            StepOnce();
            _steppedThisFrame = true;
        }
    }

    /// <summary>
    /// The commit of the step, after the update of the world: the camera has read the bone and posed itself, so one commit captures
    /// the bone, the model and the camera in the same step (ADR-0323, ADR-0320). Dated by what the accumulator still holds.
    /// </summary>
    public override void PostUpdate(GameTime gameTime)
    {
        if (_clock == null || _model == null)
        {
            return;
        }

        if (_steppedThisFrame)
        {
            _clock.Commit(_accumulatedSeconds);
            _steppedThisFrame = false;
        }

        RefreshPoseText();
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _modelDirector == null)
        {
            return;
        }

        var font = game.FontSystem.GetFont(14);
        _traceText.Clear();
        _traceText.Append("=== Camera follows '").Append(HeadBone).Append("', ").Append(StepsPerSecond).Append(" steps per second, step ")
            .Append(_modelDirector.PlayElapsedFrames)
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
        // The world is cleared before Clean: the director of the model stays registered and is released here; the director of
        // the world stays too, only its handler is removed.
        if (_world != null)
        {
            _world.RuntimeSystems.CutsceneDirector.Ended -= OnTrackEnded;
            _world.RuntimeSystems.CutsceneDirector.Stop();
        }

        if (_modelDirector != null)
        {
            _modelDirector.EventRaised -= OnEvent;
            _modelDirector.Ended -= OnModelEnded;
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_modelDirector);
        }

        if (_clock != null)
        {
            _world?.RuntimeSystems.ReleaseRenderInterpolationClock(_clock);
        }

        _clock = null;
        _modelDirector = null;
        _walkAsset = null;
        _trackAsset = null;
        _model = null;
        _cameraEntity = null;
        _trace.Clear();
        _poseText = string.Empty;
        _world = null;
        _game = null;
        _accumulatedSeconds = 0d;
        _steppedThisFrame = false;
        _autoPlayPending = false;
        _cameraAttached = false;
        _restartCountdown = -1;
    }

    // The walk, built in code: a looping clip and a move along a line, in one Parallel, as the model director plays them.
    private static CutsceneAsset CreateWalkAsset()
    {
        return new CutsceneAsset
        {
            Name = "CameraFollowWalk",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new ParallelCutsceneActionData
                    {
                        Actions =
                        {
                            new PlayClipCutsceneActionData { EntityName = ModelName, Clip = WalkClip, Loop = true, Wait = PlayClipWait.None },
                            new MoveByCutsceneActionData { EntityName = ModelName, Offset = new Vector3(0f, 0f, -WalkDistance), Seconds = WalkSeconds },
                        },
                    },
                    new EventCutsceneActionData { Name = "walked" },
                },
            },
        };
    }

    // The track, played by the director of the world: its keys (Content/Cameras/follow_dolly.cameratrack) are offsets from the head.
    private static CutsceneAsset CreateTrackAsset()
    {
        return new CutsceneAsset
        {
            Name = "CameraFollowTrack",
            RootAction = new PlayCameraTrackCutsceneActionData { EntityName = CameraName, FollowName = ModelName, Bone = HeadBone },
        };
    }

    private void StepOnce()
    {
        if (_modelDirector == null)
        {
            return;
        }

        if (_restartCountdown >= 0 && --_restartCountdown < 0)
        {
            PlayFromStart();
            return;
        }

        _modelDirector.Step();
    }

    private void PlayFromStart()
    {
        if (_world == null || _modelDirector == null || _walkAsset == null || _trackAsset == null)
        {
            return;
        }

        _restartCountdown = -1;
        _modelDirector.Stop();
        _world.RuntimeSystems.CutsceneDirector.Stop();
        ResetPose();
        _modelDirector.Play(_walkAsset);
        _world.RuntimeSystems.CutsceneDirector.Play(_trackAsset);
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
        var pose = _model?.CurrentModelPose;
        if (_model == null || pose == null || _cameraEntity?.RootComponent == null
            || !pose.Skeleton.TryGetJointIndex(HeadBone, out int joint))
        {
            return;
        }

        Vector3 bone = Vector3.Transform(pose.GetTransform(joint).Translation, _model.WorldMatrixWithScale);
        Vector3 camera = _cameraEntity.RootComponent.WorldMatrixWithScale.Translation;
        _poseText = $"bone {Format(bone)}  camera {Format(camera)}  offset {Format(camera - bone)}";
    }

    private static string Format(Vector3 value)
        => string.Create(CultureInfo.InvariantCulture, $"({value.X:0.00}, {value.Y:0.00}, {value.Z:0.00})");

    private void OnEvent(in CutsceneEventNotification notification)
    {
        string line = $"'{notification.Name}' at step {notification.ElapsedFrames} ({notification.ElapsedSeconds:0.000} s)";
        Logs.WriteInfo($"[CutsceneCameraFollowDemo] {line}");
        _trace.Add(line);
        while (_trace.Count > TraceLineCount)
        {
            _trace.RemoveAt(0);
        }
    }

    private void OnModelEnded(object sender, CutsceneEndedEventArgs args)
    {
        if (args.State == CutsceneRuntimeState.Completed)
        {
            // The pause before the next play is counted in steps of the same clock.
            _restartCountdown = RestartDelaySteps;
        }
        else if (args.State != CutsceneRuntimeState.Stopped)
        {
            Logs.WriteWarning($"[CutsceneCameraFollowDemo] the walk ended as {args.State}.");
        }
    }

    private void OnTrackEnded(object sender, CutsceneEndedEventArgs args)
    {
        if (args.State != CutsceneRuntimeState.Completed && args.State != CutsceneRuntimeState.Stopped)
        {
            Logs.WriteWarning($"[CutsceneCameraFollowDemo] the camera track ended as {args.State}.");
        }
    }

    // A long ground and pillars along the walk, so the camera that follows the model shows the scenery sliding past.
    private void AddScenery(GraphicsDevice graphicsDevice)
    {
        _world!.AddEntity(CreateBox(graphicsDevice, "FollowGround", new BoxPrimitive(8f, 0.08f, 22f), new Vector3(0f, -0.04f, 1f), new Color(86, 96, 118)));
        for (int index = 0; index < 8; index++)
        {
            float z = -6f + index * 2.5f;
            _world.AddEntity(CreateBox(graphicsDevice, $"FollowPillarLeft{index}", new BoxPrimitive(0.35f, 1.4f, 0.35f), new Vector3(-1.8f, 0.7f, z), new Color(180, 120, 90)));
            _world.AddEntity(CreateBox(graphicsDevice, $"FollowPillarRight{index}", new BoxPrimitive(0.35f, 1.4f, 0.35f), new Vector3(1.8f, 0.7f, z), new Color(90, 150, 180)));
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
