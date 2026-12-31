using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering.CellularLayers;
using CasaEngine.Framework.Rendering.Depth;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CasaEngineTexture = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Framework.Application.Components;

/// <summary>
/// Drives <see cref="CellularLayers.CellularLayerService"/> from the game loop: resolves the service's
/// per-<c>PalDex</c> tile-sheet texture ids into <see cref="Texture2D"/>s, advances the pending frame
/// and submits every visible cell through <see cref="SpriteRendererComponent"/>. Same house pattern as
/// <see cref="ScrollingLayerComponent"/> - a parallel sibling, not an extension of it
/// (docs/engine/cellular-layers.md, plan-e9d-mode-cellulaire.md D3).
///
/// <see cref="Update"/> advances the pending frame and <see cref="Draw"/> submits it, so a cell is queued once per drawn frame
/// however many updates ran before it (ADR-0581). The draw order puts it before the views are drawn.
/// </summary>
public class CellularLayerComponent : DrawableGameComponent
{
    private readonly CasaEngineGame _game;
    private Texture2D[][] _layerSheets = System.Array.Empty<Texture2D[]>();
    private readonly System.Collections.Generic.List<AssetHandle<CasaEngineTexture>> _layerTextureHandles = new();
    private int _resolvedLayersVersion = -1;
    private bool _isDisposed;

    public CellularLayerComponent(Game game) : base(game)
    {
        ArgumentNullException.ThrowIfNull(game);

        _game = game as CasaEngineGame;
        Service = new CellularLayerService();

        UpdateOrder = (int)ComponentUpdateOrder.CellularLayers;
        DrawOrder = (int)ComponentDrawOrder.DebugManager; // before the views are drawn
        game.Components.Add(this);
    }

    /// <summary>Layer/cell definitions, per-tick state and the frame push contract.</summary>
    public CellularLayerService Service { get; }

    /// <summary>
    /// ADR-0050: the source of the next value of the C library <c>rand()</c> of the original (0 to 0x7FFF;
    /// <c>0x80081E6C</c>, <c>s = s * 0x41C64E6D + 0x3039</c>, result <c>(s >> 16) &amp; 0x7FFF</c>) for
    /// <see cref="CellularCellType.FallRespawn"/>'s respawn, which divides it by 102 to get the new
    /// abscissa. The game DLL owns that generator and this engine-side component does not have access to
    /// it. The consuming DLL must set this to its copy of the generator before any <see cref="CellularCellType.FallRespawn"/> layer's cell can
    /// actually respawn - <see cref="Service"/>'s <see cref="CellularLayerService.Advance"/> only calls
    /// this delegate lazily, on the tick a respawn actually happens, so a world with no
    /// <see cref="CellularCellType.FallRespawn"/> cells never reaches the default below.
    ///
    /// The default warns ONCE and returns 0 rather than throwing: this runs on the per-frame render
    /// path, where the engine's rules forbid both throwing and logging every frame. An unwired
    /// stream is a wiring mistake, not a data error - it is reported, and the affected cells respawn
    /// at abscissa 0 instead of taking the whole frame down.
    /// </summary>
    public System.Func<uint> RandomSource { get; set; } = WarnOnceAndReturnZero;

    /// <summary>Forgets the generator of the game, which may live in an assembly the editor reloads.</summary>
    internal void ResetRandomSource() => RandomSource = WarnOnceAndReturnZero;

    private static bool _warnedAboutUnwiredRandomSource;

    private static uint WarnOnceAndReturnZero()
    {
        if (!_warnedAboutUnwiredRandomSource)
        {
            _warnedAboutUnwiredRandomSource = true;
            Logs.WriteWarning(
                "CellularLayerComponent.RandomSource is not wired: FallRespawn cells will respawn at "
                + "abscissa 0. ADR-0050 requires this to yield the next C library rand() value of the game.");
        }

        return 0u;
    }

    public override void Update(GameTime gameTime)
    {
        if (_resolvedLayersVersion != Service.LayersVersion)
        {
            ResolveTextures(LoadTexture);
            _resolvedLayersVersion = Service.LayersVersion;
        }

        if (Service.HasPendingFrame)
        {
            Service.Advance(RandomSource);
        }

        base.Update(gameTime);
    }

