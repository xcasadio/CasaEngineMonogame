using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Elements of a XAML screen that follow the world at a constant size (ADR-0399): a fixed point, an entity that moves, leaves the
/// world and comes back, a bone of an animated character, and three texts used in turn that rise from where the entity was.
/// <para/>
/// Two views show the same world, one with a camera that turns. Each has its own <see cref="WorldAttachedUIScreen"/>: an
/// attachment is placed with the camera its view is drawn with.
/// </summary>
public class WorldAttachedUIDemo : Demo
{
    private const string BoneName = "R_Hand";

    private static readonly Vector3 PostPosition = new(-4.5f, 0f, -1f);
    private const float PostHeight = 3f;
    private const float BoxSize = 1.2f;

    // The entity goes round the scene, is taken out of the world for a while, then a new one takes its place.
    private const float BoxCircleRadius = 5.5f;
    private const float BoxRadiansPerSecond = 0.9f;
    private const float BoxPresentSeconds = 6f;
    private const float BoxAbsentSeconds = 1.5f;

    private const float RisingTextIntervalSeconds = 0.5f;
    private const float CameraRadiansPerSecond = 0.35f;
    private const float CameraDistance = 17f;
    private const float CameraHeight = 8f;
    private static readonly Vector3 SceneCentre = new(0f, 1.5f, 0f);

    private readonly List<WorldAttachedUIScreen> _screens = new();
    private CasaEngineGame _game;
    private PerspectiveCameraComponent _turningCamera;
    private PerspectiveCameraComponent _fixedCamera;
    private Entity _box;
    private Entity _character;
    private float _time;
    private float _boxSeconds;
    private float _risingTextSeconds;
    private int _risingValue;

    public override string Title => "World-attached UI demo";

