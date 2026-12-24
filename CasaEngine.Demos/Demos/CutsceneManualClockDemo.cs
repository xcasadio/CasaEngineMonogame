using System;
using System.Collections.Generic;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// An attack written as a cutscene asset, played by a director on a clock the game advances (ADR-0304): the director is
/// created with <see cref="WorldRuntimeSystems.CreateCutsceneDirector(int)"/> at 15 steps per second, and the demo calls
/// <see cref="CutsceneDirector.Step"/> once for each 1/15 s of game time it accumulates. The world never advances it.
/// <para/>
/// The events, the waits, the gestures and the clips end on whole steps, whatever the frame rate: the trace gives the step of
/// each event, the same at each play. The clock can be paused and advanced one step at a time.
/// <para/>
/// The three directors draw their actors on a <see cref="RenderInterpolationClock"/> (ADR-0350,
/// <see cref="CutsceneDirector.RenderInterpolationClock"/>): the demo commits it once per frame after the steps of that
/// frame, dated by the remainder of its accumulator, so the actors and their clips are drawn between their two last steps,
/// the pose drawn at step k being key k. A key turns the interpolation off and on: the trace does not change.
/// <para/>
/// The hit flashes the screen with two <c>FadeScreen</c>, which this director poses at its steps (ADR-0434): the flash lasts the
/// same steps whatever the frame rate, and one step of a paused clock moves it by one step.
/// <para/>
/// With <c>CASAENGINE_PLACEMENT_CUT_SAMPLE=1</c> the demo shows gestures of no duration followed by a clip on the same step
/// instead, some of them compensated by the clip (see CutsceneManualClockDemo.PlacementCut.cs).
/// <para/>
/// Types to look at: <see cref="CutsceneDirector"/> (<see cref="CutsceneDirector.Step"/>, <see cref="CutsceneDirector.IsManualClock"/>,
/// <see cref="CutsceneDirector.StepsPerSecond"/>) and <see cref="PlayClipCutsceneActionData"/>. Each actor idles through a director of its own that plays one idle asset, whose looping clip starts at the phase given to the play (ADR-0305, <see cref="PlayClipCutsceneActionData.StartSecondsAddParameter"/>).
/// </summary>
public sealed partial class CutsceneManualClockDemo : Demo
{
    private const int StepsPerSecond = 15;
    private const string AttackerRole = "attacker";
    private const string TargetRole = "target";
    private const string ReachParameter = "reach";
    private const string ActorRole = "actor";
    private const string PhaseParameter = "phase";
    private const float TargetIdlePhaseSeconds = 0.4f;
    private const string IdleClip = "Idle";
    private const string MovingClip = "Walk";
    private const string AttackClip = "Run";
    private const string ReactionClip = "TPose";
    private const int RestartDelaySteps = 20;
    private const int TraceLineCount = 9;
    private const int FlashDecaySteps = 5;

    private static readonly Color FlashColor = new(170, 165, 140);

    private static readonly Guid HitSoundAssetId = new("b41f0a6c-2d58-4a19-9f73-0c5e8a91d2b4");

    private readonly List<string> _trace = [];
    private readonly StringBuilder _traceText = new(512);
    private readonly Dictionary<string, Entity> _roles = [];
    private readonly Dictionary<string, float> _parameters = [];
    private readonly Dictionary<string, Entity> _idleRoles = [];
    private readonly Dictionary<string, float> _idleParameters = [];
    private CasaEngineGame? _game;
    private World? _world;
    private CutsceneDirector? _director;
    private CutsceneAsset? _asset;
    private CutsceneAsset? _idleAsset;
    private CutsceneDirector? _attackerIdleDirector;
    private CutsceneDirector? _targetIdleDirector;
    private RenderInterpolationClock? _clock;
    private Entity? _target;
    private SkinnedMeshComponent? _attackerMesh;
    private SkinnedMeshComponent? _targetMesh;
    private Entity? _attacker;
    private double _accumulatedSeconds;
    private int _restartCountdown = -1;
    private bool _paused;
    private bool _autoPlayPending;

    public override string Title => "Cutscene manual clock demo";

