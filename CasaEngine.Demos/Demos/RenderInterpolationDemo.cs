using System;
using System.Collections.Generic;
using System.Text;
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
/// A logic at 15 steps per second drawn at the rate of the screen (ADR-0317): the demo moves a cube and its camera once for
/// each 1/15 s of game time it accumulates, and commits each step on a <see cref="RenderInterpolationClock"/> created with
/// <see cref="WorldRuntimeSystems.CreateRenderInterpolationClock(double)"/>. The cube and the camera are attached to the clock
/// with <see cref="SceneComponent.AttachRenderInterpolation"/>, so they are drawn between their two last steps.
/// <para/>
/// The demo advances the clock itself, before the steps of the frame, and dates each step by the time left in its
/// accumulator (<see cref="RenderInterpolationClock.Commit(double)"/>): the drawing is one step late, and smooth whatever the
/// screen rate.
/// <para/>
/// Types to look at: <see cref="RenderInterpolationClock"/> (<see cref="RenderInterpolationClock.Alpha"/>,
/// <see cref="RenderInterpolationClock.IsEnabled"/>) and <see cref="SceneComponent.ResetInterpolation"/>.
/// </summary>
public sealed class RenderInterpolationDemo : Demo
{
    private const int StepsPerSecond = 15;
    private const float PathRadius = 5.5f;
    private const float PathTurnsPerSecond = 0.25f;
    private const float SpinDegreesPerSecond = 90f;
    private const float CameraSwayTurnsPerSecond = 0.05f;
    private const float CameraSwayWidth = 2f;

    private readonly StringBuilder _text = new(256);
    private CasaEngineGame? _game;
    private World? _world;
    private RenderInterpolationClock? _clock;
    private StaticModelComponent? _cube;
    private CameraComponent? _camera;
    private double _accumulatedSeconds;
    private long _step;
    private bool _commitEveryOtherStep;

    public override string Title => "Render interpolation demo";

    public override string Description =>
        "A cube and its camera moved by a logic at 15 steps per second, drawn between their two last steps at the rate of the " +
        "screen. Without interpolation they jump once per step; with it they move smoothly, one step late.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("turn the interpolation on or off", "Cutscene.Restart"),
        DemoControl.ForActions("teleport the cube to the other side of its path, without interpolating", "Cutscene.Stop"),
        DemoControl.ForActions("commit every step, or one step out of two", "Cutscene.Reset"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Interpolation on: the cube and the camera move smoothly; off: they jump 15 times per second.",
        "Teleport: the cube appears at once on the other side, with no streak across the scene.",
        "One step out of two: the measured interval doubles and the motion stays smooth, at 7.5 positions per second. At the switch " +
        "the drawing holds for one step (to one out of two) or catches up for one step from where it is (back to every step), " +
        "without jumping.",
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

        double elapsedSeconds = gameTime.ElapsedGameTime.TotalSeconds;
        _clock.Advance(elapsedSeconds);

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            // Half a turn ahead at once: the cube is drawn at its new place from the next frame, not slid there.
            _step += (long)(StepsPerSecond / PathTurnsPerSecond / 2f);
            PoseCube();
            PoseCamera();
            _cube.ResetInterpolation();
            _camera?.ResetInterpolation();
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
            if (!_commitEveryOtherStep || _step % 2 == 0)
            {
                _clock.Commit(_accumulatedSeconds);
            }
        }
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

        var font = game.FontSystem.GetFont(14);
        _text.Clear();
        _text.Append("Logic: ").Append(StepsPerSecond).Append(" steps per second, step ").Append(_step).AppendLine();
        _text.Append("Interpolation: ").Append(_clock.IsEnabled ? "on" : "off")
            .Append(", commit ").Append(_commitEveryOtherStep ? "one step out of two" : "every step").AppendLine();
        _text.Append("Alpha ").Append(_clock.Alpha.ToString("0.000")).Append(", interval ")
            .Append((_clock.IntervalSeconds * 1000d).ToString("0.0")).Append(" ms, ")
            .Append(_clock.CommitCount).Append(" commits").AppendLine();

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _text.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean: the clock stays registered and is released here.
        if (_clock != null)
        {
            _world?.RuntimeSystems.ReleaseRenderInterpolationClock(_clock);
        }

        _clock = null;
        _cube = null;
        _camera = null;
        _world = null;
        _game = null;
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