    public override void Draw(GameTime gameTime)
    {
        if (Service.FramesPushed > 0 && _game?.SpriteRendererComponent != null)
        {
            var scissorRectangle = ResolveScissorRectangle();
            Submit(_game.SpriteRendererComponent, Service.CameraTarget, scissorRectangle);
        }

        base.Draw(gameTime);
    }

    /// <summary>
    /// Resolves every current layer's per-<c>PalDex</c> tile-sheet textures through
    /// <paramref name="loader"/> (production: <c>AssetContentManager.Load&lt;Texture&gt;</c> +
    /// <c>.Load(acm)</c> + <c>.Resource</c>). A null/empty id resolves to a null texture directly
    /// without calling <paramref name="loader"/>; a texture that fails to load is logged and skipped -
    /// any cell referencing it is simply not drawn (no partial-array fallback chain: unlike the sibling
    /// mechanism's V-animation frames, a cellular layer's sheets are independent per <c>PalDex</c>, not
    /// an ordered sequence). Called by <see cref="Update"/> whenever <see cref="CellularLayerService.LayersVersion"/>
    /// changes - never per frame - and explicitly resets every layer's per-tick runtime state at that
    /// same occasion (<see cref="CellularLayerService.ResetLayerRuntimeState"/>, same D-E9b-7 rationale
    /// as the sibling mechanism).
    /// </summary>
    public void ResolveTextures(System.Func<System.Guid, Texture2D> loader)
    {
        // ADR-0037: this only runs on a layers-version change (never per frame, see the class doc), so
        // releasing the previous resolve's handles here and re-acquiring below is not a hot-path cost.
        ReleaseLayerTextureHandles();

        var layerCount = Service.LayerCount;
        var layerSheets = new Texture2D[layerCount][];

        for (var i = 0; i < layerCount; i++)
        {
            var definition = Service.GetLayerDefinition(i);
            var sheetIds = definition.SheetTextureAssetIds ?? System.Array.Empty<System.Guid>();
            var sheets = new Texture2D[sheetIds.Length];

            for (var s = 0; s < sheetIds.Length; s++)
            {
                var id = sheetIds[s];
                if (id == System.Guid.Empty)
                {
                    continue;
                }

                Texture2D texture = null;
                var reason = "the loader returned no texture";
                try
                {
                    texture = loader(id);
                }
                catch (System.Exception exception)
                {
                    reason = exception.Message;
                }

                if (texture == null)
                {
                    Logs.WriteWarning(
                        $"CellularLayerComponent: layer index {i} (LayerId {definition.LayerId}) sheet "
                        + $"PalDex {s} texture '{id}' failed to load ({reason}); cells using it are skipped.");
                    continue;
                }

                sheets[s] = texture;
            }

            layerSheets[i] = sheets;
        }

        _layerSheets = layerSheets;
        Service.ResetLayerRuntimeState();
    }

    private Texture2D LoadTexture(System.Guid id)
    {
        if (_game == null)
        {
            return null;
        }

        var handle = _game.AssetContentManager.Acquire<CasaEngineTexture>(id);
        _layerTextureHandles.Add(handle);
        handle.Asset.Load(_game.AssetContentManager);
        return handle.Asset.Resource;
    }

    private void ReleaseLayerTextureHandles()
    {
        for (var i = 0; i < _layerTextureHandles.Count; i++)
        {
            _layerTextureHandles[i].Dispose();
        }

        _layerTextureHandles.Clear();
    }