    public override string Description =>
        "Labels of a UI screen that follow the world at a constant size, in two views: a fixed point, an entity that moves and " +
        "disappears, a bone, and texts that rise.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Each label stays on its target in both views, while the camera of the left view turns.",
        "The labels keep their size, near or far.",
        "The label of the moving entity stays inside the view when the entity goes out of it, and hides while there is no entity.",
        "Three texts used in turn rise from where the entity was, in 1.2 seconds.",
        "The label of the bone follows the right hand of the character.",
    };

    public override string DocumentationPath => "docs/engine/ui-screens.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _screens.Clear();
        _time = 0f;
        _risingTextSeconds = 0f;
        _risingValue = 0;

        AddBox("Ground", new Vector3(18f, 0.2f, 18f), new Vector3(0f, -0.1f, 0f), new Color(96, 108, 102));
        AddBox("Post", new Vector3(0.4f, PostHeight, 0.4f), PostPosition + new Vector3(0f, PostHeight * 0.5f, 0f), new Color(150, 170, 205));

        var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>("SkinnedMesh\\kid_idle.model");
        skinnedMesh.Initialize(game.AssetContentManager);
        _character = new Entity { Name = "Character" };
        _character.RootComponent = new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
            LocalScale = new Vector3(0.03f),
        };
        game.GameManager.CurrentWorld.AddEntity(_character);

        SpawnMovingBox();
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        _turningCamera = AddCamera(game, "Turning camera");
        _fixedCamera = AddCamera(game, "Fixed camera");
        return _turningCamera;
    }

    private static PerspectiveCameraComponent AddCamera(CasaEngineGame game, string name)
    {
        var entity = new Entity { Name = name };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        var world = _game.GameManager.CurrentWorld;
        var viewManager = _game.GameManager.ViewManager;
        var parameters = _game.GraphicsDevice.PresentationParameters;
        var rectangles = SplitScreenLayout.Compute(
            viewManager.GetLayoutArea(parameters.BackBufferWidth, parameters.BackBufferHeight), 2, SplitMode.Vertical);

        TurnCamera();
        _fixedCamera.SetPositionAndTarget(new Vector3(0f, 7f, 20f), SceneCentre);

        viewManager.Clear();
        viewManager.AutoLayoutMode = SplitMode.Vertical;
        AddView("Turning camera", _turningCamera, rectangles[0], new Color(58, 74, 96));
        AddView("Fixed camera", _fixedCamera, rectangles[1], new Color(74, 62, 88));

        void AddView(string name, CameraComponent viewCamera, Rectangle rectangle, Color clearColor)
        {
            viewCamera.OnScreenResized(rectangle.Width, rectangle.Height);
            var view = new RenderView(world, viewCamera, new BackBufferSurface(rectangle)) { Name = name, ClearColor = clearColor };
            viewManager.Add(view);

            // The UI runtime of a view exists once the view is added. The attachments end with the screen, so nothing keeps them.
            var screen = new WorldAttachedUIScreen(_game.AssetContentManager);
            view.UIView.PushScreen(screen);
            screen.ShowPost(PostPosition + new Vector3(0f, PostHeight, 0f));
            screen.ShowBone(_character, BoneName);
            screen.ShowBox(_box, new Vector3(0f, BoxSize * 0.5f, 0f));
            _screens.Add(screen);
        }
    }

    public override void Update(GameTime gameTime)
    {
        float seconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _time += seconds;
        _boxSeconds += seconds;
        TurnCamera();

        if (_box == null)
        {
            if (_boxSeconds >= BoxAbsentSeconds)
            {
                SpawnMovingBox();
                foreach (var screen in _screens)
                {
                    screen.ShowBox(_box, new Vector3(0f, BoxSize * 0.5f, 0f));
                }
            }

            return;
        }

        if (_boxSeconds >= BoxPresentSeconds)
        {
            // Nothing to say to the screens: a label whose entity is gone hides by itself.
            _game.GameManager.CurrentWorld.RemoveEntity(_box);
            _box = null;
            _boxSeconds = 0f;
            return;
        }

        _box.RootComponent.LocalPosition = BoxPosition();
        ShowRisingTexts(seconds);
    }

    private void ShowRisingTexts(float seconds)
    {
        _risingTextSeconds += seconds;
        if (_risingTextSeconds < RisingTextIntervalSeconds)
        {
            return;
        }

        _risingTextSeconds -= RisingTextIntervalSeconds;
        _risingValue = _risingValue % 99 + 7;
        string text = $"[color=yellow][b]+{_risingValue.ToString(CultureInfo.InvariantCulture)}[/b][/color]";
        foreach (var screen in _screens)
        {
            screen.ShowRisingText(text, _box.RootComponent.LocalPosition);
        }
    }

    private void TurnCamera()
    {
        float angle = _time * CameraRadiansPerSecond;
        _turningCamera.SetPositionAndTarget(
            SceneCentre + new Vector3(MathF.Sin(angle) * CameraDistance, CameraHeight, MathF.Cos(angle) * CameraDistance), SceneCentre);
    }

    private Vector3 BoxPosition()
    {
        float angle = _time * BoxRadiansPerSecond;
        return new Vector3(MathF.Cos(angle) * BoxCircleRadius, BoxSize * 0.5f, MathF.Sin(angle) * BoxCircleRadius);
    }

    private void SpawnMovingBox()
    {
        _boxSeconds = 0f;
        _box = AddBox("Moving box", new Vector3(BoxSize), BoxPosition(), new Color(222, 138, 60));
    }

    private Entity AddBox(string name, Vector3 size, Vector3 position, Color color)
    {
        var model = StaticModel.CreateFromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z));
        model.Meshes[0].Initialize(_game.GraphicsDevice);
        model.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };
        var entity = new Entity { Name = name };
        entity.RootComponent = new StaticModelComponent { StaticModel = model, LocalPosition = position };
        _game.GameManager.CurrentWorld.AddEntity(entity);
        return entity;
    }

    public override void Clean()
    {
        _game?.GameManager.ViewManager.Clear();
        foreach (var screen in _screens)
        {
            screen.Dispose();
        }

        _screens.Clear();
        _box = null;
        _character = null;
        _turningCamera = null;
        _fixedCamera = null;
        _game = null;
    }
}
