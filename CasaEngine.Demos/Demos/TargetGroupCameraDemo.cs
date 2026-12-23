using System;
using System.Collections.Generic;
using System.Text;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A camera that keeps a group of entities in the picture (ADR-0413). The camera entity holds a perspective camera, an
/// <see cref="OrbitCameraComponent"/> and a <see cref="TargetGroupCameraComponent"/>: the group camera writes the target and the
/// distance of the orbit, and the demo turns the orbit with its yaw.
/// <para>
/// Two spheres cross and spread, a third one rises and falls. The commands add a sphere, destroy the last one, turn the orbit,
/// pause the game, and go to a fixed camera and back: the way back is <see cref="TargetGroupCameraComponent.BlendFrom"/>.
/// </para>
/// </summary>
public sealed class TargetGroupCameraDemo : Demo
{
    private const string AddAction = "GroupCamera.AddTarget";
    private const string DestroyAction = "GroupCamera.DestroyTarget";
    private const string FixedCameraAction = "GroupCamera.FixedCamera";
    private const string PauseAction = "GroupCamera.Pause";

    private const int StartTargetCount = 3;
    private const int MaxTargetCount = 6;
    private const float TargetRadius = 1f;
    private const float TurnSpeed = 1.2f;
    private const float EntryBlendSeconds = 1.5f;

    private static readonly Vector3 FixedCameraPosition = new(-16f, 3f, 16f);
    private static readonly Vector3 FixedCameraTarget = new(0f, 2f, 0f);

    private static readonly Color[] TargetColors =
    {
        new(235, 130, 40), new(60, 120, 230), new(90, 200, 100), new(220, 80, 160), new(240, 215, 70), new(80, 210, 220),
    };

    // The spheres on screen, which are the targets of the group, in the order they were added.
    private readonly List<Entity> _spheres = new();
    private readonly StringBuilder _hudBuilder = new();

    private CasaEngineGame? _game;
    private World? _world;
    private PerspectiveCameraComponent? _groupCameraView;
    private PerspectiveCameraComponent? _fixedCamera;
    private OrbitCameraComponent? _orbit;
    private TargetGroupCameraComponent? _group;
    private float _previousTimeScale = 1f;
    private float _motionSeconds;
    private bool _isPaused;
    private bool _isFixedCameraShown;

    private string _hudCommands = string.Empty;
    private string _hudText = string.Empty;
    private int _hudTenthsOfDistance = -1;
    private int _hudTargetCount = -1;
    private bool _hudIsPaused;
    private bool _hudIsFixedCameraShown;

    public override string Title => "Target group camera";

    public override string Description =>
        "A camera that keeps every entity of a group in the picture, by its size on screen. It moves back when they spread, " +
        "comes closer when they meet, and blends when one joins or leaves.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("turn the camera around the group", DemoInput.MoveLeft, DemoInput.MoveRight),
        DemoControl.ForActions("add a sphere to the group", AddAction),
        DemoControl.ForActions("destroy the last sphere", DestroyAction),
        DemoControl.ForActions("go to the fixed camera, then blend back to the group", FixedCameraAction),
        DemoControl.ForActions("pause and resume", PauseAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Every sphere stays in the picture while they cross, spread and rise.",
        "Adding or destroying a sphere starts a blend, not a jump.",
        "Turning the orbit keeps the group framed.",
        "The way back from the fixed camera starts at its pose and is slow at both ends.",
        "The camera stands still during the pause, and when no sphere is left.",
    };

    public override string DocumentationPath => "docs/engine/camera-behaviour-components.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        _previousTimeScale = game.GameManager.TimeScale;
        _motionSeconds = 0f;
        _isPaused = false;
        _isFixedCameraShown = false;
        _hudTargetCount = -1;
        _hudCommands = BuildCommands(game);

