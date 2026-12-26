using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Camera shakes (ADR-0417) on top of a camera shot that follows a walking character: an impact that dies out, a tremor that a cut
/// of the camera does not interrupt, and a regular swing. The director steps 30 times per second and is drawn on a render clock.
/// The overlay shows that the position of the camera never holds the shake.
/// <para/>
/// A key starts a shake from the game, on the time of the world, which adds up with those of the cutscene.
/// <c>CASAENGINE_CAMERA_SHAKE_DEMO_TIME</c> (seconds) freezes the cutscene at that time, for a capture.
/// </summary>
public sealed class CameraShakeDemo : Demo
{
    private const int StepsPerSecond = 30;
    private const double RestartDelaySeconds = 1d;
    private const string WalkerName = "Walker";
    private const string CameraName = "ShakenCamera";
    private const string TimeVariable = "CASAENGINE_CAMERA_SHAKE_DEMO_TIME";
    private static readonly Vector3 WalkerStart = new(-4.5f, 0f, 0f);

    private static readonly CameraShakeSettings GameShake = new()
    {
        Seconds = 0.6f,
        PositionAmplitude = new Vector3(0.2f, 0.2f, 0f),
        RotationAmplitudeDegrees = new Vector3(0f, 0f, 2f),
        Frequency = 13f,
        Seed = 5,
        HalfLifeSeconds = 0.15f,
        FadeOutSeconds = 0.1f,
    };

    private readonly StringBuilder _hudText = new(256);
    private CasaEngineGame _game;
    private World _world;
    private CutsceneAsset _asset;
    private CutsceneDirector _director;
    private RenderInterpolationClock _clock;
    private Entity _walker;
    private Entity _cameraEntity;
    private double _accumulatedSeconds;
    private double _restartSeconds = -1d;
    private double? _frozenSeconds;
    private bool _autoPlayPending;
    private string _shakeName = string.Empty;

    public override string Title => "Camera shake";

