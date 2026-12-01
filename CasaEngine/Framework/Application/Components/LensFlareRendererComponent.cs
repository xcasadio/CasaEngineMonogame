using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TextureAsset = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Framework.Application.Components;

/// <summary>
/// Draws the <see cref="LensFlareComponent"/>s registered with it (ADR-0186): additive sprites laid out by
/// <see cref="LensFlareLayout"/>, after the tone curve and before the interface in the linear HDR pipeline
/// (<see cref="IPostTonemapRenderer"/>), in the usual renderer loop in the legacy one. A component registers in its
/// <c>OnEnable</c> and leaves in its <c>OnDisable</c> (ADR-0180, ADR-0182), so every registered component is active; at the
/// flush the renderer draws those whose world is the world of the view being rendered (<see cref="BeginView"/>) and whose
/// entity is visible in the hierarchy. No occlusion.
/// </summary>
public sealed class LensFlareRendererComponent : DrawableGameComponent, IViewFlushableRenderer, IPostTonemapRenderer
{
    private readonly CasaEngineGame _casaEngineGame;
    private readonly List<LensFlareComponent> _registered = new();
    private readonly List<LensFlareSprite> _componentSprites = new();
    private readonly List<LensFlareSprite> _sprites = new();
    private readonly Dictionary<Guid, AssetHandle<TextureAsset>> _textureHandles = new();
    private SpriteBatch _spriteBatch;
    private Scene.World.World _viewWorld;

    public LensFlareRendererComponent(Game game) : base(game)
    {
        ArgumentNullException.ThrowIfNull(game);

        _casaEngineGame = game as CasaEngineGame;
        game.Components.Add(this);
        UpdateOrder = (int)ComponentUpdateOrder.Renderer2dComponent;
        DrawOrder = (int)ComponentDrawOrder.Renderer2dComponent;
    }

    /// <summary>The components registered with this renderer, in registration order.</summary>
    public IReadOnlyList<LensFlareComponent> RegisteredComponents => _registered;

    /// <summary>
    /// Test seam: resolves a texture asset identifier to a texture instead of the asset manager of the game; null when the
    /// texture is not found.
    /// </summary>
    internal Func<Guid, Texture2D> TextureResolver { get; set; }

    internal void Register(LensFlareComponent component)
    {
        System.Diagnostics.Debug.Assert(!_registered.Contains(component), "A lens flare component registered twice (ADR-0180 alternates the pair).");
        _registered.Add(component);
    }

    internal void Unregister(LensFlareComponent component)
    {
        _registered.Remove(component);
    }

    /// <summary>Notes the world of the view about to be rendered; <see cref="CasaEngineGame"/> calls it before each view.</summary>
    public void BeginView(RenderView view)
    {
        _viewWorld = view?.World;
    }

    /// <summary>Draws nothing: the flares are drawn when the render pipeline flushes the view.</summary>
    public override void Draw(GameTime gameTime)
    {
    }

    /// <inheritdoc/>
    public void Flush(in RenderFrame frame, RenderStats stats = null)
    {
        DrawRegistered(in frame);
    }

    /// <inheritdoc/>
    public void FlushPostTonemap(in RenderFrame frame, RenderStats stats = null)
    {
        DrawRegistered(in frame);
    }

    private void DrawRegistered(in RenderFrame frame)
    {
        // Nothing to draw for this view: the device is not touched.
        if (CollectSprites(in frame) == 0)
        {
            return;
        }

        GraphicsDevice device = GraphicsDevice;
        BlendState blendState = device.BlendState;
        DepthStencilState depthStencilState = device.DepthStencilState;
        RasterizerState rasterizerState = device.RasterizerState;
        SamplerState samplerState = device.SamplerStates[0];

        // Rectangles are relative to the view: the viewport of the view is bound, and the sprite batch draws in it.
        _spriteBatch ??= new SpriteBatch(device);
        _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);

