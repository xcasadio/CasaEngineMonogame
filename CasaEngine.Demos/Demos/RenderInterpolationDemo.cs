using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A logic at 15 steps per second drawn at the rate of the screen (ADR-0350): the demo moves a cube and its camera once for
/// each 1/15 s of game time it accumulates, and commits each step on a <see cref="RenderInterpolationClock"/> created with
/// <see cref="WorldRuntimeSystems.CreateRenderInterpolationClock(double)"/>. The cube and the camera are attached to the clock
/// with <see cref="SceneComponent.AttachRenderInterpolation"/>, so they are drawn between their two last steps.
/// <para/>
/// The demo advances the clock itself, before the steps of the frame, and dates each step by the time left in its
/// accumulator (<see cref="RenderInterpolationClock.Commit(double)"/>): the drawing is one step late, and smooth whatever the
/// screen rate.
/// <para/>
/// The display rate changes while it runs (ADR-0349): a fixed step at 60 then 120 per second, then a variable step with
/// vertical sync, without it, and without it capped at 75 frames per second, each applied at once by
/// <see cref="CasaEngineGame.ApplyDisplaySettings"/> with a <see cref="DisplayRateSettings"/>; the settings the demo found
/// are put back when it ends.
/// <para/>
/// A skinned character stands inside the path of the cube, on the same clock: it turns on itself and its clip "Poses" is
/// advanced by one step at each step of the logic (<see cref="SkinnedMeshComponent.AdvanceAnimation"/>). Its right hand holds
/// a bar through a <see cref="BoneAttachmentComponent"/>: inside the render scope the attachment reads the drawn bone
/// (ADR-0413), so the bar stays in the drawn hand at every <see cref="RenderInterpolationClock.Alpha"/>.
/// <para/>
/// Types to look at: <see cref="RenderInterpolationClock"/> (<see cref="RenderInterpolationClock.Alpha"/>,
/// <see cref="RenderInterpolationClock.IsEnabled"/>), <see cref="SceneComponent.ResetInterpolation"/> and
/// <see cref="DisplayRateSettings"/>.
/// </summary>
public sealed class RenderInterpolationDemo : Demo
{
    private const int StepsPerSecond = 15;
    private const float PathRadius = 5.5f;
    private const float PathTurnsPerSecond = 0.25f;
    private const float SpinDegreesPerSecond = 90f;
    private const float CameraSwayTurnsPerSecond = 0.05f;
    private const float CameraSwayWidth = 2f;
    private const string CharacterModelFileName = "SkinnedMesh\\flipbook_character.model";
    private const string CharacterClip = "Poses";
    private const string HandBone = "HandR";
    private const float CharacterTurnDegreesPerSecond = 40f;
    private const float CharacterScale = 1.5f;
    private static readonly Vector3 CharacterPosition = new(2.2f, 0f, 1.5f);

    // The display rate modes the demo goes through: fixed step rate (0 for a variable step), vertical sync, frame rate cap.
    private static readonly (double FixedStepsPerSecond, bool VSync, double Cap, string Name)[] RateModes =
    {
        (60d, true, 0d, "fixed step, 60 per second"),
        (120d, true, 0d, "fixed step, 120 per second"),
        (0d, true, 0d, "variable step, vertical sync"),
        (0d, false, 0d, "variable step, no vertical sync, no cap"),
        (0d, false, 75d, "variable step, no vertical sync, capped at 75 frames per second"),
    };

    private readonly StringBuilder _text = new(256);
    private CasaEngineGame? _game;
    private World? _world;
    private RenderInterpolationClock? _clock;
    private StaticModelComponent? _cube;
    private CameraComponent? _camera;
    private SkinnedMeshComponent? _character;
    private BoneAttachmentComponent? _hand;
    private double _accumulatedSeconds;
    private long _step;
    private bool _commitEveryOtherStep;
    private DisplaySettings _previousDisplay;
    private bool _hasPreviousDisplay;
    private int _rateMode = -1;
    private long _rateWindowStart;
    private int _rateWindowFrames;
    private double _measuredFramesPerSecond;

