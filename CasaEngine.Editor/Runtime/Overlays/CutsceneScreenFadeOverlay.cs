using System;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Draws the screen fade or tint of a cutscene preview on top of the preview image, with the blend of the engine
/// (ADR-0142). It is registered on the render view of the preview viewport as a post-UI overlay and reads a
/// <see cref="ScreenEffectService"/>; it never changes it.
/// </summary>
/// <remarks>
/// The veil is one white pixel stretched over the part of the current viewport of the device the effect covers (all of it but
/// during a wipe), in screen coordinates: the preview
/// camera is not a 2D camera, so the formula of the game does not apply. The blend states below are copies of the private
/// ones of <c>SpriteRendererComponent</c> (a test compares them field by field). Every device state the draw changes is
/// restored. A veil with a <see cref="ScreenEffectService.Mask"/> is drawn through it over the whole viewport with the
/// <c>SpriteBatch</c> technique of the engine's mask effect (ADR-0343), loaded from the content given to the constructor;
/// without content, or with a mask that has no texture, it is not drawn.
/// The independent veils of the service (ADR-0398 D6) are drawn too, among themselves and the main one in the order the game
/// gives them: by order, the veils above the interface last, then in the order they were added. The preview has no interface.
/// </remarks>
public sealed class CutsceneScreenFadeOverlay : IPostUIOverlay, IDisposable
{
    /// <summary>A veil of this alpha or less is not drawn: the sprite shader of the engine discards those texels.</summary>
    public const byte MaxInvisibleAlpha = 2;

    // Copy of the fixed opaque state of SpriteRendererComponent (_blendState): colour One/Zero, alpha Max.
    internal static readonly BlendState OpaqueBlendState = new()
    {
        ColorBlendFunction = BlendFunction.Add,
        AlphaBlendFunction = BlendFunction.Max,
        ColorSourceBlend = Blend.One,
        AlphaSourceBlend = Blend.SourceColor,
        ColorDestinationBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.DestinationAlpha
    };