    public override string Description =>
        "Three camera shakes of a cutscene on top of a shot that follows a character: an impact, a tremor and a regular swing.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the cutscene", "Cutscene.Restart"),
        DemoControl.ForActions("start one more shake from the game", "Ik.Toggle"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The impact is a noise that loses half of its strength every 0.15 s.",
        "The tremor grows, lasts, then fades; the cut of the camera in the middle does not interrupt it.",
        "The swing is a regular vertical oscillation.",
        "The camera keeps following the character: its position never holds the shake, and the picture is exactly still between two shakes.",
        "Shakes add up: start one from the game at any time.",
    };

    public override string DocumentationPath => "docs/engine/cameras-and-views.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        _frozenSeconds = ReadFrozenSeconds();

        var checks = game.AssetContentManager.LoadFromFile<Texture2D>("checkboard.png");
        AddBox(game, "Ground", new Vector3(24f, 0.1f, 12f), new Vector3(0f, -0.05f, 0f), checks);
        for (int index = 0; index < 5; index++)
        {
            AddBox(game, $"Pillar{index}", new Vector3(0.5f, 3f, 0.5f), new Vector3(-6f + (index * 3f), 1.5f, -2.5f), checks);
        }

        // The model faces -Z: it is turned to walk to the right.
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb"));
        _walker = new Entity
        {
            Name = WalkerName,
            RootComponent = new SkinnedMeshComponent
            {
                SkinnedMesh = skinnedMesh,
                Position = WalkerStart,
                Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, -MathHelper.PiOver2),
            },
        };
        _world.AddEntity(_walker);

        _clock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / StepsPerSecond);
        _clock.AdvancesWithWorld = false;
        _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        _director.RenderInterpolationClock = _clock;
        _director.EventRaised += OnEvent;
        _asset = CreateAsset();
        _autoPlayPending = true;
    }

    // A shot poses a camera without a parent (ADR-0355 P9), so the demo has its own.
    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var camera = new PerspectiveCameraComponent();
        _cameraEntity = new Entity { Name = CameraName, RootComponent = camera };
        _cameraEntity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(_cameraEntity);
        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        camera.SetPositionAndTarget(WalkerStart + new Vector3(1f, 2f, 6f), WalkerStart + Vector3.Up);
    }

    public override void Update(GameTime gameTime)
    {
        if (_director == null)
        {
            return;
        }

        if (_autoPlayPending && _walker.World != null && _cameraEntity?.World != null)
        {
            _autoPlayPending = false;
            _cameraEntity.RootComponent!.AttachRenderInterpolation(_clock);
            PlayFromStart();
            if (_frozenSeconds is double frozen)
            {
                Step((long)Math.Round(frozen * StepsPerSecond) + 1);
                _clock.Advance(1d / StepsPerSecond);
            }
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Ik.Toggle") && _cameraEntity?.World != null)
        {
            _world.RuntimeSystems.CameraShakes.Start((PerspectiveCameraComponent)_cameraEntity.RootComponent, in GameShake);
        }

        if (_frozenSeconds.HasValue)
        {
            return;
        }

        double elapsed = gameTime.ElapsedGameTime.TotalSeconds;
        _clock.Advance(elapsed);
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
        long steps = (long)(_accumulatedSeconds * StepsPerSecond);
        _accumulatedSeconds -= steps / (double)StepsPerSecond;
        Step(steps);
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        SpriteBatch spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _cameraEntity?.RootComponent is not PerspectiveCameraComponent camera)
        {
            return;
        }

        _hudText.Clear();
        _hudText.Append("cutscene time ").Append(_director.PlayElapsedSeconds.ToString("0.000", CultureInfo.InvariantCulture)).Append(" s")
            .AppendLine(_frozenSeconds.HasValue ? " (frozen)" : string.Empty);
        _hudText.AppendLine(_shakeName);
        _hudText.Append("camera position ").AppendLine(Format(camera.Position));
        _hudText.Append("eye of the view ").AppendLine(Format(RenderFrameFactory.From(camera).CameraPosition));
        _hudText.Append("shakes on the cameras ").Append(_world.RuntimeSystems.CameraShakes.Count);

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudText.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean: the director and the clock stay registered and are released here.
        if (_director != null)
        {
            _director.EventRaised -= OnEvent;
            _director.Stop();
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_director);
        }

        if (_clock != null)
        {
            _world?.RuntimeSystems.ReleaseRenderInterpolationClock(_clock);
        }

        _director = null;
        _clock = null;
        _asset = null;
        _walker = null;
        _cameraEntity = null;
        _world = null;
        _game = null;
        _accumulatedSeconds = 0d;
        _restartSeconds = -1d;
        _frozenSeconds = null;
        _autoPlayPending = false;
        _shakeName = string.Empty;
    }

    private static CutsceneAsset CreateAsset()
    {
        var walk = new SequenceCutsceneActionData();
        walk.Actions.Add(new PlayClipCutsceneActionData { EntityName = WalkerName, Clip = "Walk", Loop = true, Wait = PlayClipWait.None });
        // In the frame of the walker, which faces -Z: straight ahead.
        walk.Actions.Add(new MoveByCutsceneActionData { EntityName = WalkerName, Offset = new Vector3(0f, 0f, -9f), Seconds = 8f });

        var camera = new SequenceCutsceneActionData();
        camera.Actions.AddRange(
        [
            Follow(new Vector3(1f, 2f, 6f)),
            Event("no shake"),
            new AtCutsceneActionData
            {
                Seconds = 1f,
                Actions =
                {
                    Event("impact: a damped noise"),
                    new CameraShakeCutsceneActionData
                    {
                        EntityName = CameraName,
                        Seconds = 0.9f,
                        PositionAmplitude = new Vector3(0.2f, 0.45f, 0f),
                        RotationAmplitudeDegrees = new Vector3(0f, 0f, 3f),
                        Frequency = 12f,
                        Seed = 1,
                        HalfLifeSeconds = 0.15f,
                        FadeOutSeconds = 0.2f,
                    },
                    Event("no shake"),
                },
            },
            new AtCutsceneActionData
            {
                Seconds = 0.6f,
                Actions =
                {
                    // It lasts three seconds and the sequence goes on at once: the cut comes in its middle.
                    Event("tremor: a noise that fades in and out"),
                    new CameraShakeCutsceneActionData
                    {
                        EntityName = CameraName,
                        Seconds = 3f,
                        PositionAmplitude = new Vector3(0.12f, 0.12f, 0f),
                        RotationAmplitudeDegrees = new Vector3(0.6f, 0f, 1.2f),
                        Frequency = 8f,
                        Seed = 2,
                        FadeInSeconds = 0.8f,
                        FadeOutSeconds = 1f,
                        Wait = false,
                    },
                },
            },
            new AtCutsceneActionData
            {
                Seconds = 1.5f,
                Actions =
                {
                    Follow(new Vector3(-3f, 1.2f, 4f)),
                },
            },
            new AtCutsceneActionData
            {
                Seconds = 1.5f,
                Actions =
                {
                    Event("no shake"),
                },
            },
            new AtCutsceneActionData
            {
                Seconds = 0.5f,
                Actions =
                {
                    Event("swing: a regular vertical oscillation"),
                    new CameraShakeCutsceneActionData
                    {
                        EntityName = CameraName,
                        Seconds = 1.5f,
                        PositionAmplitude = new Vector3(0f, 0.3f, 0f),
                        Frequency = 2f,
                        Waveform = CameraShakeWaveform.Sine,
                        FadeOutSeconds = 0.5f,
                    },
                    Event("no shake"),
                },
            },
        ]);

        var root = new ParallelCutsceneActionData();
        root.Actions.Add(walk);
        root.Actions.Add(camera);
        return new CutsceneAsset { Name = "CameraShake", RootAction = root };
    }

    // A cut to a framing that follows the character, from an offset in the axes of the world.
    private static CameraShotCutsceneActionData Follow(Vector3 offset) => new()
    {
        EntityName = CameraName,
        Eye = new CameraShotPointData { Target = WalkerName, Offset = offset },
        Focus = new CameraShotPointData { Target = WalkerName, Offset = Vector3.Up },
    };

    private static EventCutsceneActionData Event(string name) => new() { Name = name };

    private void OnEvent(in CutsceneEventNotification notification) => _shakeName = notification.Name;

    private static void AddBox(CasaEngineGame game, string name, Vector3 size, Vector3 position, Texture2D texture)
    {
        var box = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z)), Position = position };
        box.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        box.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { BasColor = texture };
        game.GameManager.CurrentWorld.AddEntity(new Entity { Name = name, RootComponent = box });
    }

    private void PlayFromStart()
    {
        _restartSeconds = -1d;
        _accumulatedSeconds = 0d;
        _director.Stop();
        _walker.RootComponent!.LocalPosition = WalkerStart;
        _walker.RootComponent.ResetInterpolation();
        _director.Play(_asset);
    }

    private void Step(long steps)
    {
        for (long step = 0; step < steps && _director.IsPlaying; step++)
        {
            _director.Step();
            _clock.Commit((steps - 1 - step) / (double)StepsPerSecond);
            if (!_director.IsPlaying)
            {
                _restartSeconds = RestartDelaySeconds;
            }
        }
    }

    private static string Format(Vector3 value)
        => string.Create(CultureInfo.InvariantCulture, $"({value.X:0.00}, {value.Y:0.00}, {value.Z:0.00})");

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

        Logs.WriteWarning($"[CameraShakeDemo] {TimeVariable} '{text}' is not a number of seconds; the cutscene runs.");
        return null;
    }
}
