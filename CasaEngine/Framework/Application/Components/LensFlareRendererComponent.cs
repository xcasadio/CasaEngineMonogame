using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TextureAsset = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Framework.Application.Components;

/// <summary>
/// Draws the <see cref="LensFlareComponent"/>s registered with it (ADR-0261): additive sprites laid out by
/// <see cref="LensFlareLayout"/>, after the tone curve and before the interface in the linear HDR pipeline
/// (<see cref="IPostTonemapRenderer"/>), in the usual renderer loop in the legacy one. A component registers in its
/// <c>OnEnable</c> and leaves in its <c>OnDisable</c> (ADR-0255, ADR-0257), so every registered component is active; at the
/// flush the renderer draws those whose world is the world of the view being rendered (<see cref="BeginView"/>) and whose
/// entity is visible in the hierarchy.
/// <para>
/// A component whose <see cref="LensFlareComponent.Occlusion"/> is set is occluded by the scene (ADR-0262): at the slot of
/// the renderer, with the depth of the scene bound, <see cref="QuerySceneDepth"/> draws a small square at the source, with
/// the depth test and no output, inside an occlusion query; the share of its pixels that pass is read a frame or two later,
/// never waited for, and multiplies the intensity of the flare after a fade advanced in <see cref="Update"/>. In the
/// linear pipeline <see cref="DefaultViewPipeline"/> calls <see cref="QuerySceneDepth"/> in place of the flush it skips; in
/// the legacy one <see cref="Flush"/> issues the queries before it draws. The Reach profile has no occlusion query and is
/// not handled: the first query of a flare that enables the occlusion throws there (ADR-0262).
/// </para>
/// </summary>
public sealed class LensFlareRendererComponent : DrawableGameComponent, IViewFlushableRenderer, IPostTonemapRenderer, ISceneDepthQueryRenderer
{
    /// <summary>The measure of the occlusion of one flare in one view.</summary>
    private sealed class OcclusionPair
    {
        public OcclusionPair(LensFlareComponent component, RenderView view)
        {
            Component = component;
            View = view;
        }

        public LensFlareComponent Component { get; }

        public RenderView View { get; }

        public LensFlareOcclusionState State { get; } = new();
    }

    // Blind test: no colour written; the depth state is DepthRead (test less or equal, no depth written).
    private static readonly BlendState QueryBlendState = new() { ColorWriteChannels = ColorWriteChannels.None };

    private readonly CasaEngineGame _casaEngineGame;
    private readonly List<LensFlareComponent> _registered = new();
    private readonly List<OcclusionPair> _occlusionPairs = new();
    private readonly VertexPositionColor[] _queryVertices = new VertexPositionColor[6];
    private readonly Func<IVisibilityQuery> _createQuery;
    private readonly List<LensFlareSprite> _componentSprites = new();
    private readonly List<LensFlareSprite> _sprites = new();
    private readonly Dictionary<Guid, AssetHandle<TextureAsset>> _textureHandles = new();
    private SpriteBatch _spriteBatch;
    private Effect _queryEffect;
    private bool _ownsQueryEffect;
    private Scene.World.World _viewWorld;
    private RenderView _view;

    public LensFlareRendererComponent(Game game) : base(game)
    {
        ArgumentNullException.ThrowIfNull(game);

        _createQuery = CreateQuery;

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

    /// <summary>Test seam: creates the queries of the occlusion instead of the <see cref="OcclusionQuery"/> of the device.</summary>
    internal Func<IVisibilityQuery> QueryFactory { get; set; }

    /// <summary>
    /// Test seam: the effect that draws the test square (a transformation by <c>WorldViewProj</c>, vertices with a position and
    /// a colour), instead of the clone of <c>DebugPrimitiveColor</c> that <see cref="LoadContent"/> takes. The caller owns it.
    /// </summary>
    internal Effect QueryEffect
    {
        set
        {
            if (_ownsQueryEffect)
            {
                _queryEffect?.Dispose();
                _ownsQueryEffect = false;
            }

            _queryEffect = value;
        }
    }

    /// <summary>Takes the effect of the test square: the debug primitive effect of the engine, no shader of its own (ADR-0262).</summary>
    protected override void LoadContent()
    {
        EnsureQueryEffect();
        base.LoadContent();
    }

    private void EnsureQueryEffect()
    {
        if (_queryEffect == null)
        {
            _queryEffect = Game.Content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName).Clone();
            _ownsQueryEffect = true;
        }
    }

