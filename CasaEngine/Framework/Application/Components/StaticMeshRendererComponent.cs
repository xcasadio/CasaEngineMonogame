using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering.Models;

using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components;

public class StaticMeshRendererComponent : DrawableGameComponent, IViewFlushableRenderer, IIsolatedSubmissions
{
    private List<MeshInfo> _meshInfos = new();
    private List<MeshInfo> _backgroundMeshes = new();
    // Meshes the camera does not see, drawn in the shadow map only: they never enter the colour, depth or transparent lists.
    private List<ShadowCasterInfo> _shadowCasters = new();
    private readonly List<RenderItem> _shadowCasterItems = new();

    // The pending submissions while an off-screen capture draws (ADR-0413); empty lists otherwise.
    private List<MeshInfo> _asideMeshInfos = new();
    private List<MeshInfo> _asideBackgroundMeshes = new();
    private List<ShadowCasterInfo> _asideShadowCasters = new();
    private bool _submissionsIsolated;
    private BackgroundMeshPass _backgroundPass;
    private readonly RenderSubmissionOrder _submissionOrder;
    internal ViewTransparentQueue ViewTransparentQueue { get; set; }
    private Effect _effect;
    private Effect _skyEffect;
    private ShaderWrapper _legacyShaderWrapper;
    private ShaderWrapper _unlitShaderWrapper;
    private ShaderWrapper _pbrShaderWrapper;
    private ShaderWrapper _shadowDepthShaderWrapper;
    private ShaderWrapper _sceneDepthShaderWrapper;
    private SkyCubemapRenderer _skyRenderer;
    private MaterialCache _materialCache;

    // Phase 4 — per-frame caches that minimise redundant state/shader changes
    private readonly RenderStateCache _stateCache   = new();
    private readonly ShaderBindCache  _shaderCache  = new();
    private readonly List<RenderItem> _renderItems  = new();
    private readonly RenderItemOrder _order = new();

    // Phase 7 — shader variant system
    private ShaderManager         _shaderManager;
    private ShaderVariantLibrary  _variantLibrary;
    private RenderShaderSelector  _shaderSelector;

    // Phase 9 — hardware instancing
    private InstanceBatcher _instanceBatcher;

    // Phase 9 — per-frame instancing containers, cached to avoid Draw-path allocations.
    // Groups are keyed by object identity (VertexBuffer + Material + receive-shadows); the
    // group lists are pooled and reused each frame instead of being reallocated.
    // ADR-0324, ADR-0436: the texture coordinate transform and the tint of the render group are part of the key, so the items of a
    // group share those bound for the batch.
    private readonly Dictionary<(VertexBuffer, MaterialBase, bool, MaterialUvTransform, RenderGroupTint), List<RenderItem>> _instanceGroups = new();
    private readonly List<List<RenderItem>> _instanceListPool = new();
    private int _instanceListPoolUsed;

    // Phase 10 — forward render pipeline
    private readonly ForwardRenderPipeline _pipeline = new();
    private readonly ForwardShadowResources _shadowResources = new();

    /// <summary>
    /// Fallback lighting used only when a caller flushes the renderer without a populated <see cref="RenderFrame.Lighting"/>.
    /// The default instance is intentionally empty so the runtime does not hide missing scene lights behind hardcoded values.
    /// </summary>
    public LightingContext DefaultLighting { get; } = new();

    public ForwardShadowResources ShadowResources => _shadowResources;

    /// <summary>
    /// Registers a callback that is invoked after the shadow pass but before the
    /// opaque pass. Used by the skinned-mesh renderer to inject its shadow casters
    /// into the atlas while static scene geometry has not yet been drawn.
    /// </summary>
    public void RegisterPostShadowCallback(Action<RenderContext> callback)
        => _pipeline.PostShadowPassCallback = callback;

    /// <summary>
    /// The renderer flushed before this one that draws a picture behind the view. When it drew one in the view being flushed, the
    /// sky of the environment is left out. Null (the default) draws the sky as usual.
    /// </summary>
    public ViewBackgroundRendererComponent ViewBackgroundRenderer { get; set; }

    public StaticMeshRendererComponent(Game game) : base(game)
    {
        _submissionOrder = RenderSubmissionOrder.ForGame(game);
        game.Components.Add(this);
        UpdateOrder = (int)ComponentUpdateOrder.MeshComponent;
        DrawOrder = (int)ComponentDrawOrder.MeshComponent;
        DefaultLighting.AmbientColor = Vector3.Zero;
    }