    /// <summary>
    /// Submits every visible cell of every layer, through the scissor-explicit keyed <c>DrawSprite</c>
    /// overload - never the device's current scissor rectangle, so this method never touches
    /// <see cref="GraphicsDevice"/> and is exercisable headless. Skips a cell whose
    /// <see cref="CellularCellState.ShouldDraw"/> is false (<see cref="CellularCellType.ScriptTrack"/>,
    /// or a <see cref="CellularCellType.WaveX"/> cell reached while the map's <c>WaveLut</c> was empty)
    /// and a cell whose <c>PalDex</c> sheet failed to resolve. Submits nothing if
    /// <see cref="CellularLayerService.FramesPushed"/> is still 0.
    /// </summary>
    public void Submit(SpriteRendererComponent renderer, Vector3 cameraTarget, Rectangle scissorRectangle)
    {
        if (renderer == null || Service.FramesPushed == 0)
        {
            return;
        }

        var halfWidth = CellularLayerService.ScreenWidth / 2f;
        var halfHeight = CellularLayerService.ScreenHeight / 2f;
        var configuration = Service.Configuration;

        for (var i = 0; i < Service.LayerCount; i++)
        {
            if (!Service.IsLayerActive(i) || !Service.TryGetLayerState(i, out var layerState))
            {
                continue;
            }

            var definition = Service.GetLayerDefinition(i);
            var sheets = i < _layerSheets.Length ? _layerSheets[i] : System.Array.Empty<Texture2D>();

            // D6: the render pass is derived from Ground, exactly like the DLL already routes the
            // sibling mechanism's own layers (AlundraBackdropStage.BuildDefinitions).
            var pass = definition.Ground ? RenderPass2D.Effects : RenderPass2D.Background;
            var layerZ = pass == RenderPass2D.Background
                ? cameraTarget.Z - configuration.BackgroundDepth
                : cameraTarget.Z;

            var cellCount = Service.GetCellCount(i);
            for (var c = 0; c < cellCount; c++)
            {
                if (!Service.TryGetCellState(i, c, out var cellState) || !cellState.ShouldDraw)
                {
                    continue;
                }

                var cellDefinition = definition.Cells[c];

                // The original inserts each cell at the head of the same ordering-table slot, so cell 0 ends up drawn
                // last, on top: one key per cell, the offset falling with the index (ADR-0052). The offset follows the
                // cell index, not the submission count, and the layer-level fields still compare first.
                var sortKey = new RenderSortKey2D((int)pass, definition.SortingLayer, definition.OrderInLayer, 0, 0, -c, definition.LayerId);
                var sheet = cellDefinition.PalDex < sheets.Length ? sheets[cellDefinition.PalDex] : null;
                if (sheet == null)
                {
                    continue;
                }

                var v = CellularLayerService.ComputeSourceV(cellDefinition.V0, layerState.Phase);
                var width = cellDefinition.U1 - cellDefinition.U0 + 1;
                var height = cellDefinition.V1 - cellDefinition.V0 + 1;
                var sourceRectangle = new Rectangle(cellDefinition.U0, v, width, height);

                var worldPosition = new Vector2(
                    cameraTarget.X + (cellState.DrawX - halfWidth),
                    cameraTarget.Y + (halfHeight - cellState.DrawY));

                if (definition.PsxSemiTransparency != SpritePsxSemiTransparency.None)
                {
                    renderer.DrawSprite(
                        sheet,
                        sourceRectangle,
                        Point.Zero,
                        worldPosition,
                        0f,
                        Vector2.One,
                        definition.Tint,
                        layerZ,
                        sortKey,
                        SpriteEffects.None,
                        scissorRectangle,
                        definition.PsxSemiTransparency);
                    continue;
                }

                renderer.DrawSprite(
                    sheet,
                    sourceRectangle,
                    Point.Zero,
                    worldPosition,
                    0f,
                    Vector2.One,
                    definition.Tint,
                    layerZ,
                    sortKey,
                    SpriteEffects.None,
                    scissorRectangle,
                    definition.Blend);
            }
        }
    }

    private Rectangle ResolveScissorRectangle()
    {
        GraphicsDevice graphicsDevice;
        try
        {
            // Same guard as ScrollingLayerComponent/ScreenEffectComponent: a headless/partially
            // constructed Game can throw from the GraphicsDevice getter itself rather than returning
            // null - either way, no device means fall back to the pixel-size rectangle below.
            graphicsDevice = _game?.GraphicsDevice;
        }
        catch (System.Exception)
        {
            graphicsDevice = null;
        }

        if (graphicsDevice != null)
        {
            return graphicsDevice.ScissorRectangle;
        }

        var width = _game?.ScreenSizeWidth ?? 0;
        var height = _game?.ScreenSizeHeight ?? 0;
        return new Rectangle(0, 0, width, height);
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            if (disposing && !_isDisposed)
            {
                ReleaseLayerTextureHandles();
                _isDisposed = true;
            }
        }
        finally
        {
            base.Dispose(disposing);
        }
    }
}
