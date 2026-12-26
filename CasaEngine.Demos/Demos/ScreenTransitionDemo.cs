using System.Collections.Generic;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.ScreenTransitions;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The screen transitions (ADR-0456), one after the other: the picture leaves by one of them, the colours of the scene change behind it, and the new scene comes back through a window.
/// </summary>
public class ScreenTransitionDemo : Demo
{
    private const float PauseSeconds = 1f;

    private static readonly WindowTransition Opening = new() { Seconds = 0.4f, FromSize = 0f, ToSize = 1f };

    private static readonly ScreenTransition[] Departures =
    {
        new BlockTransition
        {
            Seconds = 1.8f, Columns = 20, Rows = 15, Order = BlockOrder.CentreFirst, StartSpreadSeconds = 0.6f, StartJitterSeconds = 0.4f, TrailSeconds = 0.5f,
            BackdropFrom = Color.SkyBlue, BackdropTo = Color.Black,
            Motion = new GatherMotion { MinSeconds = 0.4f, MaxSeconds = 0.8f, Scatter = 1f },
        },
        new BlockTransition
        {
            Seconds = 1.8f, Columns = 20, Rows = 15, Order = BlockOrder.EdgesFirst, StartSpreadSeconds = 0.6f, BackdropFrom = Color.DarkOrange,
            Motion = new FallMotion { Gravity = 2.6f, MinJumpSpeed = 0.2f, MaxJumpSpeed = 1f, MaxSideSpeed = 0.6f },
        },
        new LineShakeTransition { Seconds = 1.2f, Lines = 120, MaxShift = 0.1f, ShakesPerSecond = 30f },
        new BlockTransition
        {
            Seconds = 1.8f, Columns = 20, Rows = 15, Order = BlockOrder.AlternatingColumns, StartDelaySeconds = 0.3f, StartSpreadSeconds = 0.7f, ColumnSpreadSeconds = 0.3f,
            Motion = new ShrinkMotion { Seconds = 0.5f },
        },
        new LineStretchTransition { Seconds = 1.5f, Lines = 240 },
        new WindowTransition { Seconds = 0.4f, FromSize = 1f, ToSize = 0f },
    };

    private static readonly FrozenFramePalette[] Palettes = { FrozenFramePalettes.A, FrozenFramePalettes.B, FrozenFramePalettes.C, FrozenFramePalettes.D };

    private CasaEngineGame? _game;
    private Texture2D? _pixel;
    private FrozenFrameScene? _scene;
    private int _turn;
    private float _seconds;

    public override string Title => "Screen transition demo";

    public override string Description =>
        "A screen transition is described by data: blocks that gather, fall or shrink, shaken or stretched lines, a window that opens. " +
        "The engine draws it over the image kept from the last frame; the demo pushes the time.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Six ways to leave the scene, then the next colours appear through a rectangle that opens.",
        "There is nothing to press: the demo loops.",
    };

    public override string DocumentationPath => "docs/engine/screen-transitions.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _pixel = new Texture2D(game.GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });

        _scene = new FrozenFrameScene(game.SpriteRendererComponent, _pixel);
        game.GameManager.CurrentWorld.AddEntity(new Entity { Name = "Screen transition scene", RootComponent = _scene });

        game.FrozenFrameComponent.Service.RetainLastFrame = true;
        _turn = 0;
        _seconds = 0f;
    }

    public override void ConfigureSceneLighting(CasaEngine.Framework.Scene.World.World world)
    {
        // A 2D scene: no light.
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity();
        var camera = new Camera2dComponent();
        entity.AddComponent(camera);
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);

        return camera;
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null || _scene == null)
        {
            return;
        }

        var frozen = _game.FrozenFrameComponent.Service;
        var transitions = _game.ScreenTransitionComponent.Service;
        var departure = Departures[_turn % Departures.Length];
        var before = _seconds;
        _seconds += (float)gameTime.ElapsedGameTime.TotalSeconds;

        var leaving = _seconds - PauseSeconds;
        if (leaving < 0f)
        {
            return;
        }

        if (before < PauseSeconds && departure.NeedsImage)
        {
            frozen.RequestCapture();
            frozen.ShowBase();
        }

        var arriving = leaving - departure.Seconds;
        if (arriving < 0f)
        {
            transitions.Show(departure, leaving, _turn);
        }
        else if (arriving < Opening.Seconds)
        {
            frozen.Release();
            _scene.Palette = Palettes[(_turn + 1) % Palettes.Length];
            transitions.Show(Opening, arriving);
        }
        else
        {
            transitions.Clear();
            _turn++;
            _seconds = 0f;
        }
    }

    public override void Clean()
    {
        if (_game != null)
        {
            _game.ScreenTransitionComponent.Service.Clear();
            _game.FrozenFrameComponent.Service.Release();
            _game.FrozenFrameComponent.Service.RetainLastFrame = false;
        }

        _pixel?.Dispose();
        _pixel = null;
        _scene = null;
        _game = null;
    }
}