    /// <summary>Enqueue a <see cref="StaticModelMesh"/> sub-mesh for rendering.</summary>
    /// <param name="propertyOverrides">
    /// Optional per-instance parameter overrides applied after the material's Bind() call.
    /// Allows per-entity colour tint, highlight etc. without duplicating the material asset.
    /// </param>
    public void AddMesh(
        StaticModelMesh staticModelMesh,
        Matrix world,
        Matrix worldInvertTranspose,
        MaterialPropertyBlock propertyOverrides = null,
        bool castShadows = true,
        bool receiveShadows = true)
    {
        AddMesh(staticModelMesh, world, worldInvertTranspose, null, propertyOverrides, null, castShadows, receiveShadows);
    }

    public void AddMesh(
        StaticModelMesh staticModelMesh,
        Matrix world,
        Matrix worldInvertTranspose,
        IReadOnlyDictionary<int, MaterialBase> materialOverridesBySlotIndex,
        MaterialPropertyBlock propertyOverrides = null,
        IReadOnlyDictionary<int, MaterialPropertyBlock> propertyOverridesBySlotIndex = null,
        bool castShadows = true,
        bool receiveShadows = true)
    {
        AddMesh(
            staticModelMesh, world, worldInvertTranspose, materialOverridesBySlotIndex, propertyOverrides,
            propertyOverridesBySlotIndex, castShadows, receiveShadows, effectDraw: null);
    }

    /// <summary>
    /// Enqueues a sub-mesh drawn by an effect draw (ADR-0351 P10): when <paramref name="effectDraw"/> is not null, the material of
    /// every slot is replaced by the effect material it keeps for the original one, and <paramref name="propertyOverrides"/> and
    /// <paramref name="propertyOverridesBySlotIndex"/> are not applied.
    /// </summary>
    public void AddMesh(
        StaticModelMesh staticModelMesh,
        Matrix world,
        Matrix worldInvertTranspose,
        IReadOnlyDictionary<int, MaterialBase> materialOverridesBySlotIndex,
        MaterialPropertyBlock propertyOverrides,
        IReadOnlyDictionary<int, MaterialPropertyBlock> propertyOverridesBySlotIndex,
        bool castShadows,
        bool receiveShadows,
        StaticModelEffectDraw effectDraw)
        => AddMesh(staticModelMesh, world, worldInvertTranspose, materialOverridesBySlotIndex, propertyOverrides,
            propertyOverridesBySlotIndex, castShadows, receiveShadows, effectDraw, MeshRenderLayer.Default, 0);

    /// <summary>Enqueue a <see cref="StaticModelMesh"/> sub-mesh for rendering, with the clock of its texture coordinate transform.</summary>
    /// <param name="uvTime">
    /// Time, in seconds, at which the texture coordinate scroll of the materials is evaluated (ADR-0324): the
    /// <see cref="Scene.World.World.ScaledTime"/> of the world that submits the mesh. The other overloads pass 0.
    /// </param>
    /// <param name="uvOffsetOverrides">Optional offsets set by the game per material slot; they replace the animated offset.</param>
    public void AddMesh(
        StaticModelMesh staticModelMesh,
        Matrix world,
        Matrix worldInvertTranspose,
        IReadOnlyDictionary<int, MaterialBase> materialOverridesBySlotIndex,
        MaterialPropertyBlock propertyOverrides,
        IReadOnlyDictionary<int, MaterialPropertyBlock> propertyOverridesBySlotIndex,
        bool castShadows,
        bool receiveShadows,
        double uvTime,
        MaterialUvOffsetOverrides uvOffsetOverrides)
        => AddMesh(staticModelMesh, world, worldInvertTranspose, materialOverridesBySlotIndex, propertyOverrides,
            propertyOverridesBySlotIndex, castShadows, receiveShadows, null, MeshRenderLayer.Default, 0, uvTime, uvOffsetOverrides);

    internal void AddMesh(
        StaticModelMesh staticModelMesh,
        Matrix world,
        Matrix worldInvertTranspose,
        IReadOnlyDictionary<int, MaterialBase> materialOverridesBySlotIndex,
        MaterialPropertyBlock propertyOverrides,
        IReadOnlyDictionary<int, MaterialPropertyBlock> propertyOverridesBySlotIndex,
        bool castShadows,
        bool receiveShadows,
        StaticModelEffectDraw effectDraw,
        MeshRenderLayer renderLayer,
        int backgroundPriority,
        double uvTime = 0.0,
        MaterialUvOffsetOverrides uvOffsetOverrides = null,
        float cameraOcclusion = 0f,
        CasaEngine.Framework.Scene.Entities.Components.CameraOccluderComponent cameraOccluder = null,
        RenderGroupTint groupTint = default)
    {
        var submissions = renderLayer == MeshRenderLayer.Background ? _backgroundMeshes : _meshInfos;
        submissions.Add(new MeshInfo
        {
            StaticModelMesh  = staticModelMesh,
            World            = world,
            WorldInvertTranspose = worldInvertTranspose,
            Material         = staticModelMesh.Material,
            MaterialOverridesBySlotIndex = materialOverridesBySlotIndex,
            PropertyOverrides = propertyOverrides,
            PropertyOverridesBySlotIndex = propertyOverridesBySlotIndex,
            CastShadows = castShadows,
            ReceiveShadows = receiveShadows,
            EffectDraw = effectDraw,
            BackgroundPriority = backgroundPriority,
            SubmissionOrder = _submissionOrder.Next(),
            UvTime = uvTime,
            UvOffsetOverrides = uvOffsetOverrides,
            CameraOcclusion = cameraOcclusion,
            CameraOccluder = cameraOccluder,
            GroupTint = groupTint,
        });
    }