    private IVisibilityQuery CreateQuery()
    {
        return QueryFactory != null ? QueryFactory() : new GpuVisibilityQuery(GraphicsDevice);
    }

    internal void Register(LensFlareComponent component)
    {
        System.Diagnostics.Debug.Assert(!_registered.Contains(component), "A lens flare component registered twice (ADR-0255 alternates the pair).");
        _registered.Add(component);
    }

    internal void Unregister(LensFlareComponent component)
    {
        _registered.Remove(component);
        RemovePairs(component);
    }

    private void RemovePairs(LensFlareComponent component)
    {
        for (int i = _occlusionPairs.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_occlusionPairs[i].Component, component))
            {
                _occlusionPairs[i].State.Dispose();
                _occlusionPairs.RemoveAt(i);
            }
        }
    }

    /// <summary>Notes the world of the view about to be rendered; <see cref="CasaEngineGame"/> calls it before each view.</summary>
    public void BeginView(RenderView view)
    {
        _view = view;
        _viewWorld = view?.World;
    }

    /// <summary>The measures of the occlusion kept, one per (component, view) pair measured, for the tests.</summary>
    internal int OcclusionStateCount => _occlusionPairs.Count;

    /// <summary>The state of the occlusion of <paramref name="component"/> in <paramref name="view"/>; null when it was never measured.</summary>
    internal LensFlareOcclusionState GetOcclusionState(LensFlareComponent component, RenderView view)
    {
        return FindPair(component, view)?.State;
    }

    private OcclusionPair FindPair(LensFlareComponent component, RenderView view)
    {
        for (int i = 0; i < _occlusionPairs.Count; i++)
        {
            OcclusionPair pair = _occlusionPairs[i];
            if (ReferenceEquals(pair.Component, component) && ReferenceEquals(pair.View, view))
            {
                return pair;
            }
        }

        return null;
    }

    /// <summary>Advances the fade of the visibility of every measured flare, by the time of the frame.</summary>
    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        float elapsedSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;

        for (int i = 0; i < _occlusionPairs.Count; i++)
        {
            OcclusionPair pair = _occlusionPairs[i];
            pair.State.Advance(elapsedSeconds, pair.Component.OcclusionFadeSpeed);
        }
    }

    /// <inheritdoc/>
    public void QuerySceneDepth(RenderView view, in RenderFrame frame)
    {
        if (view == null)
        {
            return;
        }

        for (int i = 0; i < _occlusionPairs.Count; i++)
        {
            if (ReferenceEquals(_occlusionPairs[i].View, view))
            {
                _occlusionPairs[i].State.CollectResults();
            }
        }

        int width = frame.ViewportRect.Width;
        int height = frame.ViewportRect.Height;

        DepthWarpView warp = DepthWarpView.Create(in frame);

        for (int i = 0; i < _registered.Count; i++)
        {
            LensFlareComponent component = _registered[i];
            var owner = component.Owner;

            if (!component.Occlusion)
            {
                // Switched off: the measure goes, so that switching it on again waits for a new first result.
                if (_occlusionPairs.Count > 0)
                {
                    RemovePairs(component);
                }

                continue;
            }

            if (owner == null
                || !ReferenceEquals(owner.World, view.World)
                || !owner.IsDrawnVisibleInHierarchy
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

            // The scene is drawn warped (ADR-0322): the source is placed, and its depth tested, where the warp puts it.
            source = DepthWarp.Apply(source, in warp);

            if (!LensFlareLayout.TryComputeSourcePoint(source, frame.ViewProjection, width, height, out Point point))
            {
                continue;
            }

            int side = LensFlareOcclusion.ComputeSide(component.Size, component.OcclusionSize, width);
            Rectangle square = LensFlareOcclusion.ComputeSquare(point, side, width, height);

            // Entirely outside the view: no query, the last visibility is kept.
            if (square.IsEmpty)
            {
                continue;
            }

            OcclusionPair pair = FindPair(component, view);

            if (pair == null)
            {
                pair = new OcclusionPair(component, view);
                _occlusionPairs.Add(pair);
            }

            // Both queries pending: none this frame, the last visibility is kept.
            if (!pair.State.TryBegin(_createQuery, square.Width * square.Height))
            {
                continue;
            }

            try
            {
                DrawQuerySquare(square, width, height, LensFlareOcclusion.ComputeDepth(source, frame.ViewProjection));
            }
            finally
            {
                pair.State.End();
            }
        }
    }

    /// <summary>
    /// Draws the square, in clip space of the bound viewport, at <paramref name="depth"/>: no colour, no depth written, the
    /// depth test of the scene. The states of the device are given back.
    /// </summary>
    private void DrawQuerySquare(Rectangle square, int viewportWidth, int viewportHeight, float depth)
    {
        GraphicsDevice device = GraphicsDevice;
        BlendState blendState = device.BlendState;
        DepthStencilState depthStencilState = device.DepthStencilState;
        RasterizerState rasterizerState = device.RasterizerState;

        float left = square.Left / (float)viewportWidth * 2f - 1f;
        float right = square.Right / (float)viewportWidth * 2f - 1f;
        float top = 1f - square.Top / (float)viewportHeight * 2f;
        float bottom = 1f - square.Bottom / (float)viewportHeight * 2f;

        _queryVertices[0] = new VertexPositionColor(new Vector3(left, top, depth), Color.White);
        _queryVertices[1] = new VertexPositionColor(new Vector3(right, top, depth), Color.White);
        _queryVertices[2] = new VertexPositionColor(new Vector3(right, bottom, depth), Color.White);
        _queryVertices[3] = new VertexPositionColor(new Vector3(left, top, depth), Color.White);
        _queryVertices[4] = new VertexPositionColor(new Vector3(right, bottom, depth), Color.White);
        _queryVertices[5] = new VertexPositionColor(new Vector3(left, bottom, depth), Color.White);

        // The vertices are in clip space: the transformation is the identity.
        EnsureQueryEffect();
        _queryEffect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(Matrix.Identity);

        try
        {
            device.BlendState = QueryBlendState;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullNone;
            _queryEffect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, _queryVertices, 0, 2);
        }
        finally
        {
            device.BlendState = blendState;
            device.DepthStencilState = depthStencilState;
            device.RasterizerState = rasterizerState;
        }
    }

    /// <summary>Draws nothing: the flares are drawn when the render pipeline flushes the view.</summary>
    public override void Draw(GameTime gameTime)
    {
    }

    /// <inheritdoc/>
    public void Flush(in RenderFrame frame, RenderStats stats = null)
    {
        // The legacy pipeline: this slot has the depth of the scene bound, the queries are issued before the drawing.
        QuerySceneDepth(_view, in frame);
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

        DepthWarpView warp = DepthWarpView.Create(in frame);

        for (int i = 0; i < _registered.Count; i++)
        {
            LensFlareComponent component = _registered[i];
            var owner = component.Owner;

            if (owner == null
                || !ReferenceEquals(owner.World, _viewWorld)
                || !owner.IsDrawnVisibleInHierarchy
                || component.Intensity <= 0f
                || component.Elements.Count == 0)
            {
                continue;
            }

            float intensity = component.Intensity;

            if (component.Occlusion)
            {
                // Nothing is drawn before the first result.
                LensFlareOcclusionState state = FindPair(component, _view)?.State;

                if (state == null || !state.HasResult)
                {
                    continue;
                }

                intensity *= state.Visibility;
            }

            Vector3 source = component.WorldMatrixWithScale.Translation;

            if (component.CameraRelative)
            {
                source += frame.CameraPosition;
            }

            source = DepthWarp.Apply(source, in warp);

            if (!LensFlareLayout.TryComputeSourcePoint(source, frame.ViewProjection, width, height, out Point point))
            {
                continue;
            }

            LensFlareLayout.Compute(point, width, height, component.Size, component.EdgeFadeStart, intensity, component.Elements, _componentSprites);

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

            if (_ownsQueryEffect)
            {
                _queryEffect?.Dispose();
            }

            _queryEffect = null;

            for (int i = 0; i < _occlusionPairs.Count; i++)
            {
                _occlusionPairs[i].State.Dispose();
            }

            _occlusionPairs.Clear();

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
