using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Animations;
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
/// Virtual camera shots played by a director on a game-driven clock (ADR-0355). One cutscene, built in code, frames two
/// skinned characters with <c>CameraShot</c> actions: a cut on the first character, an ease to the second, a shot that follows
/// a bone that moves (the hand of the running character), a damped return to a rest pose whose gap to the rest eye is
/// halved at every step, then an orbit (ADR-0387): the focus slides from the rest focus to the moving hand while the eye, anchored
/// on the focus, turns half a turn around it at a height of the world, and stops where it is when the orbit ends.
/// <para/>
/// The cutscene runs on a clock the demo advances at 5 steps per second. The director poses the camera at each of its steps,
/// after the coroutines of that step; the characters and the camera are drawn interpolated between their steps (ADR-0350), the
/// demo attaches the camera to the same <see cref="RenderInterpolationClock"/> and commits it right after its steps.
/// <para/>
/// Types to look at: <see cref="CameraShotCutsceneActionData"/>, <see cref="CameraShotPointData"/> (the anchor: a fixed
/// position, an entity or a bone, an offset, <see cref="CameraShotPointData.Follow"/>, <see cref="CameraShotPointData.RelativeTo"/>,
/// <see cref="CameraShotPointData.AnchorHeight"/>), <see cref="CameraShotOrbitData"/>, <see cref="CameraShotTransitionData"/>
/// (<see cref="CameraShotCurve"/>), <see cref="CutsceneDirector"/>.
/// </summary>
public sealed class CutsceneCameraShotDemo : Demo
{
    private const int StepsPerSecond = 5;
    private const string FirstName = "ShotFirst";
    private const string SecondName = "ShotSecond";
    private const string CameraName = "ShotCamera";
    private const string HeadBone = "mixamorig:Head";
    private const string HandBone = "mixamorig:RightHand";
    private const int RestartDelaySteps = 20;
    private const int TraceLineCount = 6;

    private static readonly Vector3 FirstPosition = new(-1.5f, 0f, 0f);
    private static readonly Vector3 SecondPosition = new(1.5f, 0f, 0f);
    private static readonly Vector3 RestEye = new(0f, 2f, 7f);
    private static readonly Vector3 RestFocus = new(0f, 1f, 0f);

    private readonly List<string> _trace = [];
    private readonly StringBuilder _traceText = new(512);
    private CasaEngineGame _game;
    private World _world;
    private RenderInterpolationClock _clock;
    private CutsceneDirector _director;
    private CutsceneAsset _asset;
    private SkinnedMeshComponent _first;
    private SkinnedMeshComponent _second;
    private Entity _cameraEntity;
    private double _accumulatedSeconds;
    private bool _autoPlayPending;
    private bool _cameraAttached;
    private bool _sampleClipAnchorPoses = true;
    private bool _hasPlayed;
    private int _restartCountdown = -1;
    private string _poseText = string.Empty;

    public override string Title => "Cutscene camera shot demo";