    /// <summary>
    /// Enqueue a sub-mesh for the shadow map only (the camera does not see it). It takes no submission order, so the order of
    /// the drawn meshes does not change.
    /// </summary>
    internal void AddShadowCaster(
        StaticModelMesh staticModelMesh,
        Matrix world,
        IReadOnlyDictionary<int, MaterialBase> materialOverridesBySlotIndex,
        StaticModelEffectDraw effectDraw,
        double uvTime,
        MaterialUvOffsetOverrides uvOffsetOverrides)
        => _shadowCasters.Add(new ShadowCasterInfo(
            staticModelMesh, world, staticModelMesh.Material, materialOverridesBySlotIndex, effectDraw, uvTime, uvOffsetOverrides));

    internal int PendingShadowCasterCount => _shadowCasters.Count;

    protected override void LoadContent()
    {
        _effect = Game.Content.Load<Effect>(BuiltInShaderCatalog.LitForwardContentName);
        var unlitEffect = Game.Content.Load<Effect>(BuiltInShaderCatalog.UnlitTextureContentName);
        var pbrEffect = Game.Content.Load<Effect>(BuiltInShaderCatalog.LitPbrContentName);
        var shadowDepthEffect = Game.Content.Load<Effect>(BuiltInShaderCatalog.ShadowDepthContentName);
        _skyEffect = Game.Content.Load<Effect>(BuiltInShaderCatalog.SkyCubemapContentName);
        _skyRenderer = new SkyCubemapRenderer(_skyEffect);
        _shadowDepthShaderWrapper = new ShaderWrapper(shadowDepthEffect);
        _pipeline.SetShadowShader(_shadowDepthShaderWrapper);
        _sceneDepthShaderWrapper = new ShaderWrapper(Game.Content.Load<Effect>(BuiltInShaderCatalog.SceneDepthContentName));
        _pipeline.SetSceneDepthShader(_sceneDepthShaderWrapper);
        _pipeline.SetSkyRenderer(_skyRenderer);

        ApplyLitForwardDefaults(_effect);

        _legacyShaderWrapper = new ShaderWrapper(_effect);
        _unlitShaderWrapper = new ShaderWrapper(unlitEffect);

        // LitPbr is not given the LitForward defaults: its constants are all bound by the PBR material.
        ValidateLitPbrTechniques(pbrEffect);
        _pbrShaderWrapper = new ShaderWrapper(pbrEffect);

        // Phase 7: initialise shader variant system
        var acm = (Game as CasaEngineGame)?.AssetContentManager;
        if (acm is not null)
        {
            _materialCache = acm.RuntimeContext?.MaterialCache;
            _shaderManager  = new ShaderManager(acm);
            _variantLibrary = new ShaderVariantLibrary(_shaderManager);
            _shaderManager.RegisterShader(EffectiveShaderResolver.LitForwardShaderId, _legacyShaderWrapper);
            _shaderManager.RegisterShader(EffectiveShaderResolver.ReflectiveLitForwardShaderId, _legacyShaderWrapper);
            _shaderManager.RegisterShader(EffectiveShaderResolver.UnlitTextureShaderId, _unlitShaderWrapper);
            _shaderManager.RegisterShader(EffectiveShaderResolver.LitPbrShaderId, _pbrShaderWrapper);
            _variantLibrary.RegisterTechniqueAliases(EffectiveShaderResolver.LitForwardShaderId, ShaderVariantLibrary.BuildLitForwardAliases());
            _variantLibrary.RegisterTechniqueAliases(EffectiveShaderResolver.ReflectiveLitForwardShaderId, ShaderVariantLibrary.BuildLitForwardAliases());
            _variantLibrary.RegisterTechniqueAliases(EffectiveShaderResolver.UnlitTextureShaderId, ShaderVariantLibrary.BuildUnlitTextureAliases());
            _variantLibrary.RegisterTechniqueAliases(EffectiveShaderResolver.LitPbrShaderId, ShaderVariantLibrary.BuildLitPbrAliases());
        }

        _shaderSelector = new RenderShaderSelector(_legacyShaderWrapper, _shaderManager, _variantLibrary);
        _shaderSelector.RegisterShader(EffectiveShaderResolver.LitForwardShaderId, _legacyShaderWrapper);
        _shaderSelector.RegisterShader(EffectiveShaderResolver.ReflectiveLitForwardShaderId, _legacyShaderWrapper);
        _shaderSelector.RegisterShader(EffectiveShaderResolver.UnlitTextureShaderId, _unlitShaderWrapper);
        _shaderSelector.RegisterShader(EffectiveShaderResolver.LitPbrShaderId, _pbrShaderWrapper);

        // Phase 9: hardware instancing batcher
        _instanceBatcher = new InstanceBatcher(_effect.GraphicsDevice);

        base.LoadContent();
    }