    // Automation: with CASAENGINE_DEMO_DISPLAY_RATE_CYCLE set to a number of seconds, the demo goes to the next display rate
    // on its own after each of them, and logs the rate it measured in each mode.
    private double _rateCycleSeconds;
    private double _rateCycleElapsed;

    public override string Title => "Render interpolation demo";

    public override string Description =>
        "A cube and its camera moved by a logic at 15 steps per second, drawn between their two last steps at the rate of the " +
        "screen. Without interpolation they jump once per step; with it they move smoothly, one step late. A character animated " +
        "on the same steps holds a bar in its right hand: the bar stays in the drawn hand.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("turn the interpolation on or off", "Cutscene.Restart"),
        DemoControl.ForActions("teleport the cube to the other side of its path, without interpolating", "Cutscene.Stop"),
        DemoControl.ForActions("commit every step, or one step out of two", "Cutscene.Reset"),
        DemoControl.ForActions("next display rate: fixed 60, fixed 120, variable with vertical sync, without, capped at 75", "ColorPipeline.Mode"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Interpolation on: the cube and the camera move smoothly; off: they jump 15 times per second.",
        "Teleport: the cube appears at once on the other side, with no streak across the scene.",
        "One step out of two: the measured interval doubles and the motion stays smooth, at 7.5 positions per second. At the switch " +
        "the drawing holds for one step (to one out of two) or catches up for one step from where it is (back to every step), " +
        "without jumping.",
        "Display rate: in every mode the interpolated cube moves smoothly; the measured rate follows the mode (the screen rate " +
        "with vertical sync, about 75 with the cap), and the logic stays at 15 steps per second.",
        "Bone attachment: the white bar held by the right hand of the character stays in the hand at every alpha, while the " +
        "character turns and plays its clip at 15 steps per second; interpolation off, the hand and the bar jump together.",
    };

    public override string DocumentationPath => "docs/engine/demos-check-notes.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        _clock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / StepsPerSecond);

        // The demo runs before the world in a frame: it advances the clock itself, before committing the steps of the frame.
        _clock.AdvancesWithWorld = false;