    public override string Description =>
        "Two skinned characters framed by CameraShot actions on a clock the demo advances at 5 steps per second: a cut on the " +
        "first one, an ease to the second, a shot that follows the moving hand of the second one, a damped return to a rest " +
        "pose whose gap is halved at every step, then an orbit of the eye around a focus that slides to the moving hand.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart and switch anchor sampling on or off", "Cutscene.Restart"),
        DemoControl.ForActions("stop the play where it is", "Cutscene.Stop"),
        DemoControl.ForActions("turn the render interpolation off or on", "Ik.Toggle"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The first shot is a cut: the eye and the focus take their value at once, on the first character.",
        "The second shot eases (slow at the start and at the end) the eye and the focus to the second character in two seconds.",
        "The third shot follows the right hand of the second character, which moves with its running clip; the eye reads its anchor once.",
        "The fourth shot goes back to a fixed rest pose with a damped transition: the gap to the rest eye is halved at every step.",
        "The fifth shot slides the focus to the moving hand in two seconds while the eye, relative to the focus, turns half a turn around it.",
        "Its orbit has a height of the world (the eye does not rise and fall with the hand), a radius that shrinks and a height that rises.",
        "When the orbit ends the eye stops where it is (hold at end) while the focus keeps following the hand; then the rest pose again.",
        "The shots are live: between two shots the camera keeps following the anchors of the last one.",
        "Each play alternates step-sampled anchors and the default current pose; the overlay names the active mode.",
    };

    public override string DocumentationPath => "docs/engine/cutscene_commandes_sequentielles_async_coroutine.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;

        _first = AddCharacter(game, FirstName, FirstPosition);
        _second = AddCharacter(game, SecondName, SecondPosition);
        AddScenery(game.GraphicsDevice);

        // The clock the characters and the camera are drawn on: advanced and committed by the demo, never by the world.
        _clock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / StepsPerSecond);
        _clock.AdvancesWithWorld = false;
        _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, _sampleClipAnchorPoses);
        _director.RenderInterpolationClock = _clock;
        _director.EventRaised += OnEvent;
        _director.Ended += OnEnded;

        _asset = CreateAsset();
        _autoPlayPending = true;
    }

    // Created after Initialize, so the camera entity comes after the characters in the world. A camera shot needs a camera without
    // a parent that carries a perspective camera component (ADR-0355 P9).
    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = CameraName };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        _cameraEntity = entity;
        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        camera.SetPositionAndTarget(RestEye, RestFocus);
    }

    public override void Update(GameTime gameTime)
    {
        if (_director == null || _clock == null)
        {
            return;
        }

        if (_autoPlayPending && _first?.Owner?.World != null && _second?.Owner?.World != null && _cameraEntity?.World != null)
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

        // The game's own clock: whole steps, the remainder kept for the next frame.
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

        // One commit per frame, after its steps; the director has already posed the camera in each step.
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
        _traceText.Append("=== Camera shots, ").Append(StepsPerSecond).Append(" steps per second, step ")
            .Append(_director.PlayElapsedFrames)
            .Append(_clock is { IsEnabled: true } ? ", interpolated ===" : ", by steps ===").AppendLine();
        _traceText.Append("clip anchor sampling: ").AppendLine(_sampleClipAnchorPoses ? "ON" : "OFF (default)");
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
        _first = null;
        _second = null;
        _cameraEntity = null;
        _trace.Clear();
        _poseText = string.Empty;
        _world = null;
        _game = null;
        _accumulatedSeconds = 0d;
        _autoPlayPending = false;
        _cameraAttached = false;
        _sampleClipAnchorPoses = true;
        _hasPlayed = false;
        _restartCountdown = -1;
    }

    // The whole cutscene, built in code. The characters branch plays the clips; the camera branch is a sequence of shots, each
    // followed by a wait that lets the eye see it and by an event that names it in the trace.
    private static CutsceneAsset CreateAsset()
    {
        return new CutsceneAsset
        {
            Name = "CameraShots",
            RootAction = new ParallelCutsceneActionData
            {
                Actions =
                {
                    new SequenceCutsceneActionData
                    {
                        Actions =
                        {
                            new PlayClipCutsceneActionData { EntityName = FirstName, Clip = "Idle", Loop = true, Wait = PlayClipWait.None },
                            new PlayClipCutsceneActionData { EntityName = SecondName, Clip = "Run", Loop = true, Wait = PlayClipWait.None },
                        },
                    },
                    new SequenceCutsceneActionData
                    {
                        Actions =
                        {
                            // 1. A cut on the first character: both points take their value at once.
                            new EventCutsceneActionData { Name = "shot 1: cut on the first character" },
                            new CameraShotCutsceneActionData
                            {
                                EntityName = CameraName,
                                Eye = Anchor(FirstName, null, new Vector3(0.8f, 1.5f, 3.2f), follow: false, CameraShotCurve.Cut, 0f),
                                Focus = Anchor(FirstName, HeadBone, Vector3.Zero, follow: true, CameraShotCurve.Cut, 0f),
                            },
                            new AtCutsceneActionData
                            {
                                Seconds = 1.5f,
                                Actions =
                                {
                                    // 2. An ease to the second character in two seconds; the action waits for the end of the transition.
                                    new EventCutsceneActionData { Name = "shot 2: ease to the second character" },
                                    new CameraShotCutsceneActionData
                                    {
                                        EntityName = CameraName,
                                        Eye = Anchor(SecondName, null, new Vector3(-0.8f, 1.5f, 3.2f), follow: false, CameraShotCurve.Ease, 2f),
                                        Focus = Anchor(SecondName, HeadBone, Vector3.Zero, follow: true, CameraShotCurve.Ease, 2f),
                                    },
                                },
                            },
                            new AtCutsceneActionData
                            {
                                Seconds = 1f,
                                Actions =
                                {
                                    // 3. The focus follows the hand that swings with the run; the eye moves in a line and reads its anchor once.
                                    new EventCutsceneActionData { Name = "shot 3: follows the right hand" },
                                    new CameraShotCutsceneActionData
                                    {
                                        EntityName = CameraName,
                                        Eye = Anchor(SecondName, null, new Vector3(1.6f, 1.2f, 2.2f), follow: false, CameraShotCurve.Linear, 1f),
                                        Focus = Anchor(SecondName, HandBone, Vector3.Zero, follow: true, CameraShotCurve.Cut, 0f),
                                    },
                                },
                            },
                            new AtCutsceneActionData
                            {
                                Seconds = 3f,
                                Actions =
                                {
                                    // 4. A damped return to the rest pose: the half-life is one step, so the gap halves at every step.
                                    new EventCutsceneActionData { Name = "shot 4: damped return to the rest pose" },
                                    new CameraShotCutsceneActionData
                                    {
                                        EntityName = CameraName,
                                        Eye = FixedPoint(RestEye, 1f / StepsPerSecond),
                                        Focus = FixedPoint(RestFocus, 1f / StepsPerSecond),
                                    },
                                    new EventCutsceneActionData { Name = "at rest" },
                                },
                            },
                            new AtCutsceneActionData
                            {
                                Seconds = 1f,
                                Actions =
                                {
                                    // 5. An orbit around a moving focus (ADR-0387): the focus slides from the rest focus to the hand in two
                                    // seconds; the eye, anchored on the focus without its height, starts on the rest eye (0 degrees, the +Z
                                    // side, 7 m away, 2 m high) and turns 180 degrees in two seconds, the radius shrinking to 3 m and the
                                    // height rising to 3.5 m. It stops where it is when the orbit ends; the action waits for that end.
                                    new EventCutsceneActionData { Name = "shot 5: orbit around the sliding focus" },
                                    new CameraShotCutsceneActionData
                                    {
                                        EntityName = CameraName,
                                        Eye = OrbitAroundFocus(),
                                        Focus = Anchor(SecondName, HandBone, Vector3.Zero, follow: true, CameraShotCurve.Linear, 2f),
                                    },
                                    new EventCutsceneActionData { Name = "orbit ended: the eye holds" },
                                },
                            },
                            new AtCutsceneActionData
                            {
                                Seconds = 1f,
                                Actions =
                                {
                                    // Then the same damped return to the rest pose as shot 4.
                                    new EventCutsceneActionData { Name = "back to the rest pose" },
                                    new CameraShotCutsceneActionData
                                    {
                                        EntityName = CameraName,
                                        Eye = FixedPoint(RestEye, 1f / StepsPerSecond),
                                        Focus = FixedPoint(RestFocus, 1f / StepsPerSecond),
                                    },
                                    new EventCutsceneActionData { Name = "at rest" },
                                },
                            },
                            new WaitCutsceneActionData { Seconds = 1f },
                        },
                    },
                },
            },
        };
    }

    // A point anchored on an entity (or one of its bones) with an offset in world axes.
    private static CameraShotPointData Anchor(string entity, string bone, Vector3 offset, bool follow, CameraShotCurve curve, float seconds)
    {
        var point = new CameraShotPointData { Target = entity, Bone = bone, Offset = offset, Follow = follow };
        point.Transition.Curve = curve;
        point.Transition.Seconds = seconds;
        return point;
    }

    // An eye relative to the focus, at a height of the world, on an orbit that holds at its end (ADR-0387).
    private static CameraShotPointData OrbitAroundFocus()
    {
        var point = new CameraShotPointData { RelativeTo = CameraShotRelativePoint.Focus, AnchorHeight = false };
        CameraShotOrbitData orbit = point.Orbit;
        orbit.Degrees = 0f;
        orbit.Radius = RestEye.Z;
        orbit.Height = RestEye.Y;
        orbit.DegreesPerSecond = 90f;
        orbit.RadiusPerSecond = -2f;
        orbit.HeightPerSecond = 0.75f;
        orbit.Seconds = 2f;
        orbit.HoldAtEnd = true;
        return point;
    }

    // A fixed position reached by a damped transition.
    private static CameraShotPointData FixedPoint(Vector3 position, float halfLifeSeconds)
    {
        var point = new CameraShotPointData { Position = position };
        point.Transition.Curve = CameraShotCurve.Damp;
        point.Transition.HalfLifeSeconds = halfLifeSeconds;
        return point;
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
        if (_hasPlayed)
        {
            _director.EventRaised -= OnEvent;
            _director.Ended -= OnEnded;
            _world.RuntimeSystems.ReleaseCutsceneDirector(_director);
            _sampleClipAnchorPoses = !_sampleClipAnchorPoses;
            _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, _sampleClipAnchorPoses);
            _director.RenderInterpolationClock = _clock;
            _director.EventRaised += OnEvent;
            _director.Ended += OnEnded;
        }

        _hasPlayed = true;
        ResetPose();
        _director.Play(_asset);
    }

    private void ResetPose()
    {
        if (_cameraAttached && _cameraEntity?.RootComponent != null)
        {
            // A new play starts from the live camera: the rest pose, put back at once (a jump, not a movement to draw).
            if (_cameraEntity.RootComponent is PerspectiveCameraComponent camera)
            {
                camera.SetPositionAndTarget(RestEye, RestFocus);
            }

            _cameraEntity.RootComponent.ResetInterpolation();
        }
    }

    private void RefreshPoseText()
    {
        if (_cameraEntity?.RootComponent == null)
        {
            return;
        }

        Vector3 camera = _cameraEntity.RootComponent.WorldMatrixWithScale.Translation;
        float gap = Vector3.Distance(camera, RestEye);
        _poseText = $"camera {Format(camera)}  gap to the rest eye {gap.ToString("0.000", CultureInfo.InvariantCulture)}";
        SkeletonPoseModel pose = _second?.CurrentModelPose;
        if (pose != null && pose.Skeleton.TryGetJointIndex(HandBone, out int joint)
            && _cameraEntity.RootComponent is PerspectiveCameraComponent cameraComponent
            && cameraComponent.KeptTarget is Vector3 target)
        {
            Vector3 hand = Vector3.Transform(pose.GetTransform(joint).Translation, _second.WorldMatrixWithScale);
            _poseText += $"\nfocus {Format(target)}  current hand {Format(hand)}";
        }
    }

    private static string Format(Vector3 value)
        => string.Create(CultureInfo.InvariantCulture, $"({value.X:0.00}, {value.Y:0.00}, {value.Z:0.00})");

    private void OnEvent(in CutsceneEventNotification notification)
    {
        string line = $"'{notification.Name}' at step {notification.ElapsedFrames} ({notification.ElapsedSeconds:0.000} s)";
        Logs.WriteInfo($"[CutsceneCameraShotDemo] {line}");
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
            Logs.WriteWarning($"[CutsceneCameraShotDemo] the cutscene ended as {args.State}.");
        }
    }

    private SkinnedMeshComponent AddCharacter(CasaEngineGame game, string name, Vector3 position)
    {
        var riggedModel = game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb");
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);

        var model = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
        model.LocalPosition = position;
        _world!.AddEntity(new Entity { Name = name, RootComponent = model });
        return model;
    }

    // A ground and a few pillars so the camera shows the scenery behind the characters.
    private void AddScenery(GraphicsDevice graphicsDevice)
    {
        _world!.AddEntity(CreateBox(graphicsDevice, "ShotGround", new BoxPrimitive(22f, 0.08f, 16f), new Vector3(0f, -0.04f, 0f), new Color(86, 96, 118)));
        for (int index = 0; index < 5; index++)
        {
            float x = -4f + index * 2f;
            _world.AddEntity(CreateBox(graphicsDevice, $"ShotPillarBack{index}", new BoxPrimitive(0.35f, 1.8f, 0.35f), new Vector3(x, 0.9f, -3f), index % 2 == 0 ? new Color(180, 120, 90) : new Color(90, 150, 180)));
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