    public bool TryReloadBuiltInShader(string contentName, Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        if (_legacyShaderWrapper is null
            || _unlitShaderWrapper is null
            || _pbrShaderWrapper is null
            || _shadowDepthShaderWrapper is null
            || _sceneDepthShaderWrapper is null
            || _skyRenderer is null)
        {
            return false;
        }

        string normalizedContentName = BuiltInShaderCatalog.NormalizeContentName(contentName);
        if (string.Equals(normalizedContentName, BuiltInShaderCatalog.LitForwardContentName, StringComparison.OrdinalIgnoreCase))
        {
            ApplyLitForwardDefaults(effect);
            _legacyShaderWrapper.ReplaceEffect(effect);
            _effect = effect;
            return true;
        }

        if (string.Equals(normalizedContentName, BuiltInShaderCatalog.UnlitTextureContentName, StringComparison.OrdinalIgnoreCase))
        {
            _unlitShaderWrapper.ReplaceEffect(effect);
            return true;
        }

        if (string.Equals(normalizedContentName, BuiltInShaderCatalog.LitPbrContentName, StringComparison.OrdinalIgnoreCase))
        {
            ValidateLitPbrTechniques(effect);
            _pbrShaderWrapper.ReplaceEffect(effect);
            return true;
        }

        if (string.Equals(normalizedContentName, BuiltInShaderCatalog.ShadowDepthContentName, StringComparison.OrdinalIgnoreCase))
        {
            _shadowDepthShaderWrapper.ReplaceEffect(effect);
            return true;
        }

        if (string.Equals(normalizedContentName, BuiltInShaderCatalog.SceneDepthContentName, StringComparison.OrdinalIgnoreCase))
        {
            _sceneDepthShaderWrapper.ReplaceEffect(effect);
            return true;
        }

        if (string.Equals(normalizedContentName, BuiltInShaderCatalog.SkyCubemapContentName, StringComparison.OrdinalIgnoreCase))
        {
            Effect previousSkyEffect = _skyEffect;
            _skyEffect = effect;
            _skyRenderer = new SkyCubemapRenderer(_skyEffect);
            _pipeline.SetSkyRenderer(_skyRenderer);
            previousSkyEffect.Dispose();
            return true;
        }

        return false;
    }

    // Load-time check (also run when the shader is hot-reloaded, never per frame): the techniques the alias table maps to and the
    // ones a PBR material names itself exist in the effect. A missing one would otherwise only show up as a warning per draw.
    private static void ValidateLitPbrTechniques(Effect effect)
    {
        var expectedTechniques = new HashSet<string>(StringComparer.Ordinal)
        {
            "LitPbr_NormalMap",
            "LitPbr_NormalMap_AlphaTest",
            "LitPbr_Transparent",
            "LitPbr_NormalMap_Transparent",
            "LitPbr_NormalMap_VertexColor",
            "LitPbr_NormalMap_AlphaTest_VertexColor",
            "LitPbr_Transparent_VertexColor",
            "LitPbr_NormalMap_Transparent_VertexColor",
        };

        foreach (string technique in ShaderVariantLibrary.BuildLitPbrAliases().Values)
        {
            expectedTechniques.Add(technique);
        }

        var missingTechniques = new List<string>();
        foreach (string technique in expectedTechniques)
        {
            if (effect.Techniques[technique] is null)
            {
                missingTechniques.Add(technique);
            }
        }

        if (missingTechniques.Count > 0)
        {
            Logs.WriteWarning($"LitPbr shader: missing technique(s) {string.Join(", ", missingTechniques)}; PBR materials will not draw correctly.");
        }
    }