        _cube = new StaticModelComponent();
        _cube.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(1f, 1f, 1f));
        _cube.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        _cube.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(214, 128, 58) };
        var cubeEntity = new Entity { Name = "RenderInterpolationCube", RootComponent = _cube };
        _world.AddEntity(cubeEntity);
        _world.AddEntity(CreateBox(game.GraphicsDevice, "RenderInterpolationGround", new Vector3(16f, 0.08f, 16f), new Vector3(0f, -0.04f, 0f), new Color(86, 96, 118)));
        _world.AddEntity(CreateBox(game.GraphicsDevice, "RenderInterpolationMarker", new Vector3(0.4f, 2f, 0.4f), new Vector3(0f, 1f, 0f), new Color(150, 160, 175)));

        _step = 0;
        _accumulatedSeconds = 0d;
        _commitEveryOtherStep = false;
        PoseCube();
        _cube.AttachRenderInterpolation(_clock);
        AddCharacter(game, _world, _clock);

        _previousDisplay = game.GetDisplaySettings();
        _hasPreviousDisplay = true;
        _rateMode = -1;
        _rateWindowStart = Stopwatch.GetTimestamp();
        _rateWindowFrames = 0;
        _measuredFramesPerSecond = 0d;
        _rateCycleSeconds = double.TryParse(Environment.GetEnvironmentVariable("CASAENGINE_DEMO_DISPLAY_RATE_CYCLE"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double cycle) && cycle > 0d ? cycle : 0d;
        _rateCycleElapsed = 0d;
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = "RenderInterpolationDemoCamera" };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        _camera = camera;
        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        _camera = camera;
        PoseCamera();

        // Posed at its start: drawn there from the first frame, not slid from where it was.
        _camera.ResetInterpolation();
    }

    public override void Update(GameTime gameTime)
    {
        if (_clock == null || _cube == null)
        {
            return;
        }

        if (_camera != null && _camera.RenderInterpolationClock == null)
        {
            // Attached once its entity is in the world, at its current pose: attaching starts without interpolation.
            _camera.AttachRenderInterpolation(_clock);
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            _clock.IsEnabled = !_clock.IsEnabled;
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Reset"))
        {
            _commitEveryOtherStep = !_commitEveryOtherStep;
        }

        if (_game != null && DemoInput.WasPressed(_game, "ColorPipeline.Mode"))
        {
            ApplyNextRateMode(_game);
        }

        if (_game != null && _rateCycleSeconds > 0d)
        {
            _rateCycleElapsed += gameTime.ElapsedGameTime.TotalSeconds;
            if (_rateCycleElapsed >= _rateCycleSeconds)
            {
                _rateCycleElapsed = 0d;
                Logs.WriteInfo($"Render interpolation demo: display rate {(_rateMode < 0 ? "as found" : RateModes[_rateMode].Name)}, " +
                    $"{_measuredFramesPerSecond:0.0} frames per second, {_step} logic steps.");
                ApplyNextRateMode(_game);
            }
        }

        double elapsedSeconds = gameTime.ElapsedGameTime.TotalSeconds;
        _clock.Advance(elapsedSeconds);

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            // Half a turn ahead at once: the cube is drawn at its new place from the next frame, not slid there.
            _step += (long)(StepsPerSecond / PathTurnsPerSecond / 2f);
            PoseCube();
            PoseCamera();
            PoseCharacter();
            _cube.ResetInterpolation();
            _camera?.ResetInterpolation();
            _character?.ResetInterpolation();
        }

        // The logic: whole steps of 1/15 s, the remainder kept for the next frame and given as the lateness of the step.
        _accumulatedSeconds += elapsedSeconds;
        double stepSeconds = 1d / StepsPerSecond;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            _step++;
            PoseCube();
            PoseCamera();
            StepCharacter((float)stepSeconds);
            if (!_commitEveryOtherStep || _step % 2 == 0)
            {
                _clock.Commit(_accumulatedSeconds);
            }
        }
    }

    // Applied at once, kept out of the project settings: the demo puts the settings it found back when it ends.
    private void ApplyNextRateMode(CasaEngineGame game)
    {
        _rateMode = (_rateMode + 1) % RateModes.Length;
        var mode = RateModes[_rateMode];
        var current = game.GetDisplaySettings();
        double fixedStepsPerSecond = mode.FixedStepsPerSecond > 0d
            ? mode.FixedStepsPerSecond
            : current.Rate?.FixedStepsPerSecond ?? DisplayRateSettings.DefaultFixedStepsPerSecond;
        var rate = new DisplayRateSettings(mode.FixedStepsPerSecond > 0d, fixedStepsPerSecond, mode.Cap);
        game.ApplyDisplaySettings(current.WithVSync(mode.VSync).WithRate(rate), persistToProjectSettings: false);
        _rateWindowStart = Stopwatch.GetTimestamp();
        _rateWindowFrames = 0;
    }

    private void PoseCube()
    {
        if (_cube == null)
        {
            return;
        }

        double seconds = _step / (double)StepsPerSecond;
        float angle = (float)(seconds * PathTurnsPerSecond * MathHelper.TwoPi);
        _cube.Position = new Vector3(PathRadius * MathF.Cos(angle), 0.5f, PathRadius * MathF.Sin(angle));
        _cube.Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians((float)(seconds * SpinDegreesPerSecond)));
    }

    private void PoseCamera()
    {
        if (_camera == null)
        {
            return;
        }

        double seconds = _step / (double)StepsPerSecond;
        float sway = MathF.Sin((float)(seconds * CameraSwayTurnsPerSecond * MathHelper.TwoPi)) * CameraSwayWidth;
        _camera.SetPositionAndTarget(new Vector3(sway, 7f, 11f), new Vector3(sway * 0.5f, 0.5f, 0f));
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _clock == null)
        {
            return;
        }

        // Frames drawn per second, measured over half a second.
        _rateWindowFrames++;
        long now = Stopwatch.GetTimestamp();
        double windowSeconds = (now - _rateWindowStart) / (double)Stopwatch.Frequency;
        if (windowSeconds >= 0.5d)
        {
            _measuredFramesPerSecond = _rateWindowFrames / windowSeconds;
            _rateWindowStart = now;
            _rateWindowFrames = 0;
        }

        var font = game.FontSystem.GetFont(14);
        _text.Clear();
        _text.Append("Logic: ").Append(StepsPerSecond).Append(" steps per second, step ").Append(_step).AppendLine();
        _text.Append("Interpolation: ").Append(_clock.IsEnabled ? "on" : "off")
            .Append(", commit ").Append(_commitEveryOtherStep ? "one step out of two" : "every step").AppendLine();
        _text.Append("Alpha ").Append(_clock.Alpha.ToString("0.000")).Append(", interval ")
            .Append((_clock.IntervalSeconds * 1000d).ToString("0.0")).Append(" ms, ")
            .Append(_clock.CommitCount).Append(" commits").AppendLine();
        _text.Append("Display rate: ").Append(_rateMode < 0 ? "as found" : RateModes[_rateMode].Name)
            .Append(", ").Append((int)Math.Round(_measuredFramesPerSecond)).Append(" frames per second").AppendLine();
        if (_hand != null)
        {
            _text.Append("Bar in the right hand: ").Append(_hand.Status).AppendLine();
        }

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _text.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        if (_hasPreviousDisplay && _game != null)
        {
            _game.ApplyDisplaySettings(_previousDisplay, persistToProjectSettings: false);
        }

        _hasPreviousDisplay = false;
        // The world is cleared before Clean: the clock stays registered and is released here.
        if (_clock != null)
        {
            _world?.RuntimeSystems.ReleaseRenderInterpolationClock(_clock);
        }

        _clock = null;
        _cube = null;
        _character = null;
        _hand = null;
        _camera = null;
        _world = null;
        _game = null;
    }

    // The character and the bar in its right hand. Its clip is paused: the logic advances it by one step at each of its steps.
    private void AddCharacter(CasaEngineGame game, World world, RenderInterpolationClock clock)
    {
        var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>(CharacterModelFileName);
        skinnedMesh.Initialize(game.AssetContentManager);
        _character = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, LocalPosition = CharacterPosition, LocalScale = new Vector3(CharacterScale) };
        _hand = new BoneAttachmentComponent { Name = "RightHand", BoneName = HandBone };
        _hand.AddChildComponent(CreateBar(game.GraphicsDevice, new Color(245, 245, 245)));
        _character.AddChildComponent(_hand);
        world.AddEntity(new Entity { Name = "RenderInterpolationCharacter", RootComponent = _character });

        _character.PlayAnimation(CharacterClip, loop: true);
        _character.PauseAnimation();
        PoseCharacter();
        _character.AttachRenderInterpolation(clock);
    }

    private void StepCharacter(float stepSeconds)
    {
        if (_character == null)
        {
            return;
        }

        PoseCharacter();
        _character.AdvanceAnimation(stepSeconds);
    }

    private void PoseCharacter()
    {
        if (_character == null)
        {
            return;
        }

        double seconds = _step / (double)StepsPerSecond;
        _character.Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians((float)(seconds * CharacterTurnDegreesPerSecond)));
    }

    // A bar 0.6 long that hangs from its origin, along the bone.
    private static StaticModelComponent CreateBar(GraphicsDevice graphicsDevice, Color color)
    {
        var bar = new StaticModelComponent();
        bar.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(0.12f, 0.6f, 0.12f));
        bar.StaticModel.Meshes[0].Initialize(graphicsDevice);
        bar.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };
        bar.LocalPosition = new Vector3(0f, -0.3f, 0f);
        return bar;
    }

    private static Entity CreateBox(GraphicsDevice graphicsDevice, string name, Vector3 size, Vector3 position, Color color)
    {
        var entity = new Entity { Name = name };
        var box = new StaticModelComponent();
        box.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z));
        box.StaticModel.Meshes[0].Initialize(graphicsDevice);
        box.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };
        box.Position = position;
        entity.RootComponent = box;
        return entity;
    }
}
