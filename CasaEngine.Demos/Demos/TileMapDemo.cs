using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Renders a 2D tile map. Also hosts the above-UI screen effect smoke (T2.2,
/// docs/tasks/archive/screen-effect-above-ui-tasks.md, ADR-0033): this is the only demo built on a
/// <see cref="Camera2dComponent"/> (<see cref="CreateCamera"/> below), the only camera kind the
/// effect quad's placement formula supports (<see cref="Application.Components.ScreenEffectComponent"/>).
/// </summary>
public class TileMapDemo : Demo
{
    /// <summary>Fade-in/fade-out duration of each half of the smoke's fade, in seconds.</summary>
    private const float FadeSmokeSegmentDuration = 0.6f;

    /// <summary>Width and height, in texels, of the gradient picture the overlay draws on key 3.</summary>
    private const int GradientPictureSize = 64;

    /// <summary>Duration of each half of the transition through a mask on key 4, in seconds.</summary>
    private const float MaskTransitionSegmentDuration = 0.8f;

    /// <summary>Width and height, in texels, of the mask picture of key 4.</summary>
    private const int MaskPictureSize = 128;

    /// <summary>Width of the soft edge of the transition through a mask, in grey levels from 0 to 1.</summary>
    private const float MaskTransitionSoftness = 0.15f;

    private enum FadeSmokeState { Idle, FadingOut, FadingIn, MaskCovering, MaskRevealing }

    public override string Title => "Tile map demo";
    public override string Description =>
        "A tile map loaded from assets, with an animated character you walk around it; a 2D camera frames the " +
        "map. Keys 1 and 2 fade the screen to black and back, below or above the HUD; key 3 subtracts a tilted " +
        "gradient picture from the whole screen, HUD included; key 4 covers the screen through a mask and reveals it again.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("walk the character", DemoInput.MoveLeft, DemoInput.MoveRight, DemoInput.MoveUp, DemoInput.MoveDown),
        DemoControl.ForActions("previous or next animation of the character", "TileMap.PreviousAnimation", "TileMap.NextAnimation"),
        DemoControl.ForActions("fade to black and back below the UI (the HUD stays lit)", "TileMap.FadeBelowUi"),
        DemoControl.ForActions("fade to black and back above the UI (the HUD darkens too)", "TileMap.FadeAboveUi"),
        DemoControl.ForActions("show or hide a subtractive gradient picture above the UI", "TileMap.GradientOverlay"),
        DemoControl.ForActions("cover the screen in black through a mask, then reveal it the same way", "TileMap.MaskTransition"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The map, its tile set and the character's animations are assets, not code.",
        "The character is a physics body: the arrow keys set its velocity, not its position.",
        "The gradient is a picture made by the demo's code and drawn by the screen overlay (ADR-0284): dark at the bottom, untouched at the top.",
        "The transition through a mask (ADR-0343) covers the darker pixels of a grainy diagonal mask first, through ScreenEffectService.StartFade.",
    };

    public override string DocumentationPath => "docs/engine/screen-effects.md";

    private CasaEngineGame? _game;
    private ScreenEffectSmokeHudScreen? _fadeSmokeScreen;
    private FadeSmokeState _fadeState = FadeSmokeState.Idle;
    private float _fadeStateElapsed;
    private Texture2D? _gradientPicture;
    private bool _gradientShown;
    private Texture2D? _maskPicture;

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        var world = game.GameManager.CurrentWorld;

        //============ tileMap ===============
        var assetInfo = AssetCatalog.GetByFileName(@"Maps\map_1_1.tileMap");
        var tileMapData = game.AssetContentManager.LoadCopy<TileMapData>(assetInfo.Id);

        var entity = new Entity { Name = "TileMap" };
        var tileMapComponent = new TileMapComponent();
        entity.RootComponent = tileMapComponent;
        entity.RootComponent.Position = new Vector3(0, 700, 0.0f);
        tileMapComponent.TileMapData = tileMapData;

        world.AddEntity(entity);

        //============ player ===============
        entity = new Entity { Name = "Link" };
        //===
        var animatedSprite = new AnimatedSpriteComponent { OrientationMode = SpriteOrientationMode.Planar };
        entity.RootComponent = animatedSprite;
        entity.RootComponent.Position = new Vector3(100, 550, 0.3f);
        //ressources
        LoadSprites(game.AssetContentManager, game.GraphicsDevice);
        var animations = LoadAnimations(game.AssetContentManager, game.GraphicsDevice);
        foreach (var animation in animations)
        {
            animatedSprite.AddAnimation(new Animation2d(animation));
        }
        //===
        var physicsComponent = new CollisionComponent();
        physicsComponent.Fixtures.Add(new ColliderFixture(new Sphere()));
        entity.AddComponent(physicsComponent);
        physicsComponent.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
        physicsComponent.PhysicsDefinition.LinearFactor = new Vector3(1, 1, 0);
        physicsComponent.PhysicsDefinition.AngularFactor = new Vector3(0, 0, 1);
        physicsComponent.PhysicsDefinition.Mass = 1.0f;
        physicsComponent.Scale = new Vector3(25);
        physicsComponent.PhysicsDefinition.ApplyGravity = false;
        physicsComponent.PhysicsDefinition.AngularFactor = Vector3.Zero;

        entity.AddComponent(new PlayerComponent());

        world.AddEntity(entity);
    }

    private void LoadSprites(AssetContentManager assetContentManager, GraphicsDevice graphicsDevice)
    {
        var spriteAssetInfos = AssetCatalog.AssetInfos
            .Where(x => x.FileName.EndsWith(Constants.FileNameExtensions.Sprite));

        foreach (var assetInfo in spriteAssetInfos)
        {
            var spriteData = assetContentManager.LoadCopy<SpriteData>(assetInfo.Id);
        }
    }

    private List<Animation2dData> LoadAnimations(AssetContentManager assetContentManager, GraphicsDevice graphicsDevice)
    {
        var animationsAssetInfos = AssetCatalog.AssetInfos
            .Where(x => x.FileName.EndsWith(Constants.FileNameExtensions.Animation2d));

        var animations = new List<Animation2dData>();

        foreach (var assetInfo in animationsAssetInfos)
        {
            var animation2dData = assetContentManager.LoadCopy<Animation2dData>(assetInfo.Id);
            animations.Add(animation2dData);
        }

        return animations;
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity();
        var camera = new Camera2dComponent();
        camera.CentreOn(new Vector3(game.Window.ClientBounds.Size.X / 2f, game.Window.ClientBounds.Size.Y / 2f, 0.0f));
        entity.AddComponent(camera);
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);

        return camera;
    }
    public override void InitializeCamera(CameraComponent camera)
    {
        // The camera is already framed on the map centre by CreateCamera.

        // The per-view UI runtime is created after world.LoadContent, so it is guaranteed to be
        // available at this point in the lifecycle (same ordering as UIOverlayDemo).
        _fadeSmokeScreen = new ScreenEffectSmokeHudScreen();
        GetUIView()?.PushScreen(_fadeSmokeScreen);

        StartAutomationFadeSmokeIfRequested();
        ShowAutomationGradientIfRequested();
        StartAutomationMaskTransitionIfRequested();
    }

    public override void Update(GameTime gameTime)
    {
        if (_fadeState == FadeSmokeState.Idle && DemoInput.WasPressed(_game, "TileMap.GradientOverlay"))
        {
            SetGradientShown(!_gradientShown);
        }

        if (_fadeState == FadeSmokeState.Idle && !_gradientShown)
        {
            if (DemoInput.WasPressed(_game, "TileMap.FadeBelowUi"))
            {
                StartFadeSmoke(ScreenEffectLayer.BelowUI);
            }
            else if (DemoInput.WasPressed(_game, "TileMap.FadeAboveUi"))
            {
                StartFadeSmoke(ScreenEffectLayer.AboveUI);
            }
            else if (DemoInput.WasPressed(_game, "TileMap.MaskTransition"))
            {
                StartMaskTransition();
            }
        }

        AdvanceFadeSmoke((float)gameTime.ElapsedGameTime.TotalSeconds);
    }

    public override void Clean()
    {
        SetGradientShown(false);
        _gradientPicture?.Dispose();
        _gradientPicture = null;
        _game?.ScreenEffectComponent?.Service.Clear();
        _maskPicture?.Dispose();
        _maskPicture = null;

        if (_fadeSmokeScreen != null)
        {
            GetUIView()?.RemoveScreen(_fadeSmokeScreen);
            _fadeSmokeScreen = null;
        }

        _game = null;
        _fadeState = FadeSmokeState.Idle;
        _fadeStateElapsed = 0f;
    }

    // ---- Above-UI screen effect smoke (T2.2) ----

    /// <summary>
    /// Starts the short fade-to-black-and-back demonstrated by keys 1/2, using the modern alpha
    /// overlay added to <see cref="ScreenEffectService"/> (chantier "effet-ecran-alpha", task 1):
    /// a black quad in <see cref="SpriteBlendMode.AlphaBlend"/> whose opacity ramps 0 -> 255 over
    /// <see cref="FadeSmokeSegmentDuration"/> (the scene, and BelowUI, darkens toward black), then
    /// <see cref="AdvanceFadeSmoke"/> ramps it back 255 -> 0 over the same duration before calling
    /// <see cref="ScreenEffectService.Clear"/>. Starting and ending at alpha 0 (fully transparent,
    /// indistinguishable from no overlay) means there is no visible jump at either end: the overlay
    /// is already invisible when it activates, and still invisible when <see cref="ScreenEffectService.Clear"/>
    /// deactivates it.
    /// <paramref name="layer"/> selects which side of the UI composition the quad draws on;
    /// <see cref="ScreenEffectLayer.BelowUI"/> is the engine default (nothing changes for any other
    /// consumer), <see cref="ScreenEffectLayer.AboveUI"/> is what this smoke exists to show.
    /// </summary>
    private void StartFadeSmoke(ScreenEffectLayer layer)
    {
        var service = _game?.ScreenEffectComponent?.Service;
        if (service == null)
        {
            return;
        }

        service.Layer = layer;
        service.StartFade(0, 0, 0, 0, 0, 0, 0, 255, FadeSmokeSegmentDuration, SpriteBlendMode.AlphaBlend);
        _fadeState = FadeSmokeState.FadingOut;
        _fadeStateElapsed = 0f;
    }

    private void AdvanceFadeSmoke(float elapsedSeconds)
    {
        if (_fadeState == FadeSmokeState.Idle)
        {
            return;
        }

        var service = _game?.ScreenEffectComponent?.Service;
        if (service == null)
        {
            _fadeState = FadeSmokeState.Idle;
            return;
        }

        _fadeStateElapsed += elapsedSeconds;
        if (_fadeStateElapsed < FadeSmokeSegmentDuration)
        {
            return;
        }

        if (_fadeState is FadeSmokeState.MaskCovering or FadeSmokeState.MaskRevealing)
        {
            AdvanceMaskTransition(service);
            return;
        }

        if (_fadeState == FadeSmokeState.FadingOut)
        {
            service.StartFade(0, 0, 0, 255, 0, 0, 0, 0, FadeSmokeSegmentDuration, SpriteBlendMode.AlphaBlend);
            _fadeState = FadeSmokeState.FadingIn;
            _fadeStateElapsed = 0f;
        }
        else
        {
            service.Clear();
            _fadeState = FadeSmokeState.Idle;
            _fadeStateElapsed = 0f;
        }
    }

    // ---- Transition through a mask (ADR-0343) ----

    /// <summary>
    /// Starts the transition of key 4: opaque black, above the UI, covers the view through <see cref="GetOrCreateMaskPicture"/>
    /// stretched over it, the darker pixels first, as the coverage ramps from 0 to 1 over
    /// <see cref="MaskTransitionSegmentDuration"/>; <see cref="AdvanceMaskTransition"/> then reveals the view the same way,
    /// from 1 back to 0, and clears the overlay. The colour stays opaque black: the mask alone shapes the transition.
    /// </summary>
    private void StartMaskTransition()
    {
        var service = _game?.ScreenEffectComponent?.Service;
        var picture = GetOrCreateMaskPicture();
        if (service == null || picture == null)
        {
            return;
        }

        service.Layer = ScreenEffectLayer.AboveUI;
        service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, MaskTransitionSegmentDuration, SpriteBlendMode.AlphaBlend,
            new ScreenTransitionMask(picture), 0f, 1f, MaskTransitionSoftness, false);
        _fadeState = FadeSmokeState.MaskCovering;
        _fadeStateElapsed = 0f;
    }

    private void AdvanceMaskTransition(ScreenEffectService service)
    {
        if (service.IsFading)
        {
            return;
        }

        if (_fadeState == FadeSmokeState.MaskCovering && _maskPicture != null)
        {
            service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, MaskTransitionSegmentDuration, SpriteBlendMode.AlphaBlend,
                new ScreenTransitionMask(_maskPicture), 1f, 0f, MaskTransitionSoftness, false);
            _fadeState = FadeSmokeState.MaskRevealing;
        }
        else
        {
            service.Clear();
            _fadeState = FadeSmokeState.Idle;
        }

        _fadeStateElapsed = 0f;
    }

    /// <summary>
    /// A grey diagonal gradient, dark at the top left and light at the bottom right, with a fine integer noise on top, so
    /// that the transition opens from a corner with a grainy edge. Created once against the game's device; the demo owns
    /// and disposes it.
    /// </summary>
    private Texture2D? GetOrCreateMaskPicture()
    {
        if (_maskPicture != null)
        {
            return _maskPicture;
        }

        var graphicsDevice = _game?.GraphicsDevice;
        if (graphicsDevice == null)
        {
            return null;
        }

        const int last = MaskPictureSize - 1;
        var texels = new Color[MaskPictureSize * MaskPictureSize];
        for (int y = 0; y < MaskPictureSize; y++)
        {
            for (int x = 0; x < MaskPictureSize; x++)
            {
                uint hash = unchecked((uint)x * 374761393u + (uint)y * 668265263u);
                hash = unchecked((hash ^ (hash >> 13)) * 1274126177u);
                hash ^= hash >> 16;
                int grey = (x + y) * 191 / (2 * last) + (int)(hash & 63);
                texels[y * MaskPictureSize + x] = new Color(grey, grey, grey, 255);
            }
        }

        _maskPicture = new Texture2D(graphicsDevice, MaskPictureSize, MaskPictureSize);
        _maskPicture.SetData(texels);
        return _maskPicture;
    }

    /// <summary>
    /// Automation-only entry point, read once at startup: <c>CASAENGINE_TILEMAP_MASK_TRANSITION</c> set to <c>1</c> starts
    /// the transition of key 4 at once, so a screenshot-driven run can capture it without a key press.
    /// </summary>
    private void StartAutomationMaskTransitionIfRequested()
    {
        if (Environment.GetEnvironmentVariable("CASAENGINE_TILEMAP_MASK_TRANSITION") == "1")
        {
            StartMaskTransition();
        }
    }

    /// <summary>
    /// Automation-only entry point, read once at startup: lets a screenshot-driven run of
    /// <c>CasaEngine.Demos</c> (see <c>DemosGame</c>'s own <c>CASAENGINE_CAPTURE_SCREENSHOT_*</c>
    /// variables) exercise a fade without a human pressing 1/2, so the mid-fade numeric pixel check
    /// of plan step T2.2/4 can run unattended. <c>CASAENGINE_TILEMAP_FADE_SMOKE_LAYER</c> set to
    /// "BelowUI" or "AboveUI" starts that fade-out immediately; unset (the normal interactive case),
    /// this is a no-op and only the 1/2 keys drive the smoke.
    /// </summary>
    private void StartAutomationFadeSmokeIfRequested()
    {
        var requestedLayer = Environment.GetEnvironmentVariable("CASAENGINE_TILEMAP_FADE_SMOKE_LAYER");
        if (string.IsNullOrWhiteSpace(requestedLayer))
        {
            return;
        }

        if (Enum.TryParse<ScreenEffectLayer>(requestedLayer, ignoreCase: true, out var layer))
        {
            StartFadeSmoke(layer);
        }
    }

    // ---- Overlay picture (ADR-0284) ----

    /// <summary>
    /// Shows or hides the gradient picture. Shown, the overlay draws <see cref="GetOrCreateGradientPicture"/> stretched
    /// over the whole view, above the UI, subtracted from the scene with a white colour, so each pixel loses the grey of
    /// the picture. Hidden, the picture is removed from the component and the overlay is cleared.
    /// </summary>
    private void SetGradientShown(bool shown)
    {
        var screenEffects = _game?.ScreenEffectComponent;
        if (screenEffects == null || shown == _gradientShown)
        {
            return;
        }

        if (shown)
        {
            var picture = GetOrCreateGradientPicture();
            if (picture == null)
            {
                return;
            }

            screenEffects.SetOverlayPicture(picture, new Rectangle(0, 0, GradientPictureSize, GradientPictureSize));
            screenEffects.Service.Layer = ScreenEffectLayer.AboveUI;
            screenEffects.Service.SetOverlay(255, 255, 255, SpriteBlendMode.Subtractive);
        }
        else
        {
            screenEffects.ClearOverlayPicture();
            screenEffects.Service.Clear();
        }

        _gradientShown = shown;
    }

    /// <summary>
    /// A grey gradient tilted from the vertical: 0 on the top row at the left, 255 on the bottom row at the right, the
    /// rows weighing three times the columns. Created once against the game's device; the demo owns and disposes it.
    /// </summary>
    private Texture2D? GetOrCreateGradientPicture()
    {
        if (_gradientPicture != null)
        {
            return _gradientPicture;
        }

        var graphicsDevice = _game?.GraphicsDevice;
        if (graphicsDevice == null)
        {
            return null;
        }

        const int last = GradientPictureSize - 1;
        var texels = new Color[GradientPictureSize * GradientPictureSize];
        for (int y = 0; y < GradientPictureSize; y++)
        {
            for (int x = 0; x < GradientPictureSize; x++)
            {
                int grey = (x + 3 * y) * 255 / (4 * last);
                texels[y * GradientPictureSize + x] = new Color(grey, grey, grey, 255);
            }
        }

        _gradientPicture = new Texture2D(graphicsDevice, GradientPictureSize, GradientPictureSize);
        _gradientPicture.SetData(texels);
        return _gradientPicture;
    }

    /// <summary>
    /// Automation-only entry point, read once at startup: <c>CASAENGINE_TILEMAP_GRADIENT_OVERLAY</c> set to <c>1</c> shows
    /// the gradient picture at once, so a screenshot-driven run can check it without a key press.
    /// </summary>
    private void ShowAutomationGradientIfRequested()
    {
        if (Environment.GetEnvironmentVariable("CASAENGINE_TILEMAP_GRADIENT_OVERLAY") == "1")
        {
            SetGradientShown(true);
        }
    }

    private IUIViewRuntime? GetUIView()
        => _game?.GameManager.ViewManager.GetActiveUIView();
}