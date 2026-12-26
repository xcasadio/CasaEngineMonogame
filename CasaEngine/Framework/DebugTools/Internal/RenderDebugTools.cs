using System.Globalization;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The tools that change how a view is drawn (ADR-0508). They hold the one <see cref="RenderDebugState"/> of the game and
/// put it on its views while something is changed; a new world brings new views, which get it at the next frame. Under the
/// editor outside a play session, only the views of the edited world get it: the previews of the assets are left alone.
/// </summary>
internal sealed class RenderDebugTools
{
    private const string Category = "Rendering";
    private const float ExposureRange = 8f;

    // In the order of DebugRenderMode.
    private static readonly string[] ViewNames = ["Normal", "Wireframe", "Unlit", "Normals", "Depth", "Overdraw", "Lighting only", "No texture"];

    private readonly CasaEngineGame _game;
    private readonly RenderDebugState _state = new();
    private readonly List<RenderView> _attached = new(2);

    // The world the freeze was asked in: its volume means nothing in another one.
    private readonly WeakReference<CasaEngine.Framework.Scene.World.World> _frozenWorld = new(null);

    public RenderDebugTools(CasaEngineGame game)
    {
        _game = game;
    }

    public void Register(DebugToolRegistry registry)
    {
        Effect(registry, "render.shadows", "Shadows", "Draws the shadows of the world.",
            () => _state.HideShadows, value => _state.HideShadows = value,
            environment => environment.Shadows.Enabled, "The world casts no shadows.");

        Effect(registry, "render.bloom", "Bloom", "Makes the bright parts of the picture glow.",
            () => _state.HideBloom, value => _state.HideBloom = value,
            environment => IsLinearHdr(environment) && environment.ColorPipeline.BloomEnabled, "The world has no bloom.");

        Effect(registry, "render.ssao", "Ambient occlusion", "Darkens the hollows of the picture.",
            () => _state.HideSsao, value => _state.HideSsao = value,
            environment => IsLinearHdr(environment) && environment.ColorPipeline.SsaoEnabled,
            "The world has no ambient occlusion.");

        Effect(registry, "render.fog", "Fog", "Fades what is far into the fog of the world.",
            () => _state.HideFog, value => _state.HideFog = value,
            environment => environment.Fog.Mode != FogMode.Off, "The world has no fog.");

        Effect(registry, "render.antialiasing", "Anti-aliasing", "Smooths the edges of the picture.",
            () => _state.HideAntiAliasing, value => _state.HideAntiAliasing = value,
            environment => IsLinearHdr(environment) && environment.ColorPipeline.AntiAliasing != AntiAliasingMode.None,
            "The world has no anti-aliasing.");

        Effect(registry, "render.tonemap", "Tonemapping",
            "Draws in linear light and converts it to the screen. Off draws with the legacy colours, without the post effects.",
            () => _state.HideTonemap, value => _state.HideTonemap = value,
            IsLinearHdr, "The world uses the legacy colours.");

        registry.Register(new DebugNumber(
            "render.exposure", "Exposure", Category, "Added to the exposure of the world.",
            -ExposureRange, ExposureRange, "stops",
            () => _state.ExposureOffset,
            value =>
            {
                _state.ExposureOffset = value;
                Apply();
            })
        {
            Unavailable = () => Unavailable(IsLinearHdr, "The world uses the legacy colours."),
        });

        Family(registry, "render.sky", "Sky", "Draws the sky and what is behind the scene.",
            () => _state.HideSky, value => _state.HideSky = value);
        Family(registry, "render.opaque", "Opaque", "Draws the opaque meshes. Hidden, they keep their shadows.",
            () => _state.HideOpaque, value => _state.HideOpaque = value);
        Family(registry, "render.transparent", "Transparent", "Draws the transparent meshes.",
            () => _state.HideTransparent, value => _state.HideTransparent = value);
        Family(registry, "render.particles", "Particles", "Draws the particles.",
            () => _state.HideParticles, value => _state.HideParticles = value);
        Family(registry, "render.interface", "Interface", "Draws the interface of the game. The tools menu stays.",
            () => _state.HideInterface, value => _state.HideInterface = value);

        registry.Register(new DebugChoice(
            "render.view", "View", Category, "What the meshes are drawn as.", ViewNames,
            () => (int)_state.Mode,
            value =>
            {
                _state.Mode = (DebugRenderMode)value;
                Apply();
            }));

        registry.Register(new DebugNumber(
            "render.depth_range", "Depth range", Category, "The distance the depth view shows as white.",
            1f, 10000f, "units",
            () => _state.DepthRange,
            value => _state.DepthRange = value));

        registry.Register(new DebugReadout(
            "render.view_skipped", "Not replaced", Category, "The draws the view kept as they are.",
            () => _state.SkippedItems.ToString(CultureInfo.InvariantCulture)));

        registry.Register(new DebugToggle(
            "render.freeze_visible", "Freeze visible", Category,
            "Keeps what the free camera sees now, to look at it from elsewhere.",
            () => _state.FreezeVisible, Freeze)
        {
            Unavailable = () => _game.FreeCamera is { IsOn: true } ? null : "The free camera is off.",
        });

        registry.Register(new DebugAction(
            "render.reset", "Reset", Category, "Draws the world as it asks again.", _ => Reset(), 1));
    }