    // Copy of SpriteRendererComponent.AdditiveBlendState: the colour saturates through One/One, the destination alpha is kept.
    internal static readonly BlendState AdditiveBlendState = new()
    {
        ColorBlendFunction = BlendFunction.Add,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    // Copy of SpriteRendererComponent.SubtractiveBlendState: ReverseSubtract computes dst - src, like the subtractive mode
    // of the original console GPU.
    internal static readonly BlendState SubtractiveBlendState = new()
    {
        ColorBlendFunction = BlendFunction.ReverseSubtract,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    private readonly ScreenEffectService _effect;
    private readonly ContentManager _content;
    private SpriteBatch _spriteBatch;
    private Texture2D _pixel;
    private Effect _maskEffect;

    public CutsceneScreenFadeOverlay(ScreenEffectService effect)
        : this(effect, null)
    {
    }

    /// <summary>An overlay that can also draw a veil through a mask, with the mask effect loaded from <paramref name="content"/>.</summary>
    public CutsceneScreenFadeOverlay(ScreenEffectService effect, ContentManager content)
    {
        ArgumentNullException.ThrowIfNull(effect);
        _effect = effect;
        _content = content;
    }

    /// <summary>How many times a veil has been drawn, the main one and the independent ones.</summary>
    public int DrawCount { get; private set; }

    /// <summary>True when the effect is active and visible enough to be drawn.</summary>
    public static bool ShouldDraw(ScreenEffectService effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        return effect.Active && effect.A > MaxInvisibleAlpha;
    }

    /// <summary>The blend state of the engine for a blend mode, the same one for the same mode.</summary>
    public static BlendState GetBlendState(SpriteBlendMode blendMode)
    {
        return blendMode switch
        {
            SpriteBlendMode.AlphaBlend => BlendState.NonPremultiplied,
            SpriteBlendMode.Additive => AdditiveBlendState,
            SpriteBlendMode.Subtractive => SubtractiveBlendState,
            _ => OpaqueBlendState
        };
    }

    public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
    {
        if (_effect.Veils.Count == 0)
        {
            DrawMain(graphicsDevice);
            return;
        }

        // From the lowest order up: at each one the main veil, then the independent ones. There are few of them, and no list is made.
        long main = DrawOrder(_effect.SortOrder, _effect.Layer);
        for (long? order = NextOrder(long.MinValue, main); order is { } current; order = NextOrder(current, main))
        {
            if (current == main)
            {
                DrawMain(graphicsDevice);
            }

            for (int index = 0; index < _effect.Veils.Count; index++)
            {
                ScreenVeil veil = _effect.Veils[index];
                if (DrawOrder(veil.SortOrder, veil.Layer) == current && veil.TryGetDrawColor(out Color color))
                {
                    DrawVeil(graphicsDevice, color, veil.Blend);
                }
            }
        }
    }

    // After every order that can be asked: a veil above the interface draws last.
    private static long DrawOrder(int? sortOrder, ScreenEffectLayer layer)
        => sortOrder ?? (layer == ScreenEffectLayer.AboveUI ? long.MaxValue : ScreenLayerOrder.Veil);

    private long? NextOrder(long after, long main)
    {
        long? next = main > after ? main : null;
        for (int index = 0; index < _effect.Veils.Count; index++)
        {
            long order = DrawOrder(_effect.Veils[index].SortOrder, _effect.Veils[index].Layer);
            if (order > after && (next == null || order < next))
            {
                next = order;
            }
        }

        return next;
    }

    private void DrawVeil(GraphicsDevice graphicsDevice, Color color, SpriteBlendMode blend)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        EnsureResources(graphicsDevice);
        var viewport = graphicsDevice.Viewport;
        using var guard = new GraphicsStateGuard(graphicsDevice);
        DrawPixel(new Rectangle(0, 0, viewport.Width, viewport.Height), color, blend);
        DrawCount++;
    }

    private void EnsureResources(GraphicsDevice graphicsDevice)
    {
        if (_spriteBatch == null)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1, false, SurfaceFormat.Color);
            _pixel.SetData(new[] { Color.White });
        }
    }

    private void DrawPixel(Rectangle area, Color color, SpriteBlendMode blend)
    {
        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            GetBlendState(blend),
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone);
        _spriteBatch.Draw(_pixel, area, color);
        _spriteBatch.End();
    }

    private void DrawMain(GraphicsDevice graphicsDevice)
    {
        if (!ShouldDraw(_effect))
        {
            return;
        }

        // A veil through a mask needs its texture and the mask effect (ADR-0343); without them nothing is drawn.
        var mask = _effect.Mask;
        if (mask != null && (mask.Texture == null || mask.Texture.IsDisposed || _content == null))
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(graphicsDevice);

        // The size comes from the viewport bound at this moment: with shadows on, the bound target is an intermediate one.
        var viewport = graphicsDevice.Viewport;
        if (!_effect.GetCoveredArea(viewport.Width, viewport.Height, out var x, out var y, out var width, out var height))
        {
            return;
        }

        EnsureResources(graphicsDevice);
        using var guard = new GraphicsStateGuard(graphicsDevice);

        if (mask != null)
        {
            DrawThroughMask(mask, new Rectangle(x, y, width, height));
            DrawCount++;
            return;
        }

        DrawPixel(new Rectangle(x, y, width, height), new Color(_effect.R, _effect.G, _effect.B, _effect.A), _effect.Blend);
        DrawCount++;
    }

    // ADR-0343: the source of the mask stretched over the viewport, the mask effect computing the cover of each pixel.
    private void DrawThroughMask(ScreenTransitionMask mask, Rectangle area)
    {
        if (_maskEffect == null)
        {
            _maskEffect = _content.Load<Effect>(BuiltInShaderCatalog.ScreenTransitionMaskContentName).Clone();
            _maskEffect.CurrentTechnique = _maskEffect.Techniques[BuiltInShaderCatalog.ScreenTransitionMaskSpriteBatchTechnique];
        }

        _maskEffect.Parameters["Coverage"].SetValue(_effect.Coverage);
        _maskEffect.Parameters["Softness"].SetValue(_effect.MaskSoftness);
        _maskEffect.Parameters["Invert"].SetValue(_effect.MaskInvert ? 1f : 0f);
        _maskEffect.Parameters["ColorCover"].SetValue(Framework.Application.Components.SpriteRendererComponent.ScalesColorByCover(_effect.Blend) ? 1f : 0f);

        _spriteBatch.Begin(
            SpriteSortMode.Immediate,
            GetBlendState(_effect.Blend),
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            _maskEffect);
        _spriteBatch.Draw(mask.Texture, area, mask.Source, new Color(_effect.R, _effect.G, _effect.B, _effect.A));
        _spriteBatch.End();
    }

    public void Dispose()
    {
        _spriteBatch?.Dispose();
        _spriteBatch = null;
        _pixel?.Dispose();
        _pixel = null;
        _maskEffect?.Dispose();
        _maskEffect = null;
    }
}