    private static void ApplyLitForwardDefaults(Effect effect)
    {
        var technique = effect.Techniques["LitForward_PixelLighting_Texture"];
        if (technique != null)
        {
            effect.CurrentTechnique = technique;
        }

        effect.Parameters["DiffuseColor"]?.SetValue(Vector4.One);
        effect.Parameters["EmissiveColor"]?.SetValue(Vector3.One * 0.5f);
        effect.Parameters["SpecularColor"]?.SetValue(Vector3.One * 0.5f);
        effect.Parameters["SpecularPower"]?.SetValue(5.0f);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// WorldViewProj and EyePosition are computed from <paramref name="frame"/> at flush time,
    /// so each view correctly uses its own camera data.
    /// </remarks>
    public void Flush(in RenderFrame frame, RenderStats stats = null)
        => Flush(in frame, stats, ViewTransparentQueue);

    internal void FlushForView(in RenderFrame frame, RenderStats stats, ViewTransparentQueue transparentQueue)
        => Flush(in frame, stats, transparentQueue);

    private void Flush(in RenderFrame frame, RenderStats stats, ViewTransparentQueue transparentQueue)
    {
        stats ??= new RenderStats();
        bool skipSky = frame.BackgroundMeshesComposited;
        try
        {
            if (HasBackgroundMeshes)
            {
                var pass = BackgroundPass;
                var device = _effect.GraphicsDevice;
                pass.ValidateSurface(device, clearDepth: !frame.PreserveSceneDepth);
                CollectBackground(pass, in frame);
                DrawBackgroundSky(in frame, stats);
                pass.Draw(device, in frame, stats);
                skipSky = true;
            }

            FlushForeground(in frame, stats, transparentQueue, skipSky);
        }
        finally
        {
            ClearSubmissions();
            _backgroundPass?.Clear();
        }
    }

    internal bool HasBackgroundMeshes => _backgroundMeshes.Count > 0;

    internal BackgroundMeshPass BackgroundPass => _backgroundPass ??=
        new BackgroundMeshPass(Game.Content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName));

    internal void ClearSubmissions()
    {
        _meshInfos.Clear();
        _backgroundMeshes.Clear();
        _renderItems.Clear();
        _shadowCasters.Clear();
        _shadowCasterItems.Clear();
    }

    /// <inheritdoc/>
    void IIsolatedSubmissions.BeginIsolatedSubmissions()
    {
        if (_submissionsIsolated)
        {
            throw new InvalidOperationException("The submissions of this renderer are already isolated.");
        }

        _submissionsIsolated = true;
        SwapAsideSubmissions();
    }

    /// <inheritdoc/>
    void IIsolatedSubmissions.EndIsolatedSubmissions()
    {
        ClearSubmissions();
        SwapAsideSubmissions();
        _submissionsIsolated = false;
    }

    private void SwapAsideSubmissions()
    {
        (_meshInfos, _asideMeshInfos) = (_asideMeshInfos, _meshInfos);
        (_backgroundMeshes, _asideBackgroundMeshes) = (_asideBackgroundMeshes, _backgroundMeshes);
        (_shadowCasters, _asideShadowCasters) = (_asideShadowCasters, _shadowCasters);
    }

    internal void CollectBackground(BackgroundMeshPass pass, in RenderFrame frame)
    {
        BuildRenderItems(_backgroundMeshes, in frame);
        for (int i = 0; i < _renderItems.Count; i++)
        {
            var item = _renderItems[i];
            if (item.IsCameraOccluded)
            {
                // A background mesh has no shadow of its own to keep: an occluded one is not drawn at all (ADR-0394).
                continue;
            }

            item.Features &= ~ShaderFeature.Instanced;
            item.ComponentReceiveShadows = false;
            pass.AddStatic(this, in item, in frame);
        }
        _backgroundMeshes.Clear();
    }

    internal void DrawBackgroundSky(in RenderFrame frame, RenderStats stats)
    {
        if (frame.ViewSkyDrawn || (ViewBackgroundRenderer?.DrewBackground ?? false))
        {
            return;
        }

        var context = new RenderContext
        {
            Device = _effect.GraphicsDevice,
            Frame = frame,
            Environment = frame.Environment,
            Stats = stats,
        };
        _pipeline.DrawSky(in context);
    }

    internal void DrawBackground(in RenderItem item, BackgroundMeshPass pass, in RenderFrame frame, RenderStats stats)
    {
        var context = new RenderContext
        {
            Device = _effect.GraphicsDevice,
            Frame = frame,
            Lighting = frame.Lighting ?? DefaultLighting,
            Environment = frame.Environment,
            Ibl = frame.Ibl,
            Stats = stats,
        };
        bool transparent = item.Queue >= RenderQueue.Transparent;
        if (transparent)
        {
            stats.TransparentItems++;
        }
        else
        {
            stats.OpaqueItems++;
        }
        RenderPass.DrawBackgroundItem(in item, in context, _stateCache, _shaderCache, _shaderSelector, pass, transparent);
    }

    protected override void UnloadContent()
    {
        _backgroundPass?.Dispose();
        _backgroundPass = null;
        base.UnloadContent();
    }