    private void Freeze(bool frozen)
    {
        _state.FreezeVisible = frozen;
        _state.FrozenViewProjection = null;
        _frozenWorld.SetTarget(frozen ? _game.GameManager?.CurrentWorld : null);
        Apply();
    }

    public bool HidesInterface => _state.HideInterface;

    internal RenderDebugState State => _state;

    /// <summary>Once per frame: nothing to do, and nothing allocated, while nothing is changed.</summary>
    public void Update()
    {
        // The freeze goes with the free camera it looks around with, and with the world it was asked in.
        if (_state.FreezeVisible && (_game.FreeCamera is not { IsOn: true } || !IsFrozenWorld()))
        {
            _state.FreezeVisible = false;
            _state.FrozenViewProjection = null;
        }

        if (_attached.Count == 0 && _state.IsNeutral)
        {
            return;
        }

        for (int i = _attached.Count - 1; i >= 0; i--)
        {
            var view = _attached[i];
            if (_state.IsNeutral || !IsTarget(view))
            {
                view.DebugState = null;
                view.Invalidate();
                _attached.RemoveAt(i);
            }
        }

        if (_state.IsNeutral || _game.GameManager is not { } manager)
        {
            return;
        }

        var views = manager.GameViews;
        for (int i = 0; i < views.Count; i++)
        {
            var view = views[i];
            if (!ReferenceEquals(view.DebugState, _state) && IsTarget(view))
            {
                view.DebugState = _state;
                view.Invalidate();
                _attached.Add(view);
            }
        }
    }

    private bool IsFrozenWorld()
        => _frozenWorld.TryGetTarget(out var world) && ReferenceEquals(world, _game.GameManager?.CurrentWorld);

    public void Reset()
    {
        _state.Clear();
        Apply();
    }

    private void Effect(
        DebugToolRegistry registry,
        string id,
        string title,
        string help,
        Func<bool> isHidden,
        Action<bool> hide,
        Func<WorldEnvironmentSettings, bool> isUsed,
        string unused)
    {
        registry.Register(new DebugToggle(
            id, title, Category, help,
            () => !isHidden(),
            value =>
            {
                hide(!value);
                Apply();
            })
        {
            Unavailable = () => Unavailable(isUsed, unused),
        });
    }

    private void Family(
        DebugToolRegistry registry, string id, string title, string help, Func<bool> isHidden, Action<bool> hide)
    {
        registry.Register(new DebugToggle(
            id, title, Category, help,
            () => !isHidden(),
            value =>
            {
                hide(!value);
                Apply();
            }));
    }

    // A change is seen at once, also by a view drawn on demand.
    private void Apply()
    {
        if (!_state.UsesWhiteTextures)
        {
            _state.WhiteCopies.Release();
        }

        for (int i = 0; i < _attached.Count; i++)
        {
            _attached[i].Invalidate();
        }

        Update();
    }

    private string Unavailable(Func<WorldEnvironmentSettings, bool> isUsed, string unused)
    {
        var views = _game.GameManager?.GameViews;
        if (views != null)
        {
            for (int i = 0; i < views.Count; i++)
            {
                if (IsTarget(views[i]))
                {
                    var view = views[i];
                    return isUsed(view.EnvironmentOverride ?? view.World.EnvironmentSettings) ? null : unused;
                }
            }
        }

        return "No view shows a world.";
    }

    private bool IsTarget(RenderView view)
    {
        if (view.World == null || _game.GameManager is not { } manager || !manager.GameViews.Contains(view))
        {
            return false;
        }

        return !_game.IsEditorOutsideSession || ReferenceEquals(view.World, manager.CurrentWorld);
    }

    private static bool IsLinearHdr(WorldEnvironmentSettings environment)
        => environment.ColorPipeline.Mode == ColorPipelineMode.LinearHdr;
}