        _world.AddEntity(CreateMesh("GroupCameraGround", new BoxPrimitive(44f, 0.1f, 30f), new Vector3(0f, -0.05f, 0f), new Color(86, 96, 118)));
        for (int index = 0; index < 7; index++)
        {
            // Pillars that do not move, to read the motion of the camera.
            Color color = index % 2 == 0 ? new Color(150, 110, 90) : new Color(100, 130, 150);
            _world.AddEntity(CreateMesh($"GroupCameraPillar{index}", new BoxPrimitive(0.5f, 3f, 0.5f), new Vector3((index - 3) * 5f, 1.5f, -9f), color));
        }
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        // The view of the demo shows the first camera of the world: the camera of the group.
        var groupEntity = new Entity { Name = "GroupCamera" };
        _groupCameraView = new PerspectiveCameraComponent();
        groupEntity.RootComponent = _groupCameraView;
        _orbit = new OrbitCameraComponent();
        groupEntity.AddComponent(_orbit);
        _group = new TargetGroupCameraComponent
        {
            FramingSize = new Vector2(0.75f, 0.7f),
        };
        _group.SetDistanceRange(8f, 60f);
        groupEntity.AddComponent(_group);
        groupEntity.Initialize();
        _world!.AddEntity(groupEntity);

        var fixedEntity = new Entity { Name = "FixedCamera" };
        _fixedCamera = new PerspectiveCameraComponent();
        fixedEntity.RootComponent = _fixedCamera;
        fixedEntity.Initialize();
        _world.AddEntity(fixedEntity);

        for (int index = 0; index < StartTargetCount; index++)
        {
            AddSphere();
        }