    private void FlushForeground(in RenderFrame frame, RenderStats stats, ViewTransparentQueue transparentQueue, bool skipSky)
    {
        GraphicsDevice graphicsDevice = _effect.GraphicsDevice;

        // Reset per-frame state caches
        _stateCache.ResetFrame();
        _shaderCache.ResetFrame();

        var context = new RenderContext
        {
            Device   = graphicsDevice,
            Frame    = frame,
            Lighting = frame.Lighting ?? DefaultLighting,
            Environment = frame.Environment,
            Shadows = _shadowResources,
            Ibl = frame.Ibl,
            SceneDepth = frame.SceneDepth,
            Stats    = stats,
            SkipSky  = skipSky || (ViewBackgroundRenderer?.DrewBackground ?? false),
        };

        ApplyShadowSettings(frame.Shadows, _shadowResources.Settings);
        _shadowResources.Clear();

        BuildRenderItems(_meshInfos, in frame);
        CountCameraOccludedItems(stats);
        BuildShadowCasterItems();
        context.ShadowCasterItems = _shadowCasterItems;

        if (transparentQueue is not null)
        {
            for (int i = 0; i < _renderItems.Count; i++)
            {
                var item = _renderItems[i];
                if (item.Queue >= RenderQueue.Transparent)
                {
                    item.Features &= ~ShaderFeature.Instanced;
                    _renderItems[i] = item;
                }
            }
        }

        // Sort by state (queue/shader/material/mesh); for transparent items the SortKey
        // also encodes reversed distance so they end up back-to-front within a state group.
        // Items of equal key keep their submission order: the sort is not stable, so the comparison breaks the tie itself.
        _renderItems.Sort(RenderItemOrder.Comparison);

        // --- Phase 9: hardware-instanced draw for groups with ShaderFeature.Instanced ---
        // Items that go through instancing are removed from the regular draw list.
        if (_instanceBatcher is not null)
        {
            // Group by object identity (VertexBuffer, Material, receive-shadows). Reference equality
            // on the vertex buffer and material guarantees every item in a group shares the exact
            // buffers and material that DrawInstancedGroup binds from items[0] for the whole batch.
            _instanceGroups.Clear();
            _instanceListPoolUsed = 0;

            for (int i = 0; i < _renderItems.Count; i++)
            {
                var item = _renderItems[i];
                if ((item.Features & ShaderFeature.Instanced) == 0 || item.IsCameraOccluded)
                {
                    continue;
                }

                var groupKey = (item.Mesh.VertexBuffer, item.Material, item.EffectiveReceiveShadows, item.UvTransform, item.GroupTint);
                if (!_instanceGroups.TryGetValue(groupKey, out var list))
                {
                    if (_instanceListPoolUsed < _instanceListPool.Count)
                    {
                        list = _instanceListPool[_instanceListPoolUsed];
                        list.Clear();
                    }
                    else
                    {
                        list = new List<RenderItem>();
                        _instanceListPool.Add(list);
                    }
                    _instanceListPoolUsed++;
                    _instanceGroups[groupKey] = list;
                }
                list.Add(item);
            }

            // Draw groups that exceed the threshold; put the rest back on the regular list
            foreach (var group in _instanceGroups.Values)
            {
                if (group.Count < _instanceBatcher.MinInstanceThreshold)
                {
                    continue; // too small → handled by regular path
                }

                var firstItem = group[0];
                if (firstItem.Material.Queue >= RenderQueue.Transparent)
                {
                    stats.TransparentItems += group.Count;
                }
                else
                {
                    stats.OpaqueItems += group.Count;
                }

                _stateCache.Apply(graphicsDevice, firstItem, stats);
                var resolvedShader = _shaderSelector!.Resolve(in firstItem);
                _shaderCache.BindGlobals(resolvedShader.Shader, in context);
                _instanceBatcher.DrawInstancedGroup(group, resolvedShader.Shader, in context, resolvedShader.TechniqueSelectedBySelector);
                stats.DrawCalls++;
            }
        }

        // --- Phase 10: delegate sorted items to ForwardRenderPipeline ---
        _pipeline.Render(context, _renderItems, _stateCache, _shaderCache, _shaderSelector!, transparentQueue is not null);

        if (transparentQueue is not null)
        {
            int sourceOrder = transparentQueue.RegisterStaticSource();
            for (int i = 0; i < _renderItems.Count; i++)
            {
                var item = _renderItems[i];
                if (item.Queue < RenderQueue.Transparent)
                {
                    continue;
                }

                Vector3 center = item.Mesh.GetDrawCenter(item.SubMesh);
                float depth = ViewTransparentQueue.GetViewDepth(center, item.World, frame.View);
                transparentQueue.AddStatic(
                    this, in item, depth, item.Queue != RenderQueue.Transparent, item.SubmissionOrder, item.SubmissionIndex, sourceOrder);
            }
        }

    }