    public override string Description =>
        "An attack written as a cutscene asset, played by a director whose clock the game advances at 15 steps per second. " +
        "Its events, gestures and clips end on whole steps: the trace gives the step of each event, the same at every play " +
        "and whatever the frame rate. The clock can be paused and advanced one step at a time. The actors are drawn " +
        "interpolated between their steps, which a key turns off and on without changing the trace.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the play from the start", "Cutscene.Restart"),
        DemoControl.ForActions("pause or resume the clock", "Cutscene.Stop"),
        DemoControl.ForActions("while paused, advance the clock by one step", "Cutscene.Reset"),
        DemoControl.ForActions("turn the render interpolation off or on", "Ik.Toggle"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The world never advances this director: the demo calls Step once for each 1/15 s of game time.",
        "Each event is traced with its step: arrived, hit and done fall on the same steps at every play.",
        "The hit flashes the screen: two FadeScreen posed at the steps of the director, white on the step of the hit, gone 5 steps later.",
        "Paused, the actors hold their pose; one step moves them by exactly one step of the sequence.",
        "Each actor idles through its own director: one idle cutscene, its looping clip started at a phase given to the play (start_seconds_add).",
        "Interpolated, the actors move and animate smoothly between the steps; off, they move by whole steps. arrived, hit and done stay on steps 12, 23 and 35.",
    };

    public override string DocumentationPath => "docs/engine/cutscene_commandes_sequentielles_async_coroutine.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        if (InitializePlacementCut(game))
        {
            return;
        }

        var riggedModel = game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb");
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);

        _attackerMesh = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
        _attacker = new Entity { Name = "ManualClockAttacker", RootComponent = _attackerMesh };
        _targetMesh = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
        var target = new Entity { Name = "ManualClockTarget", RootComponent = _targetMesh };
        _target = target;
        _world.AddEntity(_attacker);
        _world.AddEntity(target);
        _world.AddEntity(CreateGround(game.GraphicsDevice));

        _roles[AttackerRole] = _attacker;
        _roles[TargetRole] = target;
        _parameters[ReachParameter] = 0.5f;

        // The clock the actors are drawn on: committed by the demo once per frame, after the steps of that frame.
        _clock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / StepsPerSecond);
        // Advanced by the demo with the time of its frame, before the steps that commit it, and not while paused.
        _clock.AdvancesWithWorld = false;
        _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        _director.RenderInterpolationClock = _clock;
        _director.EventRaised += OnEvent;
        _director.Ended += OnEnded;
        _asset = CreateAsset();
        _attackerIdleDirector = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        _attackerIdleDirector.RenderInterpolationClock = _clock;
        _targetIdleDirector = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        _targetIdleDirector.RenderInterpolationClock = _clock;
        _idleAsset = CreateIdleAsset();
        ResetPose();
        _autoPlayPending = true;
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = "CutsceneManualClockDemoCamera" };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        // The placement cut sample stands its actors in two rows: the camera stands back to frame them all.
        camera.SetPositionAndTarget(
            Environment.GetEnvironmentVariable(PlacementCutVariable) == "1" ? new Vector3(0f, 3.4f, 10.5f) : new Vector3(0f, 2.6f, 7f),
            new Vector3(0f, 0.9f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_placementCut)
        {
            UpdatePlacementCut(gameTime);
            return;
        }

        if (_director == null)
        {
            return;
        }

        if (_autoPlayPending && _attacker?.World != null)
        {
            _autoPlayPending = false;
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            _paused = !_paused;
            _accumulatedSeconds = 0d;
        }

        if (_clock != null && DemoInput.WasPressed(_game, "Ik.Toggle"))
        {
            _clock.IsEnabled = !_clock.IsEnabled;
        }

        if (_paused)
        {
            if (DemoInput.WasPressed(_game, "Cutscene.Reset"))
            {
                // One step while paused is drawn where it lands: the clock does not run during a pause.
                StepOnce();
                _clock?.Commit();
                _attackerMesh?.ResetInterpolation();
                _targetMesh?.ResetInterpolation();
            }

            return;
        }

        // The game's own clock: whole steps of 1/15 s, the remainder kept for the next frame.
        _accumulatedSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        _clock?.Advance(gameTime.ElapsedGameTime.TotalSeconds);
        double stepSeconds = 1d / StepsPerSecond;
        bool stepped = false;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            StepOnce();
            stepped = true;
        }

        // One commit per frame, after all its steps, dated by what the accumulator still holds (ADR-0350).
        if (stepped)
        {
            _clock?.Commit(_accumulatedSeconds);
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        if (_placementCut)
        {
            DrawPlacementCut(game);
            return;
        }

        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _director == null)
        {
            return;
        }

        var font = game.FontSystem.GetFont(14);
        _traceText.Clear();
        _traceText.Append("=== Manual clock, ").Append(StepsPerSecond).Append(" steps per second, step ")
            .Append(_director.PlayElapsedFrames).Append(_paused ? " (paused)" : string.Empty)
            .Append(_clock is { IsEnabled: true } ? ", interpolated ===" : ", by steps ===").AppendLine();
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
        CleanPlacementCut();
        // A fade leaves the overlay active on its target: clearing it is left to the game.
        _game?.ScreenEffectComponent.Service.Clear();
        if (_director != null)
        {
            _director.EventRaised -= OnEvent;
            _director.Ended -= OnEnded;
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_director);
        }

        if (_attackerIdleDirector != null)
        {
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_attackerIdleDirector);
        }

        if (_targetIdleDirector != null)
        {
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_targetIdleDirector);
        }

        if (_clock != null)
        {
            _world?.RuntimeSystems.ReleaseRenderInterpolationClock(_clock);
        }

        _clock = null;
        _director = null;
        _attackerIdleDirector = null;
        _targetIdleDirector = null;
        _asset = null;
        _idleAsset = null;
        _idleRoles.Clear();
        _idleParameters.Clear();
        _target = null;
        _trace.Clear();
        _roles.Clear();
        _parameters.Clear();
        _world = null;
        _game = null;
        _attacker = null;
        _attackerMesh = null;
        _targetMesh = null;
        _paused = false;
        _autoPlayPending = false;
        _restartCountdown = -1;
        _accumulatedSeconds = 0d;
    }

    // The asset is the attack of CutsceneGesturesDemo, built in code: every action of it may play on a game-driven clock.
    private static CutsceneAsset CreateAsset()
    {
        string attacker = CutsceneRoles.ToReference(AttackerRole);
        string target = CutsceneRoles.ToReference(TargetRole);
        var asset = new CutsceneAsset
        {
            Name = "ManualClockDemo",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new FaceEntityCutsceneActionData { EntityName = attacker, TowardName = target, Seconds = 0.2f },
                    new ParallelCutsceneActionData
                    {
                        Actions =
                        {
                            new MoveRelativeCutsceneActionData
                            {
                                EntityName = attacker,
                                TowardName = target,
                                StopDistance = 1f,
                                StopDistanceAddParameter = ReachParameter,
                                Seconds = 0.6f,
                            },
                            new PlayClipCutsceneActionData { EntityName = attacker, Clip = MovingClip, Loop = true, Wait = PlayClipWait.None },
                        },
                    },
                    new EventCutsceneActionData { Name = "arrived" },
                    new PlayClipCutsceneActionData { EntityName = attacker, Clip = AttackClip, Wait = PlayClipWait.End },
                    new EventCutsceneActionData { Name = "hit" },
                    new PlaySoundCutsceneActionData { SoundAssetId = HitSoundAssetId, EntityName = target },
                    new ParallelCutsceneActionData
                    {
                        Actions =
                        {
                            new SequenceCutsceneActionData
                            {
                                Actions =
                                {
                                    new MoveByCutsceneActionData { EntityName = attacker, Offset = new Vector3(0f, 0f, 0.8f), Seconds = 0.4f },
                                    new RestoreTransformCutsceneActionData { EntityName = attacker, Position = true, Rotation = true, Seconds = 0.4f },
                                },
                            },
                            // A flash in two fades: white on the step of the hit, then back to black, which adds nothing.
                            new SequenceCutsceneActionData
                            {
                                Actions =
                                {
                                    CreateFlashFade(Color.Black, FlashColor, 1),
                                    CreateFlashFade(FlashColor, Color.Black, FlashDecaySteps),
                                },
                            },
                        },
                    },
                    new EventCutsceneActionData { Name = "done" },
                },
            },
        };
        asset.Roles.Add(AttackerRole);
        asset.Roles.Add(TargetRole);
        return asset;
    }

    // A fade that lasts whole steps of the director (ADR-0434): step k poses k / steps of the way, the last one the target.
    private static FadeScreenCutsceneActionData CreateFlashFade(Color from, Color to, int steps)
        => new() { From = from, To = to, DurationSeconds = steps / (float)StepsPerSecond, BlendMode = SpriteBlendMode.Additive };

    // The idle loop of one actor (ADR-0305): a looping clip that starts at the phase the play gives, posed at each step while
    // the play waits. Another caller that takes the mesh, like the attack's clips, ends the posing.
    private static CutsceneAsset CreateIdleAsset()
    {
        var asset = new CutsceneAsset
        {
            Name = "ManualClockIdle",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlayClipCutsceneActionData
                    {
                        EntityName = CutsceneRoles.ToReference(ActorRole),
                        Clip = IdleClip,
                        Loop = true,
                        Wait = PlayClipWait.None,
                        StartSecondsAddParameter = PhaseParameter,
                    },
                    // Holds the play while the clip loops: no one sends this signal (ADR-0341, ADR-0344).
                    new WaitSignalCutsceneActionData { Name = "idle.never" },
                },
            },
        };
        asset.Roles.Add(ActorRole);
        return asset;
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

        _attackerIdleDirector?.Step();
        _targetIdleDirector?.Step();
        _director.Step();
    }

    private void PlayIdle(CutsceneDirector? director, Entity? actor, float phaseSeconds)
    {
        if (director == null || actor == null || _idleAsset == null)
        {
            return;
        }

        director.Stop();
        _idleRoles[ActorRole] = actor;
        _idleParameters[PhaseParameter] = phaseSeconds;
        director.Play(_idleAsset, _idleRoles, _idleParameters);
    }

    private void PlayFromStart()
    {
        if (_director == null || _asset == null)
        {
            return;
        }

        _restartCountdown = -1;
        _director.Stop();
        ResetPose();
        _director.Play(_asset, _roles, _parameters);
    }

    private void ResetPose()
    {
        if (_attackerMesh == null || _targetMesh == null)
        {
            return;
        }

        _attackerMesh.LocalPosition = new Vector3(-2f, 0f, 0f);
        _attackerMesh.LocalOrientation = Quaternion.Identity;
        _targetMesh.LocalPosition = new Vector3(1.6f, 0f, 0f);
        _targetMesh.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        _attackerMesh.AnimationPlaybackSpeed = 1f;

        // A new play puts the actors back: a jump, not a movement to draw.
        _attackerMesh.ResetInterpolation();
        _targetMesh.ResetInterpolation();

        // The same idle clip on both actors, shifted by a phase given to each play, so that they do not move together.
        PlayIdle(_attackerIdleDirector, _attacker, 0f);
        PlayIdle(_targetIdleDirector, _target, TargetIdlePhaseSeconds);
    }

    private void OnEvent(in CutsceneEventNotification notification)
    {
        string line = $"'{notification.Name}' at step {notification.ElapsedFrames} ({notification.ElapsedSeconds:0.000} s)";
        Logs.WriteInfo($"[CutsceneManualClockDemo] {line}");
        _trace.Add(line);
        while (_trace.Count > TraceLineCount)
        {
            _trace.RemoveAt(0);
        }

        if (string.Equals(notification.Name, "hit", StringComparison.Ordinal))
        {
            _targetMesh?.PlayAnimation(ReactionClip, false);
        }
    }

    private void OnEnded(object? sender, CutsceneEndedEventArgs args)
    {
        if (args.State == CutsceneRuntimeState.Completed)
        {
            // The pause before the next play is counted in steps of the same clock.
            _restartCountdown = RestartDelaySteps;
        }
        else if (args.State != CutsceneRuntimeState.Stopped)
        {
            Logs.WriteWarning($"[CutsceneManualClockDemo] the play ended as {args.State}.");
        }
    }

    private static Entity CreateGround(GraphicsDevice graphicsDevice)
    {
        var entity = new Entity { Name = "ManualClockGround" };
        var ground = new StaticModelComponent();
        ground.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(10f, 0.08f, 6f));
        ground.StaticModel.Meshes[0].Initialize(graphicsDevice);
        ground.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(86, 96, 118) };
        ground.Position = new Vector3(0f, -0.04f, 0f);
        entity.RootComponent = ground;
        return entity;
    }
}