        return _groupCameraView;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        // The group camera computes the target and the distance; the angles are ours.
        _orbit!.Yaw = 0f;
        _orbit.Pitch = -0.25f;
        _fixedCamera!.SetPositionAndTarget(FixedCameraPosition, FixedCameraTarget);
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null || _group == null || _orbit == null)
        {
            return;
        }

        if (DemoInput.WasPressed(_game, AddAction) && _spheres.Count < MaxTargetCount)
        {
            AddSphere();
        }

        if (DemoInput.WasPressed(_game, DestroyAction))
        {
            DestroyLastSphere();
        }

        if (DemoInput.WasPressed(_game, FixedCameraAction))
        {
            ToggleFixedCamera();
        }

        if (DemoInput.WasPressed(_game, PauseAction))
        {
            _isPaused = !_isPaused;
            _game.GameManager.TimeScale = _isPaused ? 0f : 1f;
        }

        float elapsedSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds * _game.GameManager.TimeScale;
        float turn = (DemoInput.IsDown(_game, DemoInput.MoveRight) ? 1f : 0f) - (DemoInput.IsDown(_game, DemoInput.MoveLeft) ? 1f : 0f);
        if (turn != 0f && elapsedSeconds > 0f)
        {
            _orbit.Yaw = MathHelper.WrapAngle(_orbit.Yaw + turn * TurnSpeed * elapsedSeconds);
        }

        // The spheres move before the update of the world, which poses the camera of the group after all its entities.
        _motionSeconds += elapsedSeconds;
        for (int index = 0; index < _spheres.Count; index++)
        {
            _spheres[index].RootComponent!.LocalPosition = GetSpherePosition(index, _motionSeconds);
        }
    }

    // Drawn after the scene. The text is rebuilt only when what it shows changes (the distance is shown in tenths).
    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _group == null || _orbit == null)
        {
            return;
        }

        int tenthsOfDistance = (int)(_orbit.Distance * 10f);
        int targetCount = _group.Targets.Count;
        if (tenthsOfDistance != _hudTenthsOfDistance
            || targetCount != _hudTargetCount
            || _isPaused != _hudIsPaused
            || _isFixedCameraShown != _hudIsFixedCameraShown)
        {
            _hudTenthsOfDistance = tenthsOfDistance;
            _hudTargetCount = targetCount;
            _hudIsPaused = _isPaused;
            _hudIsFixedCameraShown = _isFixedCameraShown;
            _hudText = BuildHudText();
        }

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudText, new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        if (_game != null)
        {
            _game.GameManager.TimeScale = _previousTimeScale;
        }

        _spheres.Clear();
        _group = null;
        _orbit = null;
        _groupCameraView = null;
        _fixedCamera = null;
        _world = null;
        _game = null;
    }

    private void AddSphere()
    {
        int index = _spheres.Count;
        Entity sphere = CreateMesh($"GroupCameraTarget{index}", new SpherePrimitive(TargetRadius * 2f, 24), GetSpherePosition(index, _motionSeconds), TargetColors[index]);

        // An entity with a static model is a fixed decoration by default, culled where it entered the world. This one moves.
        sphere.Policies.ApplyExplicitPolicies(EntityPolicySet.DynamicDefault);
        _world!.AddEntity(sphere);
        _spheres.Add(sphere);
        _group!.AddTarget(sphere, TargetRadius);
    }

    private void DestroyLastSphere()
    {
        if (_spheres.Count == 0)
        {
            return;
        }

        // Destroying the entity is enough: the camera drops a destroyed target by itself.
        int last = _spheres.Count - 1;
        _spheres[last].Destroy();
        _spheres.RemoveAt(last);
    }

    private void ToggleFixedCamera()
    {
        var view = _game!.GameManager.ViewManager.ActiveView;
        if (view == null)
        {
            return;
        }

        _isFixedCameraShown = !_isFixedCameraShown;
        if (_isFixedCameraShown)
        {
            view.Camera = _fixedCamera;
            return;
        }

        // The view goes back to the group camera at once, and that camera starts from the pose of the fixed one.
        _group!.BlendFrom(_fixedCamera!, EntryBlendSeconds);
        view.Camera = _groupCameraView;
    }

    // The first two spheres cross and spread along X, the third one rises, the others circle around them.
    private static Vector3 GetSpherePosition(int index, float seconds)
    {
        float side = MathF.Cos(seconds * 0.7f) * 9f;
        switch (index)
        {
            case 0:
                return new Vector3(-side, 1.2f, 1.5f);
            case 1:
                return new Vector3(side, 1.2f, -1.5f);
            case 2:
                return new Vector3(MathF.Sin(seconds * 0.4f) * 3f, 5f - 3.8f * MathF.Cos(seconds * 0.5f), -4f);
            default:
                float angle = seconds * 0.5f + index * MathHelper.TwoPi / 3f;
                return new Vector3(MathF.Cos(angle) * 12f, 1.2f, MathF.Sin(angle) * 7f);
        }
    }

    private Entity CreateMesh(string name, GeometricPrimitive primitive, Vector3 position, Color color)
    {
        var model = StaticModel.CreateFromPrimitive(primitive);
        model.Meshes[0].Initialize(_game!.GraphicsDevice);
        model.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };
        return new Entity
        {
            Name = name,
            RootComponent = new StaticModelComponent { StaticModel = model, Position = position },
        };
    }

    private static string BuildCommands(CasaEngineGame game)
    {
        return $"[{KeyLabel(game, DemoInput.MoveLeft)}] [{KeyLabel(game, DemoInput.MoveRight)}] Turn   "
            + $"[{KeyLabel(game, AddAction)}] Add   [{KeyLabel(game, DestroyAction)}] Destroy   "
            + $"[{KeyLabel(game, FixedCameraAction)}] Fixed camera and back   [{KeyLabel(game, PauseAction)}] Pause";
    }

    private static string KeyLabel(CasaEngineGame game, string action)
    {
        return DemoBindingText.KeyLabel(DemoInput.Describe(game, action).Key);
    }

    private string BuildHudText()
    {
        _hudBuilder.Clear();
        _hudBuilder.AppendLine("=== Target group camera ===");
        _hudBuilder.AppendLine($"Targets: {_hudTargetCount}   Distance: {_hudTenthsOfDistance / 10}.{_hudTenthsOfDistance % 10}");
        _hudBuilder.AppendLine($"View: {(_isFixedCameraShown ? "fixed camera" : "group camera")}{(_isPaused ? "   PAUSED" : string.Empty)}");
        _hudBuilder.AppendLine();
        _hudBuilder.AppendLine(_hudCommands);
        return _hudBuilder.ToString();
    }
}