    // The items the camera occluders take out of the colour and depth passes of this view (ADR-0394).
    private void CountCameraOccludedItems(RenderStats stats)
    {
        if (stats is null)
        {
            return;
        }

        for (int i = 0; i < _renderItems.Count; i++)
        {
            if (_renderItems[i].IsCameraOccluded)
            {
                stats.CameraOccludedItems++;
            }
        }
    }

    private void BuildRenderItems(List<MeshInfo> submissions, in RenderFrame frame)
    {
        _renderItems.Clear();
        _order.Reset();
        foreach (var info in submissions)
        {
            var mesh = info.StaticModelMesh;
            if (mesh?.VertexBuffer is null || mesh.IndexBuffer is null)
            {
                continue;
            }

            float distance = Vector3.Distance(info.World.Translation, frame.CameraPosition);
            if (mesh.SubMeshes.Count == 0)
            {
                AddRenderItem(info, mesh, null, mesh.MaterialSlotIndex, distance);
                continue;
            }

            foreach (var subMesh in mesh.SubMeshes)
            {
                AddRenderItem(info, mesh, subMesh, subMesh.MaterialSlotIndex, distance);
            }
        }
    }

    // Only what ShadowPass reads is resolved: no sort key, the casters are not sorted.
    private void BuildShadowCasterItems()
    {
        _shadowCasterItems.Clear();
        for (int i = 0; i < _shadowCasters.Count; i++)
        {
            ShadowCasterInfo caster = _shadowCasters[i];
            var mesh = caster.Mesh;
            if (mesh?.VertexBuffer is null || mesh.IndexBuffer is null)
            {
                continue;
            }

            if (mesh.SubMeshes.Count == 0)
            {
                AddShadowCasterItem(in caster, null, mesh.MaterialSlotIndex);
                continue;
            }

            for (int j = 0; j < mesh.SubMeshes.Count; j++)
            {
                AddShadowCasterItem(in caster, mesh.SubMeshes[j], mesh.SubMeshes[j].MaterialSlotIndex);
            }
        }
    }

    private void AddShadowCasterItem(in ShadowCasterInfo caster, SubMesh subMesh, int slot)
    {
        var material = GetMaterialOverride(caster.MaterialOverridesBySlotIndex, slot) ?? subMesh?.Material ?? caster.Material;
        if (material is null)
        {
            return;
        }

        if (caster.EffectDraw is { } effectDraw)
        {
            material = effectDraw.Resolve(material);
        }

        _shadowCasterItems.Add(new RenderItem
        {
            Mesh = caster.Mesh,
            SubMesh = subMesh,
            Material = material,
            CompiledMaterial = ResolveCompiledMaterial(material),
            ComponentCastShadows = true,
            World = caster.World,
            UvTransform = ResolveUvTransform(material, caster.UvTime, caster.UvOffsetOverrides, slot),
        });
    }

    private void AddRenderItem(MeshInfo info, StaticModelMesh mesh, SubMesh subMesh, int slot, float distance)
    {
        var material = GetMaterialOverride(info.MaterialOverridesBySlotIndex, slot) ?? subMesh?.Material ?? info.Material;
        if (material is null)
        {
            return;
        }

        var overrides = GetPropertyOverride(info.PropertyOverridesBySlotIndex, slot) ?? info.PropertyOverrides;
        if (info.EffectDraw is { } effectDraw)
        {
            material = effectDraw.Resolve(material);
            overrides = null;
        }

        var compiled = ResolveCompiledMaterial(material);
        var item = new RenderItem
        {
            Mesh = mesh,
            SubMesh = subMesh,
            Material = material,
            CompiledMaterial = compiled,
            ComponentCastShadows = info.CastShadows,
            ComponentReceiveShadows = info.ReceiveShadows,
            EffectiveShaderId = compiled?.EffectiveShader.ShaderId ?? EffectiveShaderResolver.Resolve(material).ShaderId,
            World = info.World,
            WorldInverseTranspose = info.WorldInvertTranspose,
            DistanceToCamera = distance,
            PropertyOverrides = overrides,
            Features = ResolveRenderFeatures(material, compiled, mesh),
            SubmissionIndex = _renderItems.Count,
            SubmissionOrder = info.SubmissionOrder,
            BackgroundPriority = info.BackgroundPriority,
            UvTransform = ResolveUvTransform(material, info.UvTime, info.UvOffsetOverrides, slot),
            CameraOcclusion = info.CameraOcclusion,
            CameraOccluder = info.CameraOccluder,
            // A model an effect draws has its own tint (ADR-0351), never the one of its group (ADR-0436 D3).
            GroupTint = info.EffectDraw is not null || info.GroupTint.IsNone ? default : info.GroupTint,
        };
        if (item.CameraOcclusion > 0f)
        {
            // A fading mesh carries its own dither constant: it leaves the instanced batches (ADR-0394).
            item.Features &= ~ShaderFeature.Instanced;
        }
        item.SortKey = _order.GenerateKey(item.Queue, item.EffectiveShaderId, material.Id, mesh.VertexBuffer, distance);
        _renderItems.Add(item);
    }