        for (int i = 0; i < _sprites.Count; i++)
        {
            LensFlareSprite sprite = _sprites[i];
            Texture2D texture = ResolveTexture(sprite.TextureAssetId);

            if (texture != null)
            {
                _spriteBatch.Draw(texture, sprite.Rectangle, sprite.Color);
            }
        }

        _spriteBatch.End();
        _sprites.Clear();

        device.BlendState = blendState;
        device.DepthStencilState = depthStencilState;
        device.RasterizerState = rasterizerState;
        device.SamplerStates[0] = samplerState;
    }

    /// <summary>The sprites of the last <see cref="CollectSprites"/>, for the tests.</summary>
    internal IReadOnlyList<LensFlareSprite> CollectedSprites => _sprites;

    /// <summary>
    /// Lays out, into <see cref="CollectedSprites"/>, the sprites of the registered components drawn for the view noted by
    /// <see cref="BeginView"/>: those of its world, whose entity is visible in the hierarchy and whose intensity is
    /// positive. Touches no device. Returns the number of sprites.
    /// </summary>
    internal int CollectSprites(in RenderFrame frame)
    {
        _sprites.Clear();

        if (_registered.Count == 0 || _viewWorld == null)
        {
            return 0;
        }

        int width = frame.ViewportRect.Width;
        int height = frame.ViewportRect.Height;

        for (int i = 0; i < _registered.Count; i++)
        {
            LensFlareComponent component = _registered[i];
            var owner = component.Owner;

            if (owner == null
                || !ReferenceEquals(owner.World, _viewWorld)
                || !owner.IsVisibleInHierarchy
                || component.Intensity <= 0f
                || component.Elements.Count == 0)
            {
                continue;
            }

            Vector3 source = component.WorldMatrixWithScale.Translation;

            if (component.CameraRelative)
            {
                source += frame.CameraPosition;
            }

            if (!LensFlareLayout.TryComputeSourcePoint(source, frame.ViewProjection, width, height, out Point point))
            {
                continue;
            }

            LensFlareLayout.Compute(point, width, height, component.Size, component.EdgeFadeStart, component.Intensity, component.Elements, _componentSprites);

            for (int j = 0; j < _componentSprites.Count; j++)
            {
                _sprites.Add(_componentSprites[j]);
            }
        }

        return _sprites.Count;
    }

    private Texture2D ResolveTexture(Guid textureAssetId)
    {
        if (TextureResolver != null)
        {
            return TextureResolver(textureAssetId);
        }

        if (!_textureHandles.TryGetValue(textureAssetId, out AssetHandle<TextureAsset> handle))
        {
            // Held for the renderer's life, released in Dispose: the policy of ParticleRendererComponent (ADR-0037).
            handle = TryAcquireTexture(textureAssetId);
            _textureHandles[textureAssetId] = handle;

            if (handle?.Asset.Resource == null)
            {
                Logs.WriteWarning($"Lens flare: the texture asset {textureAssetId} cannot be loaded; its elements are not drawn.");
            }
        }

        return handle?.Asset.Resource;
    }

    private AssetHandle<TextureAsset> TryAcquireTexture(Guid textureAssetId)
    {
        if (textureAssetId == Guid.Empty || _casaEngineGame?.AssetContentManager == null)
        {
            return null;
        }

        AssetHandle<TextureAsset> handle = null;
        try
        {
            handle = _casaEngineGame.AssetContentManager.Acquire<TextureAsset>(textureAssetId);
            handle.Asset.Load(_casaEngineGame.AssetContentManager);
            return handle;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            handle?.Dispose();
            return null;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _spriteBatch?.Dispose();
            _spriteBatch = null;

            foreach (AssetHandle<TextureAsset> handle in _textureHandles.Values)
            {
                handle?.Dispose();
            }

            _textureHandles.Clear();
            _registered.Clear();

            lock (this)
            {
                Game.RemoveGameComponent<LensFlareRendererComponent>();
            }
        }

        base.Dispose(disposing);
    }
}
