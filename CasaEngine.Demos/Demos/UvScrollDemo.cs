using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The animated texture coordinate transform of the static model materials (ADR-0324) and its wrap inside a sub-rectangle of a
/// shared texture (ADR-0325). Every surface sets its scroll in its material and draws with no code of its own: a lit-diffuse
/// ground, a lit-pbr water pool, an unlit panel and an alpha-tested lit-diffuse grid, whose shadow and depth cut-out follow the
/// scroll. Two panels read the same two-zone texture page with the same scroll: one wraps inside the left zone, the other does
/// not and shows the right zone go by. A last box is driven by the game through <see cref="StaticModelComponent.SetUvOffset"/>,
/// one frame of a four-frame strip every half second of the time of the world. The scroll reads the scaled time of the world:
/// pausing the game (time scale 0) stops every surface, and the game-driven box with them.
/// <para>
/// Harness variable (optional): <c>CASAENGINE_UV_SCROLL_DEMO_PAUSED=1</c> starts the demo paused, so that two captures at
/// different delays show the same image.
/// </para>
/// </summary>
public sealed partial class UvScrollDemo : Demo
{
    private const string PauseAction = "UvScroll.Pause";
    private const string WrapAction = "UvScroll.Wrap";
    private const string PausedVariable = "CASAENGINE_UV_SCROLL_DEMO_PAUSED";

    private const int StripFrames = 4;
    private const double FrameSeconds = 0.5;

    private static readonly Vector3 CameraPosition = new(0.0f, 7.5f, 17.0f);
    private static readonly Vector3 CameraTarget = new(0.0f, 1.5f, -2.0f);

    // The left zone of the page: half its width, its whole height.
    private static readonly Vector2 PageZoneMin = Vector2.Zero;
    private static readonly Vector2 PageZoneMax = new(0.5f, 1.0f);

    private CasaEngineGame? _game;
    private float _previousTimeScale = 1.0f;
    private bool _paused;
    private bool _wrapOn = true;
    private UnlitTextureMaterial? _wrappedPageMaterial;
    private StaticModelComponent? _stripBox;
    private string _pauseKey = string.Empty;
    private string _wrapKey = string.Empty;
    private readonly List<Texture2D> _textures = new();
    private readonly StringBuilder _hudBuilder = new();

    public override string Title => "UV scroll";