    internal void ResetTransparentState()
    {
        _stateCache.ResetFrame();
        _shaderCache.ResetFrame();
    }

    internal void DrawTransparent(in RenderItem item, in RenderFrame frame, RenderStats stats)
    {
        var context = new RenderContext
        {
            Device = _effect.GraphicsDevice,
            Frame = frame,
            Lighting = frame.Lighting ?? DefaultLighting,
            Environment = frame.Environment,
            Shadows = _shadowResources,
            Ibl = frame.Ibl,
            SceneDepth = frame.SceneDepth,
            Stats = stats,
        };
        TransparentPass.DrawTransparentItem(in item, in context, _stateCache, _shaderCache, _shaderSelector!);
    }

    private static void ApplyShadowSettings(ShadowSettings source, ShadowSettings destination)
    {
        ArgumentNullException.ThrowIfNull(destination);

        if (source is null)
        {
            destination.ResetToDefaults();
            return;
        }

        destination.CopyFrom(source);
    }

    private static MaterialBase GetMaterialOverride(IReadOnlyDictionary<int, MaterialBase> materialOverridesBySlotIndex, int slotIndex)
    {
        if (materialOverridesBySlotIndex == null || slotIndex < 0)
        {
            return null;
        }

        return materialOverridesBySlotIndex.TryGetValue(slotIndex, out var materialOverride)
            ? materialOverride
            : null;
    }

    private static MaterialPropertyBlock GetPropertyOverride(IReadOnlyDictionary<int, MaterialPropertyBlock> propertyOverridesBySlotIndex, int slotIndex)
    {
        if (propertyOverridesBySlotIndex == null || slotIndex < 0)
        {
            return null;
        }

        return propertyOverridesBySlotIndex.TryGetValue(slotIndex, out var propertyOverride)
            ? propertyOverride
            : null;
    }

    // ADR-0324: the offset set by the game for the slot replaces the animated offset of the material.
    internal static MaterialUvTransform ResolveUvTransform(
        MaterialBase material,
        double uvTime,
        MaterialUvOffsetOverrides uvOffsetOverrides,
        int slotIndex)
    {
        if (uvOffsetOverrides is not null && uvOffsetOverrides.TryGet(slotIndex, out var offset))
        {
            return material.GetUvTransform(offset);
        }

        return material.GetUvTransform(uvTime);
    }

    private static ShaderFeature ResolveRenderFeatures(MaterialBase material, CompiledMaterial compiledMaterial, StaticModelMesh mesh)
        => RenderFeatureResolver.ResolveForMesh(material, compiledMaterial, mesh);

    private CompiledMaterial ResolveCompiledMaterial(MaterialBase material)
    {
        if (_materialCache == null || material.Id == Guid.Empty)
        {
            return null;
        }

        return _materialCache.TryGet(material.Id, out var compiledMaterial)
            ? compiledMaterial
            : null;
    }

    private readonly record struct ShadowCasterInfo(
        StaticModelMesh Mesh,
        Matrix World,
        MaterialBase Material,
        IReadOnlyDictionary<int, MaterialBase> MaterialOverridesBySlotIndex,
        StaticModelEffectDraw EffectDraw,
        double UvTime,
        MaterialUvOffsetOverrides UvOffsetOverrides);

    private class MeshInfo
    {
        public StaticModelMesh StaticModelMesh;
        public Matrix World;
        public Matrix WorldInvertTranspose;
        public MaterialBase Material;
        public IReadOnlyDictionary<int, MaterialBase> MaterialOverridesBySlotIndex;
        /// <summary>Optional per-instance overrides (Phase 6).</summary>
        public MaterialPropertyBlock PropertyOverrides;
        public IReadOnlyDictionary<int, MaterialPropertyBlock> PropertyOverridesBySlotIndex;
        public bool CastShadows = true;
        public long SubmissionOrder;
        public bool ReceiveShadows = true;
        public int BackgroundPriority;
        /// <summary>When set, the material of every slot is replaced by the effect material of this draw (ADR-0351 P10).</summary>
        public StaticModelEffectDraw EffectDraw;
        public double UvTime;
        public MaterialUvOffsetOverrides UvOffsetOverrides;
        /// <summary>The camera occlusion of the submitting entity in the view (ADR-0394); 0 draws the mesh.</summary>
        public float CameraOcclusion;
        /// <summary>The camera occluder that gave <see cref="CameraOcclusion"/>; null when none.</summary>
        public CasaEngine.Framework.Scene.Entities.Components.CameraOccluderComponent CameraOccluder;
        /// <summary>The tint of the render group of the submitting entity (ADR-0436).</summary>
        public RenderGroupTint GroupTint;
    }
}