    public override string Description =>
        "Materials whose textures scroll with the time of the world: a lit ground, PBR water, an unlit panel and an alpha-tested grid " +
        "whose shadow follows its holes. One panel wraps its scroll inside one zone of a shared texture page; one box is driven frame by frame by the game. " +
        "Pausing the game stops them all.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("pause or resume the game (time scale 0 or 1)", PauseAction),
        DemoControl.ForActions("turn the wrap rectangle of the left page panel on or off", WrapAction),
    };

    public override string DocumentationPath => "docs/engine/material-uv-transform.md";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The ground, the water, the unlit panel and the grid scroll at the speeds set in their materials.",
        "The shadow of the grid on the ground moves with its holes: the shadow and depth passes read the same transform.",
        "The left page panel only ever shows its yellow zone; the right one, with the same scroll and no wrap rectangle, shows the magenta zone go by.",
        "The strip box steps through its four frames, set by the game every half second of the time of the world.",
        "Paused, nothing moves; resumed, every surface goes on from where it stopped.",
    };

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _pauseKey = KeyOf(game, PauseAction);
        _wrapKey = KeyOf(game, WrapAction);
        _previousTimeScale = game.GameManager.TimeScale;
        _paused = Environment.GetEnvironmentVariable(PausedVariable) == "1";
        _wrapOn = true;
        if (_paused)
        {
            game.GameManager.TimeScale = 0.0f;
        }

        var world = game.GameManager.CurrentWorld;
        GraphicsDevice device = game.GraphicsDevice;

        AddScrollingSurfaces(world, device);
        AddPagePanels(world, device);
        AddStripBox(world, device);
    }

    public override void ConfigureSceneLighting(World world)
    {
        var settings = world.EnvironmentSettings;
        settings.Type = EnvironmentType.None;
        settings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        settings.BackgroundColor = new Color(120, 150, 190);
        settings.AmbientColor = new Vector3(0.45f);
        settings.Shadows.Enabled = true;
        settings.Shadows.Resolution = 2048;
        settings.Shadows.DepthBias = 0.001f;
        settings.Shadows.NormalBias = 0.002f;
        settings.Shadows.MaxDistance = 40.0f;
        settings.MarkDirty();

        DemoSceneLightRig.AddDirectionalLight(
            world,
            "UvScrollSun",
            Vector3.Normalize(new Vector3(0.35f, -0.85f, -0.4f)),
            Color.White,
            Color.White,
            1.1f,
            castShadows: true);
    }

    public override void InitializeCamera(CameraComponent camera)
        => DemoCameraFraming.Frame(camera, CameraPosition, CameraTarget);

    public override void Update(GameTime gameTime)
    {
        if (_game == null)
        {
            return;
        }

        if (DemoInput.WasPressed(_game, PauseAction))
        {
            _paused = !_paused;
            _game.GameManager.TimeScale = _paused ? 0.0f : 1.0f;
        }

        if (DemoInput.WasPressed(_game, WrapAction) && _wrappedPageMaterial != null)
        {
            _wrapOn = !_wrapOn;
            _wrappedPageMaterial.UvWrapRectMin = _wrapOn ? PageZoneMin : Vector2.Zero;
            _wrappedPageMaterial.UvWrapRectMax = _wrapOn ? PageZoneMax : Vector2.Zero;
        }

        // The game drives this box itself: one frame of the strip every half second of the time of the world, so the pause
        // stops it like the scrolls of the materials.
        if (_stripBox != null)
        {
            double time = _game.GameManager.CurrentWorld.ScaledTime;
            int frame = (int)(Math.Floor(time / FrameSeconds) % StripFrames);
            _stripBox.SetUvOffset(0, new Vector2(frame / (float)StripFrames, 0.0f));
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _game == null)
        {
            return;
        }

        CultureInfo culture = CultureInfo.InvariantCulture;
        double time = game.GameManager.CurrentWorld.ScaledTime;
        _hudBuilder.Clear();
        _hudBuilder.AppendLine("=== UV scroll ===");
        _hudBuilder.AppendLine($"[{_pauseKey}] Game: {(_paused ? "Paused" : "Running")}   World time: {time.ToString("F2", culture)} s");
        _hudBuilder.AppendLine($"[{_wrapKey}] Wrap rectangle of the left page panel: {(_wrapOn ? "On" : "Off")}");
        _hudBuilder.AppendLine($"Strip frame (set by the game): {(int)(Math.Floor(time / FrameSeconds) % StripFrames) + 1} / {StripFrames}");

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudBuilder.ToString(), new Vector2(10f, 10f), Color.Black);
        spriteBatch.End();
    }

    // The time scale belongs to the game: give it back. The textures were made by the demo.
    public override void Clean()
    {
        if (_game != null)
        {
            _game.GameManager.TimeScale = _previousTimeScale;
            if (_game.GameManager.CurrentWorld is { } world)
            {
                world.EnvironmentSettings.ResetToDefaults();
                world.EnvironmentSettings.MarkDirty();
            }
        }

        foreach (var texture in _textures)
        {
            texture.Dispose();
        }

        _textures.Clear();
        _wrappedPageMaterial = null;
        _stripBox = null;
        _game = null;
    }

    private static string KeyOf(CasaEngineGame game, string action) => DemoBindingText.KeyLabel(DemoInput.Describe(game, action).Key);

    private void AddScrollingSurfaces(World world, GraphicsDevice device)
    {
        // The ground tiles a checker eight times and drifts slowly along x.
        var ground = new LitDiffuseMaterial
        {
            Name = "UvScrollGround",
            BasColor = Track(CreateChecker(device, 64, new Color(120, 150, 95), new Color(90, 115, 70))),
            AmbientColor = new Vector3(0.35f),
            SamplerState = SamplerState.LinearWrap,
            UvScale = new Vector2(8.0f, 8.0f),
            UvScrollVelocity = new Vector2(0.05f, 0.0f),
        };
        AddModel(world, device, "UV scroll ground", new PlanePrimitive(40.0f, 40.0f), new Vector3(0.0f, 0.0f, 0.0f), Vector3.One, ground, castShadows: false);

        // The water flows toward the camera.
        var water = new LitPbrMaterial
        {
            Name = "UvScrollWater",
            BaseColor = Color.White,
            BaseColorTexture = Track(CreateWaves(device, 64)),
            Metallic = 0.0f,
            Roughness = 0.25f,
            SamplerState = SamplerState.LinearWrap,
            UvScale = new Vector2(3.0f, 3.0f),
            UvScrollVelocity = new Vector2(0.0f, 0.15f),
        };
        AddModel(world, device, "UV scroll water", new PlanePrimitive(8.0f, 8.0f), new Vector3(-8.0f, 0.02f, 2.0f), Vector3.One, water, castShadows: false);

        // The unlit panel scrolls its arrows to the right.
        var panel = new UnlitTextureMaterial
        {
            Name = "UvScrollPanel",
            BasColor = Track(CreateArrows(device, 64, new Color(255, 210, 60), new Color(40, 40, 40))),
            SamplerState = SamplerState.LinearWrap,
            UvScale = new Vector2(3.0f, 1.0f),
            UvScrollVelocity = new Vector2(-0.4f, 0.0f),
        };
        AddModel(world, device, "UV scroll unlit panel", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(-6.0f, 2.0f, -6.0f), new Vector3(6.0f, 2.0f, 0.2f), panel);

        // The grid is cut out by the alpha of its texture and casts its shadow on the ground: the holes and their shadow move together.
        var grid = new LitDiffuseMaterial
        {
            Name = "UvScrollGrid",
            BasColor = Track(CreateGrid(device, 64)),
            Queue = RenderQueue.AlphaTest,
            AlphaCutoff = 0.5f,
            AmbientColor = new Vector3(0.4f),
            RasterizerState = RasterizerState.CullNone,
            SamplerState = SamplerState.PointWrap,
            UvScale = new Vector2(2.0f, 2.0f),
            UvScrollVelocity = new Vector2(0.1f, 0.05f),
        };
        AddModel(world, device, "UV scroll grid", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(3.0f, 3.0f, 0.0f), new Vector3(4.0f, 0.05f, 4.0f), grid);
    }

    private void AddPagePanels(World world, GraphicsDevice device)
    {
        // One page, two zones: yellow arrows on the left half, magenta on the right half. Both panels show half the page width
        // (scale 0.5) and scroll by the same speed; only the first one wraps inside the left zone.
        Texture2D page = Track(CreatePage(device, 64, 32));

        _wrappedPageMaterial = new UnlitTextureMaterial
        {
            Name = "UvScrollPageWrapped",
            BasColor = page,
            SamplerState = SamplerState.PointClamp,
            UvScale = new Vector2(0.5f, 1.0f),
            UvScrollVelocity = new Vector2(0.15f, 0.0f),
            UvWrapRectMin = PageZoneMin,
            UvWrapRectMax = PageZoneMax,
        };
        var unwrapped = new UnlitTextureMaterial
        {
            Name = "UvScrollPageUnwrapped",
            BasColor = page,
            SamplerState = SamplerState.PointWrap,
            UvScale = new Vector2(0.5f, 1.0f),
            UvScrollVelocity = new Vector2(0.15f, 0.0f),
        };

        AddModel(world, device, "UV scroll page wrapped", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(1.5f, 1.5f, -6.0f), new Vector3(3.0f, 3.0f, 0.2f), _wrappedPageMaterial);
        AddModel(world, device, "UV scroll page unwrapped", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(5.5f, 1.5f, -6.0f), new Vector3(3.0f, 3.0f, 0.2f), unwrapped);
    }

    private void AddStripBox(World world, GraphicsDevice device)
    {
        // A strip of four frames side by side; the material shows one (scale 0.25) and the game picks which one.
        var strip = new UnlitTextureMaterial
        {
            Name = "UvScrollStrip",
            BasColor = Track(CreateStrip(device, 32, StripFrames)),
            SamplerState = SamplerState.PointClamp,
            UvScale = new Vector2(1.0f / StripFrames, 1.0f),
        };
        _stripBox = AddModel(world, device, "UV scroll strip box", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(9.0f, 1.0f, -2.0f), new Vector3(2.0f), strip);
    }

    private Texture2D Track(Texture2D texture)
    {
        _textures.Add(texture);
        return texture;
    }

    private static StaticModelComponent AddModel(
        World world,
        GraphicsDevice device,
        string name,
        GeometricPrimitive primitive,
        Vector3 position,
        Vector3 scale,
        MaterialBase material,
        bool castShadows = true)
    {
        var entity = new Entity { Name = name };
        var component = new StaticModelComponent { CastShadows = castShadows };
        entity.RootComponent = component;
        component.StaticModel = StaticModel.CreateFromPrimitive(primitive);
        var mesh = component.StaticModel.Meshes[0];

        // A mesh built from a primitive has no material slot (-1); the game offset is set per slot, so give it slot 0.
        mesh.MaterialSlotIndex = 0;
        mesh.Initialize(device);
        mesh.Material = material;
        component.LocalPosition = position;
        component.LocalScale = scale;
        world.AddEntity(entity);
        return component;
    }
}
