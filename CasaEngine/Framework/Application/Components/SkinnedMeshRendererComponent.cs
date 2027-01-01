using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;

using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components;

public class SkinnedMeshRendererComponent : DrawableGameComponent, IViewFlushableRenderer, IIsolatedSubmissions
{
    private List<SkinnedMeshInfo> _meshInfos = new();
    private List<SkinnedMeshInfo> _backgroundMeshes = new();

    // The pending submissions while an off-screen capture draws (ADR-0568); empty lists otherwise.
    private List<SkinnedMeshInfo> _asideMeshInfos = new();
    private List<SkinnedMeshInfo> _asideBackgroundMeshes = new();
    private List<SkinnedMeshInfo> _asideShadowOnlyCasters = new();
    private bool _submissionsIsolated;
    private readonly Stack<SkinnedMeshInfo> _freeMeshInfos = new();
    private BackgroundMeshPass _backgroundPass;
    private readonly List<SkinnedMeshInfo> _retainedShadowCasters = new();
    // Meshes the camera does not see, drawn in the shadow map only: they never enter the colour, depth or transparent lists.
    private List<SkinnedMeshInfo> _shadowOnlyCasters = new();
    private readonly List<TransparentMesh> _transparentMeshes = new();
    private readonly RenderSubmissionOrder _submissionOrder;
    internal ViewTransparentQueue ViewTransparentQueue { get; set; }
    private static readonly Comparison<TransparentMesh> TransparentOrder = CompareTransparentMeshes;
    private readonly RenderStateCache _stateCache = new();
    private readonly ShaderBindCache _shaderCache = new();
    private readonly LitDiffuseMaterial _defaultMaterial = new()
    {
        // Preserve the historical skinned blend mode until rigged meshes carry authored materials.
        BlendState = BlendState.NonPremultiplied,
        DepthStencilState = DepthStencilState.Default,
        RasterizerState = RasterizerState.CullCounterClockwise,
        SamplerState = SamplerState.AnisotropicClamp,
        DiffuseColor = Color.White,
        // Environment/scene ambient applies fully by default so skinned meshes are not
        // black on faces turned away from the directional lights (see skinEffect.fx ambient term).
        AmbientColor = Vector3.One,
        EmissiveColor = Vector3.Zero,
        SpecularColor = new Vector3(0.3f, 0.3f, 0.3f),
        SpecularPower = 16.0f,
    };
    private Effect _effect = null!;
    private ShaderWrapper _shader = null!;
    private ShaderManager _shaderManager;
    private ShaderVariantLibrary _variantLibrary;
    private RenderShaderSelector _shaderSelector;
    private Texture2D _whiteTexture;
    // The shadow pass binds one target at most: its state guard captures into this array instead of allocating one.
    private readonly RenderTargetBinding[] _shadowGuardTarget = new RenderTargetBinding[1];
    private StaticMeshRendererComponent _staticMeshRendererComponent;

    /// <summary>
    /// Fallback lighting for direct renderer usage when no frame lighting is supplied.
    /// The default instance is empty to avoid implicit hardcoded scene lighting.
    /// </summary>
    public LightingContext DefaultLighting { get; } = new();

    public SkinnedMeshRendererComponent(CasaEngineGame game) : this((Game)game)
    {
    }

    /// <summary>Same as the public constructor, for a host that is not a <see cref="CasaEngineGame"/> (the graphic tests).</summary>
    internal SkinnedMeshRendererComponent(Game game) : base(game)
    {
        _submissionOrder = RenderSubmissionOrder.ForGame(game);
        game.Components.Add(this);
        UpdateOrder = (int)ComponentUpdateOrder.MeshComponent;
        DrawOrder = (int)ComponentDrawOrder.MeshComponent;
        DefaultLighting.AmbientColor = Vector3.Zero;
    }

    public void AddMesh(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        bool castShadows = true,
        bool receiveShadows = true,
        LitDiffuseMaterial material = null)
        => AddMesh(mesh, world, poseProvider, skinningModeSelection, castShadows, receiveShadows, material, null);

    /// <param name="pbrMaterial">Lit-pbr material of the draw (ADR-0111); when not null it wins over <paramref name="material"/>.</param>
    public void AddMesh(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        bool castShadows,
        bool receiveShadows,
        LitDiffuseMaterial material,
        LitPbrMaterial pbrMaterial)
        => AddMesh(mesh, world, poseProvider, skinningModeSelection, castShadows, receiveShadows, material, pbrMaterial, Vector3.One, 0f, null, 1f);

    /// <param name="tintColor">Colour the final colour tends to by <paramref name="tintAmount"/> (ADR-0295).</param>
    /// <param name="tintAmount">From 0 (no tint) to 1 (the tint colour).</param>
    /// <param name="blendModeOverride">When set, the opaque and masked primitives are blended in this mode; null changes nothing.</param>
    /// <param name="opacity">From 0 to 1; multiplies the coverage of the blended primitives.</param>
    public void AddMesh(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        bool castShadows,
        bool receiveShadows,
        LitDiffuseMaterial material,
        LitPbrMaterial pbrMaterial,
        Vector3 tintColor,
        float tintAmount,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity)
        => AddMesh(mesh, world, poseProvider, skinningModeSelection, castShadows, receiveShadows, material, pbrMaterial,
            tintColor, tintAmount, blendModeOverride, opacity, Vector3.One, 0f);

    /// <param name="baseTintColor">Colour the modulation colour tends to by <paramref name="baseTintAmount"/>, before its product with the texture (ADR-0296).</param>
    /// <param name="baseTintAmount">From 0 (no tint) to 1 (the target colour).</param>
    public void AddMesh(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        bool castShadows,
        bool receiveShadows,
        LitDiffuseMaterial material,
        LitPbrMaterial pbrMaterial,
        Vector3 tintColor,
        float tintAmount,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity,
        Vector3 baseTintColor,
        float baseTintAmount)
        => AddMesh(mesh, world, poseProvider, skinningModeSelection, castShadows, receiveShadows, material, pbrMaterial,
            tintColor, tintAmount, blendModeOverride, opacity, baseTintColor, baseTintAmount, SkinnedBlendLayering.AllLayers);

    /// <param name="blendLayering">Which layers of the blended primitives are blended (ADR-0316); <see cref="SkinnedBlendLayering.AllLayers"/> changes nothing.</param>
    public void AddMesh(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        bool castShadows,
        bool receiveShadows,
        LitDiffuseMaterial material,
        LitPbrMaterial pbrMaterial,
        Vector3 tintColor,
        float tintAmount,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity,
        Vector3 baseTintColor,
        float baseTintAmount,
        SkinnedBlendLayering blendLayering)
        => AddMesh(mesh, world, poseProvider, skinningModeSelection, castShadows, receiveShadows, material, pbrMaterial,
            tintColor, tintAmount, blendModeOverride, opacity, baseTintColor, baseTintAmount, blendLayering, SkinnedDissolve.None);

    /// <param name="dissolve">The dissolve of the draw (ADR-0386); <see cref="SkinnedDissolve.None"/> changes nothing.</param>
    public void AddMesh(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        bool castShadows,
        bool receiveShadows,
        LitDiffuseMaterial material,
        LitPbrMaterial pbrMaterial,
        Vector3 tintColor,
        float tintAmount,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity,
        Vector3 baseTintColor,
        float baseTintAmount,
        SkinnedBlendLayering blendLayering,
        SkinnedDissolve dissolve)
        => AddMesh(mesh, world, poseProvider, skinningModeSelection, castShadows, receiveShadows, material, pbrMaterial,
            tintColor, tintAmount, blendModeOverride, opacity, baseTintColor, baseTintAmount, blendLayering, false,
            MeshRenderLayer.Default, 0, dissolve);

    /// <param name="textureRegions">The texture flipbook regions of the meshes (ADR-0450); null draws every region off.</param>
    internal void AddMesh(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        bool castShadows,
        bool receiveShadows,
        LitDiffuseMaterial material,
        LitPbrMaterial pbrMaterial,
        Vector3 tintColor,
        float tintAmount,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity,
        Vector3 baseTintColor,
        float baseTintAmount,
        SkinnedBlendLayering blendLayering,
        ISkinnedMeshTextureRegionSource textureRegions)
        => AddMesh(mesh, world, poseProvider, skinningModeSelection, castShadows, receiveShadows, material, pbrMaterial,
            tintColor, tintAmount, blendModeOverride, opacity, baseTintColor, baseTintAmount, blendLayering, false,
            MeshRenderLayer.Default, 0, SkinnedDissolve.None, textureRegions: textureRegions);

    internal void AddMesh(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        bool castShadows,
        bool receiveShadows,
        LitDiffuseMaterial material,
        LitPbrMaterial pbrMaterial,
        Vector3 tintColor,
        float tintAmount,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity,
        Vector3 baseTintColor,
        float baseTintAmount,
        SkinnedBlendLayering blendLayering,
        bool useNearestFadedSurface)
        => AddMesh(mesh, world, poseProvider, skinningModeSelection, castShadows, receiveShadows, material, pbrMaterial,
            tintColor, tintAmount, blendModeOverride, opacity, baseTintColor, baseTintAmount, blendLayering,
            useNearestFadedSurface, MeshRenderLayer.Default, 0, SkinnedDissolve.None);

    /// <param name="textureRegions">The texture flipbook regions of the meshes (ADR-0450); null draws every region off.</param>
    internal void AddMesh(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        bool castShadows,
        bool receiveShadows,
        LitDiffuseMaterial material,
        LitPbrMaterial pbrMaterial,
        Vector3 tintColor,
        float tintAmount,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity,
        Vector3 baseTintColor,
        float baseTintAmount,
        SkinnedBlendLayering blendLayering,
        bool useNearestFadedSurface,
        MeshRenderLayer renderLayer,
        int backgroundPriority,
        SkinnedDissolve dissolve,
        float cameraOcclusion = 0f,
        CasaEngine.Framework.Scene.Entities.Components.CameraOccluderComponent cameraOccluder = null,
        ISkinnedMeshTextureRegionSource textureRegions = null,
        ModelLighting lighting = default)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(poseProvider);

        if (!_freeMeshInfos.TryPop(out var info))
        {
            info = new SkinnedMeshInfo();
        }

        info.SkinnedMesh = mesh;
        info.PoseProvider = poseProvider;
        info.SkinningModeSelection = skinningModeSelection;
        info.World = world;
        info.CastShadows = castShadows;
        info.ReceiveShadows = receiveShadows;
        info.Material = material;
        info.PbrMaterial = pbrMaterial;
        info.TintColor = tintColor;
        info.TintAmount = tintAmount;
        info.BlendModeOverride = blendModeOverride;
        info.Opacity = opacity;
        info.BaseTintColor = baseTintColor;
        info.BaseTintAmount = baseTintAmount;
        info.BlendLayering = blendLayering;
        info.Dissolve = dissolve;
        info.TextureRegions = textureRegions;
        info.UseNearestFadedSurface = useNearestFadedSurface && opacity > 0f;
        info.NearestLayerDepthWritten = false;
        info.BackgroundPriority = backgroundPriority;
        info.CameraOcclusion = cameraOcclusion;
        info.CameraOccluder = cameraOccluder;
        info.Lighting = lighting;
        info.SubmissionOrder = _submissionOrder.Next();
        var submissions = renderLayer == MeshRenderLayer.Background ? _backgroundMeshes : _meshInfos;
        submissions.Add(info);
    }

    /// <summary>
    /// Enqueue a mesh for the shadow map only (the camera does not see it). It takes no submission order, so the order of the
    /// drawn meshes does not change.
    /// </summary>
    internal void AddShadowCaster(
        RiggedModel mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningModeSelection skinningModeSelection,
        LitDiffuseMaterial material,
        LitPbrMaterial pbrMaterial,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity,
        SkinnedDissolve dissolve,
        ISkinnedMeshTextureRegionSource textureRegions)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(poseProvider);

        if (!_freeMeshInfos.TryPop(out var info))
        {
            info = new SkinnedMeshInfo();
        }

        info.SkinnedMesh = mesh;
        info.PoseProvider = poseProvider;
        info.SkinningModeSelection = skinningModeSelection;
        info.World = world;
        info.CastShadows = true;
        info.Material = material;
        info.PbrMaterial = pbrMaterial;
        info.BlendModeOverride = blendModeOverride;
        info.Opacity = opacity;
        info.Dissolve = dissolve;
        info.TextureRegions = textureRegions;
        _shadowOnlyCasters.Add(info);
    }

    internal int PendingShadowCasterCount => _shadowOnlyCasters.Count;

    protected override void LoadContent()
    {
        _effect = Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName);
        _shader = new ShaderWrapper(_effect);

        var casaEngineGame = Game as CasaEngineGame;
        MountShaders(casaEngineGame?.AssetContentManager);

        if (casaEngineGame is not null)
        {
            _staticMeshRendererComponent = casaEngineGame.MeshRendererComponent;

            // Inject skinned shadow casters between the static shadow pass and the static
            // opaque pass so the ground samples the full atlas (containing the soldier).
            // Without this, the ground renders before the soldier is in the shadow atlas.
            _staticMeshRendererComponent.RegisterPostShadowCallback(context => DrawShadowCasters(in context));
        }

        // The 1×1 white texture of the meshes that ship without one: owned by this renderer, made on its device, disposed with it.
        _whiteTexture = new Texture2D(GraphicsDevice, 1, 1);
        _whiteTexture.SetData(new[] { Color.White });

        // Kept for the direct draw of RiggedModel, which has no renderer to ask.
        if (RiggedModel.DefaultTexture == null || RiggedModel.DefaultTexture.IsDisposed)
        {
            RiggedModel.DefaultTexture = _whiteTexture;
        }

        base.LoadContent();
    }

    protected override void UnloadContent()
    {
        _backgroundPass?.Dispose();
        _backgroundPass = null;
        if (ReferenceEquals(RiggedModel.DefaultTexture, _whiteTexture))
        {
            RiggedModel.DefaultTexture = null;
        }

        _whiteTexture?.Dispose();
        _whiteTexture = null;
        base.UnloadContent();
    }

    /// <summary>
    /// Registers the skinning effect under the six skinning shader ids and builds the shader selector. The shader manager and the
    /// variant library exist only when <paramref name="assetContentManager"/> is given. <see cref="_shader"/> must be loaded.
    /// </summary>
    internal void MountShaders(AssetContentManager assetContentManager)
    {
        var linearBlendShader = SkinningModeShaderResolver.Resolve(SkinningMode.LinearBlend);
        var dualQuaternionShader = SkinningModeShaderResolver.Resolve(SkinningMode.DualQuaternion);
        var linearBlendPbrShader = SkinningModeShaderResolver.ResolvePbr(SkinningMode.LinearBlend);
        var dualQuaternionPbrShader = SkinningModeShaderResolver.ResolvePbr(SkinningMode.DualQuaternion);
        var linearBlendUnlitShader = SkinningModeShaderResolver.ResolveUnlit(SkinningMode.LinearBlend);
        var dualQuaternionUnlitShader = SkinningModeShaderResolver.ResolveUnlit(SkinningMode.DualQuaternion);

        if (assetContentManager is not null)
        {
            _shaderManager = new ShaderManager(assetContentManager);
            _variantLibrary = new ShaderVariantLibrary(_shaderManager);
            _shaderManager.RegisterShader(linearBlendShader.ShaderId, _shader);
            _variantLibrary.RegisterTechniqueAliases(linearBlendShader.ShaderId, ShaderVariantLibrary.BuildSkinnedEffectAliases());
            _shaderManager.RegisterShader(dualQuaternionShader.ShaderId, _shader);
            _variantLibrary.RegisterTechniqueAliases(dualQuaternionShader.ShaderId, ShaderVariantLibrary.BuildDualQuaternionSkinnedEffectAliases());
            _shaderManager.RegisterShader(linearBlendPbrShader.ShaderId, _shader);
            _variantLibrary.RegisterTechniqueAliases(linearBlendPbrShader.ShaderId, ShaderVariantLibrary.BuildSkinnedPbrEffectAliases());
            _shaderManager.RegisterShader(dualQuaternionPbrShader.ShaderId, _shader);
            _variantLibrary.RegisterTechniqueAliases(dualQuaternionPbrShader.ShaderId, ShaderVariantLibrary.BuildDualQuaternionSkinnedPbrEffectAliases());
            _shaderManager.RegisterShader(linearBlendUnlitShader.ShaderId, _shader);
            _variantLibrary.RegisterTechniqueAliases(linearBlendUnlitShader.ShaderId, ShaderVariantLibrary.BuildSkinnedUnlitEffectAliases());
            _shaderManager.RegisterShader(dualQuaternionUnlitShader.ShaderId, _shader);
            _variantLibrary.RegisterTechniqueAliases(dualQuaternionUnlitShader.ShaderId, ShaderVariantLibrary.BuildDualQuaternionSkinnedUnlitEffectAliases());
        }

        _shaderSelector = new RenderShaderSelector(_shader, _shaderManager, _variantLibrary);
        _shaderSelector.RegisterShader(linearBlendShader.ShaderId, _shader);
        _shaderSelector.RegisterShader(dualQuaternionShader.ShaderId, _shader);
        _shaderSelector.RegisterShader(linearBlendPbrShader.ShaderId, _shader);
        _shaderSelector.RegisterShader(dualQuaternionPbrShader.ShaderId, _shader);
        _shaderSelector.RegisterShader(linearBlendUnlitShader.ShaderId, _shader);
        _shaderSelector.RegisterShader(dualQuaternionUnlitShader.ShaderId, _shader);
    }

    public bool TryReloadBuiltInShader(string contentName, Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        if (_shader is null)
        {
            return false;
        }

        if (!string.Equals(
                BuiltInShaderCatalog.NormalizeContentName(contentName),
                BuiltInShaderCatalog.SkinEffectContentName,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        _shader.ReplaceEffect(effect);
        _effect = effect;
        return true;
    }

    /// <inheritdoc/>
    public void Flush(in RenderFrame frame, RenderStats stats = null)
        => Flush(in frame, stats, ViewTransparentQueue);

    internal void FlushForView(in RenderFrame frame, RenderStats stats, ViewTransparentQueue transparentQueue)
        => Flush(in frame, stats, transparentQueue);

    private void Flush(in RenderFrame frame, RenderStats stats, ViewTransparentQueue transparentQueue)
    {
        (frame.Lighting ?? DefaultLighting).BeginDraws();
        try
        {
            if (HasBackgroundMeshes)
            {
                stats ??= new RenderStats();
                var pass = BackgroundPass;
                pass.ValidateSurface(GraphicsDevice, clearDepth: !frame.PreserveSceneDepth);
                CollectBackground(pass, in frame);
                pass.Draw(GraphicsDevice, in frame, stats);
            }

            FlushForeground(in frame, stats, transparentQueue);
        }
        finally
        {
            _backgroundPass?.Clear();
            RecyclePendingSubmissions();
            ReleaseShadowOnlyCasters(transparentQueue);
        }
    }

    // A static renderer flushed after this one still has to draw them: the queue gives them back at the end of the view.
    private void ReleaseShadowOnlyCasters(ViewTransparentQueue transparentQueue)
    {
        if (_shadowOnlyCasters.Count == 0)
        {
            return;
        }

        if (transparentQueue is { RetainSkinnedShadowCasters: true })
        {
            transparentQueue.RegisterSkinnedSource(this);
            return;
        }

        RecycleSubmissions(_shadowOnlyCasters);
    }

    internal bool HasBackgroundMeshes => _backgroundMeshes.Count > 0;

    internal BackgroundMeshPass BackgroundPass => _backgroundPass ??=
        new BackgroundMeshPass(Game.Content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName));

    internal void ClearSubmissions()
    {
        RecyclePendingSubmissions();
        RecycleSubmissions(_shadowOnlyCasters);
        _retainedShadowCasters.Clear();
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
        (_shadowOnlyCasters, _asideShadowOnlyCasters) = (_asideShadowOnlyCasters, _shadowOnlyCasters);
    }

    private void RecyclePendingSubmissions()
    {
        _transparentMeshes.Clear();
        RecycleSubmissions(_meshInfos);
        RecycleSubmissions(_backgroundMeshes);
    }

    internal void CollectBackground(BackgroundMeshPass pass, in RenderFrame frame)
    {
        foreach (var info in _backgroundMeshes)
        {
            if (info.IsCameraOccluded)
            {
                // A background mesh has no shadow of its own to keep: an occluded one is not drawn at all (ADR-0394).
                continue;
            }

            var model = info.SkinnedMesh;
            var skinningMode = SkinningModeSelectionResolver.ResolveEffective(info.SkinningModeSelection, model.SkinningMode,
                info.PoseProvider.CanUseDualQuaternionSkinning);
            for (int i = 0; i < model.Meshes.Length; i++)
            {
                var mesh = model.Meshes[i];
                var texture = RiggedModel.ResolveMeshTexture(mesh, _whiteTexture, GraphicsDevice);
                if (texture is null)
                {
                    continue;
                }

                var coverage = SkinnedMaterialCoverage.Resolve(mesh, info.Material, info.PbrMaterial, info.BlendModeOverride, info.Opacity);
                float depth = coverage.IsBlend
                    ? ViewTransparentQueue.GetViewDepth(mesh.Centroid, info.World * info.PoseProvider.GetMeshNodeTransform(mesh), frame.View)
                    : 0f;
                pass.AddSkinned(this, new BackgroundMesh(info, mesh, texture, skinningMode, coverage.IsBlend, depth, i));
            }
        }
        pass.RetainSkinnedSubmissions(this, _backgroundMeshes);
        _backgroundMeshes.Clear();
    }

    internal void DrawBackground(in BackgroundMesh item, BackgroundMeshPass pass, in RenderFrame frame, RenderStats stats)
    {
        var context = new RenderContext
        {
            Device = GraphicsDevice,
            Frame = frame,
            Lighting = ResolveLights(in frame, item.Info),
            AmbientOverride = item.Info.Lighting.AmbientOverride,
            Environment = frame.Environment,
            Ibl = frame.Ibl,
            Stats = stats,
        };
        var info = item.Info;
        DrawRiggedMesh(info.SkinnedMesh, item.Mesh, item.Texture, info.World, info.PoseProvider, item.SkinningMode,
            false, info.Material, info.PbrMaterial, info.TintColor, info.TintAmount, info.BlendModeOverride, info.Opacity,
            info.BaseTintColor, info.BaseTintAmount, info.TextureRegions, info.Dissolve, in context, backgroundPass: pass,
            cameraOcclusion: info.CameraOcclusion, cameraOccluder: info.CameraOccluder);
    }

    private void FlushForeground(in RenderFrame frame, RenderStats stats, ViewTransparentQueue transparentQueue)
    {
        if (_meshInfos.Count == 0)
        {
            return;
        }

        if (_shaderSelector is null)
        {
            return;
        }

        _stateCache.ResetFrame();
        _shaderCache.ResetFrame();

        stats ??= new RenderStats();
        GraphicsDevice graphicsDevice = GraphicsDevice;
        GraphicsDevice.SetVertexBuffer(null);
        GraphicsDevice.Indices = null;

        var context = new RenderContext
        {
            Device = graphicsDevice,
            Frame = frame,
            Lighting = frame.Lighting ?? DefaultLighting,
            Environment = frame.Environment,
            Shadows = _staticMeshRendererComponent?.ShadowResources,
            Ibl = frame.Ibl,
            SceneDepth = frame.SceneDepth,
            Stats = stats,
        };

        DrawShadowCasters(in context);
        DrawSceneDepth(in context);

        BlendState savedBlend = graphicsDevice.BlendState;
        DepthStencilState savedDepth = graphicsDevice.DepthStencilState;
        RasterizerState savedRasterizer = graphicsDevice.RasterizerState;
        SamplerState savedSampler0 = graphicsDevice.SamplerStates[0];
        SamplerState savedSampler1 = graphicsDevice.SamplerStates[1];
        bool retained = false;
        try
        {
            foreach (var meshInfo in _meshInfos)
            {
                if (meshInfo.SkinnedMesh == null || meshInfo.PoseProvider == null)
                {
                    continue;
                }

                // Out of the colour passes, and so of the blended layers too; DrawShadowCasters keeps it (ADR-0394).
                if (meshInfo.IsCameraOccluded)
                {
                    stats.CameraOccludedItems++;
                    continue;
                }

                SkinningMode effectiveSkinningMode = SkinningModeSelectionResolver.ResolveEffective(
                    meshInfo.SkinningModeSelection,
                    meshInfo.SkinnedMesh.SkinningMode,
                    meshInfo.PoseProvider.CanUseDualQuaternionSkinning);

                if (meshInfo.Lighting.IsDefault)
                {
                    DrawRiggedModel(meshInfo, effectiveSkinningMode, in context);
                }
                else
                {
                    RenderContext own = context;
                    own.Lighting = ResolveLights(in frame, meshInfo);
                    own.AmbientOverride = meshInfo.Lighting.AmbientOverride;
                    DrawRiggedModel(meshInfo, effectiveSkinningMode, in own);
                }
            }

            if (transparentQueue is null && context.Frame.DebugState is not { HideTransparent: true })
            {
                _transparentMeshes.Sort(TransparentOrder);
                foreach (var item in _transparentMeshes)
                {
                    DrawTransparent(in item, in frame, stats);
                }
            }
            else if (transparentQueue is not null && (_transparentMeshes.Count > 0 || transparentQueue.RetainSkinnedShadowCasters))
            {
                int sourceOrder = transparentQueue.RegisterSkinnedSource(this);
                transparentQueue.RetainSkinnedSubmissions(this, _meshInfos);
                retained = true;
                if (transparentQueue.RetainSkinnedShadowCasters)
                {
                    _retainedShadowCasters.AddRange(_meshInfos);
                }
                for (int i = 0; i < _transparentMeshes.Count; i++)
                {
                    var item = _transparentMeshes[i];
                    var material = item.Info.PbrMaterial ?? (MaterialBase)item.Info.Material;
                    bool overlay = material is not null
                        && material.Queue >= RenderQueue.Transparent
                        && material.Queue != RenderQueue.Transparent;
                    transparentQueue.AddSkinned(this, in item, item.Depth, overlay, item.Info.SubmissionOrder, item.SubmissionIndex, sourceOrder);
                }
            }
        }
        finally
        {
            if (retained)
            {
                _meshInfos.Clear();
            }
            graphicsDevice.BlendState = savedBlend;
            graphicsDevice.DepthStencilState = savedDepth;
            graphicsDevice.RasterizerState = savedRasterizer;
            graphicsDevice.SamplerStates[0] = savedSampler0;
            graphicsDevice.SamplerStates[1] = savedSampler1;
            ResetCoverageAndTint();
        }
    }

    private void RecycleSubmissions(List<SkinnedMeshInfo> submissions)
    {
        foreach (var info in submissions)
        {
            RecycleSubmission(info);
        }
        submissions.Clear();
    }

    internal void RecycleSubmission(SkinnedMeshInfo info)
    {
        info.SkinnedMesh = null;
        info.PoseProvider = null;
        info.Material = null;
        info.PbrMaterial = null;
        info.TextureRegions = null;
        _freeMeshInfos.Push(info);
    }

    internal void ResetTransparentState()
    {
        _stateCache.ResetFrame();
        _shaderCache.ResetFrame();
    }

    // The lights that reach a submitted model: those of the view, chosen for its lighting layers (ADR-0608).
    private LightingContext ResolveLights(in RenderFrame frame, SkinnedMeshInfo info)
        => (frame.Lighting ?? DefaultLighting).ForLayers(info.Lighting.Layers);

    internal void DrawTransparent(in TransparentMesh item, in RenderFrame frame, RenderStats stats)
    {
        var context = new RenderContext
        {
            Device = GraphicsDevice,
            Frame = frame,
            Lighting = ResolveLights(in frame, item.Info),
            AmbientOverride = item.Info.Lighting.AmbientOverride,
            Environment = frame.Environment,
            Shadows = _staticMeshRendererComponent?.ShadowResources,
            Ibl = frame.Ibl,
            SceneDepth = frame.SceneDepth,
            Stats = stats,
        };
        DrawNearestLayerDepth(in item, in context);
        DrawRiggedMesh(
            item.Info.SkinnedMesh, item.Mesh, item.Texture, item.Info.World, item.Info.PoseProvider,
            item.SkinningMode, item.Info.ReceiveShadows, item.Info.Material, item.Info.PbrMaterial,
            item.Info.TintColor, item.Info.TintAmount, item.Info.BlendModeOverride, item.Info.Opacity,
            item.Info.BaseTintColor, item.Info.BaseTintAmount, item.Info.TextureRegions, item.Info.Dissolve, in context,
            cameraOcclusion: item.Info.CameraOcclusion, cameraOccluder: item.Info.CameraOccluder);
    }

    internal void ClearTransparentMeshes()
    {
        _transparentMeshes.Clear();
        _retainedShadowCasters.Clear();
        RecycleSubmissions(_shadowOnlyCasters);
        ResetCoverageAndTint();
    }

    internal void ResetCoverageAndTint()
    {
        // Nothing was bound when the content is not loaded (a renderer that has only queued).
        if (_shader is null)
        {
            return;
        }

        _shader.SetParameter(ShaderParameterNames.SkinnedSourceCoverage, Vector4.Zero);
        _shader.SetParameter(ShaderParameterNames.SkinnedDoubleSided, 0.0f);
        _shader.SetParameter(ShaderParameterNames.SkinnedPremultiplyOutput, 0.0f);
        ResetTint();
        SkinnedTextureFlipbookShaderBinder.Clear(_shader);
    }

    private void ResetTint()
    {
        _shader.SetParameter(ShaderParameterNames.SkinnedTintColor, Vector3.One);
        _shader.SetParameter(ShaderParameterNames.SkinnedTintAmount, 0.0f);
        _shader.SetParameter(ShaderParameterNames.SkinnedBaseTintColor, Vector3.One);
        _shader.SetParameter(ShaderParameterNames.SkinnedBaseTintAmount, 0.0f);
        _shader.SetParameter(ShaderParameterNames.SkinnedDissolveAmount, 0.0f);
    }

    /// <summary>
    /// Sets the dissolve constants of a draw (ADR-0386), for every mesh of every pass that draws the surface: the amount always, neutral
    /// included, so a dissolved component never leaks into the next one; the edge and the noise when the amount is above 0 (the shader
    /// reads them only then).
    /// </summary>
    private static void BindDissolve(ShaderWrapper shader, in SkinnedDissolve dissolve, float bindLargestDimension)
    {
        shader.SetParameter(ShaderParameterNames.SkinnedDissolveAmount, dissolve.Amount);
        if (dissolve.Amount > 0.0f)
        {
            shader.SetParameter(ShaderParameterNames.SkinnedDissolveEdgeColor, dissolve.EdgeColor);
            shader.SetParameter(ShaderParameterNames.SkinnedDissolveEdgeWidth, dissolve.EdgeWidth);
            shader.SetParameter(ShaderParameterNames.SkinnedDissolveNoise, dissolve.GetShaderNoise(bindLargestDimension));
        }
    }

    internal void DrawShadowCasters(in RenderContext context)
    {
        if (context.Shadows is null
            || context.Shadows.ShadowMapAtlas is null
            || context.Shadows.VisibleLightCount <= 0)
        {
            return;
        }

        ShadowLight shadowLight = context.Shadows.VisibleLights[0];
        if (shadowLight.Type != ShadowLightType.Directional)
        {
            return;
        }

        using var guard = new GraphicsStateGuard(context.Device, _shadowGuardTarget);

        Rectangle viewport = shadowLight.AtlasViewport;
        context.Device.SetRenderTarget(context.Shadows.ShadowMapAtlas);
        context.Device.Viewport = new Viewport(viewport.X, viewport.Y, viewport.Width, viewport.Height);
        context.Device.BlendState = BlendState.Opaque;
        context.Device.DepthStencilState = DepthStencilState.Default;
        context.Device.RasterizerState = RasterizerState.CullCounterClockwise;
        context.Device.SetVertexBuffer(null);
        context.Device.Indices = null;

        if (context.Stats is not null)
        {
            context.Stats.EffectBinds++;
        }

        int retainedCount = _retainedShadowCasters.Count;
        int drawnCount = retainedCount + _meshInfos.Count;
        for (int i = 0; i < drawnCount + _shadowOnlyCasters.Count; i++)
        {
            var meshInfo = i < retainedCount ? _retainedShadowCasters[i]
                : i < drawnCount ? _meshInfos[i - retainedCount]
                : _shadowOnlyCasters[i - drawnCount];
            if (!meshInfo.CastShadows || meshInfo.SkinnedMesh == null || meshInfo.PoseProvider == null)
            {
                continue;
            }

            SkinningMode effectiveSkinningMode = SkinningModeSelectionResolver.ResolveEffective(
                meshInfo.SkinningModeSelection,
                meshInfo.SkinnedMesh.SkinningMode,
                meshInfo.PoseProvider.CanUseDualQuaternionSkinning);

            DrawRiggedModelShadowCasters(
                meshInfo.SkinnedMesh,
                meshInfo.World,
                meshInfo.PoseProvider,
                effectiveSkinningMode,
                meshInfo.Material,
                meshInfo.PbrMaterial,
                meshInfo.BlendModeOverride,
                meshInfo.Opacity,
                meshInfo.TextureRegions,
                meshInfo.Dissolve,
                shadowLight,
                in context);
        }
    }

    /// <summary>
    /// Writes the view depth of every skinned mesh the colour pass will draw into the scene depth pre-pass target (ADR-0116), before
    /// the colour draws; does nothing when the pre-pass of the view is not active. The meshes are the ones <see cref="DrawRiggedModel"/>
    /// draws: a mesh without a texture takes the white fallback texture of the renderer, in both passes.
    /// </summary>
    private void DrawSceneDepth(in RenderContext context)
    {
        var prepass = context.SceneDepth;
        if (prepass is null || !prepass.IsActive || context.Frame.DebugState is { HideOpaque: true } || !prepass.BeginDraw(context.Device))
        {
            return;
        }

        try
        {
            foreach (var meshInfo in _meshInfos)
            {
                if (meshInfo.SkinnedMesh == null || meshInfo.PoseProvider == null || meshInfo.IsCameraOccluded)
                {
                    continue;
                }

                SkinningMode effectiveSkinningMode = SkinningModeSelectionResolver.ResolveEffective(
                    meshInfo.SkinningModeSelection,
                    meshInfo.SkinnedMesh.SkinningMode,
                    meshInfo.PoseProvider.CanUseDualQuaternionSkinning);

                MaterialBase material = meshInfo.PbrMaterial ?? (MaterialBase)(meshInfo.Material ?? _defaultMaterial);
                Texture2D materialTexture = meshInfo.PbrMaterial is not null
                    ? meshInfo.PbrMaterial.BaseColorTexture
                    : (meshInfo.Material ?? _defaultMaterial).BasColor;

                var riggedModel = meshInfo.SkinnedMesh;
                for (int meshIndex = 0; meshIndex < riggedModel.Meshes.Length; meshIndex++)
                {
                    var mesh = riggedModel.Meshes[meshIndex];
                    Texture2D meshTexture = RiggedModel.ResolveMeshTexture(mesh, _whiteTexture, context.Device);
                    if (meshTexture == null)
                    {
                        continue;
                    }

                    var coverage = SkinnedMaterialCoverage.Resolve(mesh, meshInfo.Material, meshInfo.PbrMaterial, meshInfo.BlendModeOverride, meshInfo.Opacity);
                    if (coverage.IsBlend)
                    {
                        continue;
                    }

                    // A fading mesh whose colour shader has no dither is shown hidden: its depth goes with it (ADR-0394 D11).
                    if (meshInfo.CameraOcclusion > 0f)
                    {
                        LitDiffuseMaterial diffuseMaterial = meshInfo.PbrMaterial is null ? meshInfo.Material ?? _defaultMaterial : null;
                        ShaderFeature colourFeatures = ResolveColourFeatures(material, diffuseMaterial, mesh);
                        var colourShader = ResolveColourShader(material, colourFeatures, effectiveSkinningMode,
                            IsDrawnUnlit(mesh, meshInfo.Material, meshInfo.PbrMaterial));
                        if (!CameraOcclusionShaderBinder.CanDraw(_shaderSelector!.Resolve(colourShader.ShaderId, colourFeatures).Shader, meshInfo.CameraOcclusion))
                        {
                            continue;
                        }
                    }

                    // Same cutoff the colour pass ends up with: the per-mesh glTF cutoff wins, else the material's when it is alpha tested.
                    float alphaCutoff = mesh.AlphaCutoff >= 0f
                        ? mesh.AlphaCutoff
                        : (material.Queue == RenderQueue.AlphaTest ? material.AlphaCutoff : 0.0f);

                    DrawSceneDepthMesh(
                        _shader,
                        mesh,
                        meshInfo.World,
                        meshInfo.PoseProvider,
                        effectiveSkinningMode,
                        materialTexture ?? meshTexture,
                        alphaCutoff,
                        mesh.IsDoubleSided ? RasterizerState.CullNone : (material.RasterizerState ?? RasterizerState.CullCounterClockwise),
                        mesh.UseNearestFiltering ? SamplerState.PointClamp : (material.SamplerState ?? SamplerState.AnisotropicClamp),
                        coverage,
                        meshInfo.TextureRegions,
                        meshInfo.Dissolve,
                        riggedModel.GetBindLargestDimension(),
                        meshInfo.CameraOcclusion,
                        in context);
                }
            }
        }
        finally
        {
            prepass.EndDraw(context.Device);
        }
    }

    // The shader features of the colour draw of a skinned mesh (DrawRiggedMesh); the scene depth pre-pass reads them too, to
    // learn whether a fading mesh is drawn or shown hidden.
    private static ShaderFeature ResolveColourFeatures(MaterialBase material, LitDiffuseMaterial diffuseMaterial, RiggedModel.RiggedModelMesh mesh)
    {
        var features = RenderFeatureResolver.ResolveSkinned(material, mesh);
        if (diffuseMaterial is not null && diffuseMaterial.BasColor is null)
        {
            features |= ShaderFeature.BasColorTexture;
        }

        return features;
    }

    // True when the mark of the imported material decides the draw: a material given by the component wins over it (ADR-0607).
    private static bool IsDrawnUnlit(RiggedModel.RiggedModelMesh mesh, LitDiffuseMaterial materialOverride, LitPbrMaterial pbrMaterial)
        => materialOverride is null && pbrMaterial is null && mesh.ImportedMaterial is { Unlit: true };

    private static EffectiveShaderReference ResolveColourShader(MaterialBase material, ShaderFeature features, SkinningMode skinningMode, bool unlit)
        => unlit
            ? SkinningModeShaderResolver.ResolveUnlit(skinningMode)
            : EffectiveShaderResolver.Resolve(material, features, skinningMode);

    /// <summary>
    /// Draws one skinned mesh into the scene depth pre-pass target with the <c>RiggedModelSceneDepth</c> technique of
    /// <paramref name="shader"/> (<c>skinEffect.fx</c>) for the skinning mode: the view depth in the red channel, the pixels whose
    /// texture alpha is under <paramref name="alphaCutoff"/> discarded (a value of 0 or less disables the cut). The pre-pass must be
    /// between <see cref="SceneDepthPrepass.BeginDraw"/> and <see cref="SceneDepthPrepass.EndDraw"/>.
    /// </summary>
    internal static void DrawSceneDepthMesh(
        ShaderWrapper shader,
        RiggedModel.RiggedModelMesh mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningMode skinningMode,
        Texture2D maskTexture,
        float alphaCutoff,
        RasterizerState rasterizerState,
        SamplerState samplerState,
        in RenderContext context)
        => DrawSceneDepthMesh(shader, mesh, world, poseProvider, skinningMode, maskTexture, alphaCutoff,
            rasterizerState, samplerState, default, null, SkinnedDissolve.None, 0.0f, 0f, in context);

    private static void DrawSceneDepthMesh(
        ShaderWrapper shader,
        RiggedModel.RiggedModelMesh mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningMode skinningMode,
        Texture2D maskTexture,
        float alphaCutoff,
        RasterizerState rasterizerState,
        SamplerState samplerState,
        SkinnedMaterialCoverage coverage,
        ISkinnedMeshTextureRegionSource textureRegions,
        in SkinnedDissolve dissolve,
        float bindLargestDimension,
        float cameraOcclusion,
        in RenderContext context)
    {
        if (!CameraOcclusionShaderBinder.CanDraw(shader, cameraOcclusion))
        {
            return;
        }

        var vertexDeclaration = SkinningModeShaderResolver.ResolveVertexDeclaration(skinningMode);
        mesh.Initialize(context.Device, vertexDeclaration);
        if (mesh.IndexBuffer == null)
        {
            return;
        }

        var vertexBuffer = poseProvider.GetVertexBufferOverride(mesh, context.Device, vertexDeclaration) ?? mesh.VertexBuffer;
        if (vertexBuffer == null)
        {
            return;
        }

        Matrix meshWorld = world * poseProvider.GetMeshNodeTransform(mesh);

        context.Device.RasterizerState = rasterizerState;
        context.Device.SamplerStates[0] = samplerState;
        context.Device.SamplerStates[1] = samplerState;

        shader.SelectTechnique(skinningMode == SkinningMode.DualQuaternion
            ? SceneDepthPrepass.SkinnedDualQuaternionTechniqueName
            : SceneDepthPrepass.SkinnedTechniqueName);
        shader.SetParameter(ShaderParameterNames.WorldViewProj, meshWorld * context.Frame.ViewProjection);
        shader.SetParameter(ShaderParameterNames.World, meshWorld);
        DepthWarpShaderBinder.Bind(shader, in context);
        shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, maskTexture, context.Stats);
        shader.SetParameter(ShaderParameterNames.AlphaCutoff, alphaCutoff);
        coverage.Bind(shader, maskTexture, context.Stats);
        SkinnedTextureFlipbookShaderBinder.Bind(shader, textureRegions, mesh);
        BindDissolve(shader, in dissolve, bindLargestDimension);

        if (skinningMode == SkinningMode.DualQuaternion && shader.HasParameter(ShaderParameterNames.BonesDualQuaternion))
        {
            shader.SetParameter(ShaderParameterNames.BonesDualQuaternion, poseProvider.DualQuaternionSkinningPalette);
        }
        else
        {
            shader.SetParameter(ShaderParameterNames.Bones, poseProvider.SkinningPalette);
        }

        bool dithered = CameraOcclusionShaderBinder.Begin(shader, cameraOcclusion, context.Device);
        context.Device.SetVertexBuffer(vertexBuffer);
        context.Device.Indices = mesh.IndexBuffer;

        for (int passIndex = 0; passIndex < shader.PassCount; passIndex++)
        {
            shader.ApplyPass(passIndex);
            context.Device.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                0,
                0,
                mesh.NumberOfVertices,
                0,
                mesh.NumberOfIndices / 3);
        }

        if (dithered)
        {
            CameraOcclusionShaderBinder.End(shader);
        }

        if (context.Stats is not null)
        {
            context.Stats.SceneDepthSkinnedDraws++;
            context.Stats.DrawCalls++;
        }
    }

    /// <summary>
    /// Writes depth without colour once per frame, before the first participating colour draw.
    /// Explicit nearest-layer blending includes all blended primitives; an implicit fade includes only newly blended primitives.
    /// </summary>
    private void DrawNearestLayerDepth(in TransparentMesh item, in RenderContext context)
    {
        var info = item.Info;
        if (!item.UsesNearestLayer || info.NearestLayerDepthWritten)
        {
            return;
        }

        info.NearestLayerDepthWritten = true;
        var riggedModel = info.SkinnedMesh;
        for (int meshIndex = 0; meshIndex < riggedModel.Meshes.Length; meshIndex++)
        {
            var mesh = riggedModel.Meshes[meshIndex];
            var texture = RiggedModel.ResolveMeshTexture(mesh, _whiteTexture, context.Device);
            if (texture == null)
            {
                continue;
            }

            var coverage = SkinnedMaterialCoverage.Resolve(mesh, info.Material, info.PbrMaterial, info.BlendModeOverride, info.Opacity);
            if (!UsesNearestLayer(info, coverage))
            {
                continue;
            }

            DrawRiggedMesh(riggedModel, mesh, texture, info.World, info.PoseProvider, item.SkinningMode,
                info.ReceiveShadows, info.Material, info.PbrMaterial, info.TintColor, info.TintAmount,
                info.BlendModeOverride, info.Opacity, info.BaseTintColor, info.BaseTintAmount, info.TextureRegions, info.Dissolve, in context, depthOnly: true,
                cameraOcclusion: info.CameraOcclusion, cameraOccluder: info.CameraOccluder);
        }
    }

    private static bool UsesNearestLayer(SkinnedMeshInfo info, in SkinnedMaterialCoverage coverage)
        => coverage.IsBlend && (info.BlendLayering == SkinnedBlendLayering.NearestLayer
            || (info.UseNearestFadedSurface && !coverage.WasBlend));

    private void DrawRiggedModel(SkinnedMeshInfo info, SkinningMode skinningMode, in RenderContext context)
    {
        var riggedModel = info.SkinnedMesh;
        for (int meshIndex = 0; meshIndex < riggedModel.Meshes.Length; meshIndex++)
        {
            var mesh = riggedModel.Meshes[meshIndex];
            var texture = RiggedModel.ResolveMeshTexture(mesh, _whiteTexture, context.Device);
            if (texture == null)
            {
                continue;
            }

            var coverage = SkinnedMaterialCoverage.Resolve(mesh, info.Material, info.PbrMaterial, info.BlendModeOverride, info.Opacity);
            if (coverage.IsBlend)
            {
                Matrix meshWorld = info.World * info.PoseProvider.GetMeshNodeTransform(mesh);
                float depth = ViewTransparentQueue.GetViewDepth(mesh.Centroid, meshWorld, context.Frame.View);
                _transparentMeshes.Add(new TransparentMesh(info, mesh, texture, skinningMode, depth, _transparentMeshes.Count,
                    UsesNearestLayer(info, coverage)));
            }
            else if (context.Frame.DebugState is not { HideOpaque: true })
            {
                DrawRiggedMesh(riggedModel, mesh, texture, info.World, info.PoseProvider, skinningMode,
                    info.ReceiveShadows, info.Material, info.PbrMaterial, info.TintColor, info.TintAmount,
                    info.BlendModeOverride, info.Opacity, info.BaseTintColor, info.BaseTintAmount, info.TextureRegions, info.Dissolve, in context,
                    cameraOcclusion: info.CameraOcclusion, cameraOccluder: info.CameraOccluder);
            }
        }
    }

    private void DrawRiggedModelShadowCasters(
        RiggedModel riggedModel,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningMode skinningMode,
        LitDiffuseMaterial materialOverride,
        LitPbrMaterial pbrMaterial,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity,
        ISkinnedMeshTextureRegionSource textureRegions,
        in SkinnedDissolve dissolve,
        ShadowLight shadowLight,
        in RenderContext context)
    {
        for (int meshIndex = 0; meshIndex < riggedModel.Meshes.Length; meshIndex++)
        {
            var mesh = riggedModel.Meshes[meshIndex];
            var coverage = SkinnedMaterialCoverage.Resolve(mesh, materialOverride, pbrMaterial, blendModeOverride, opacity);
            if (coverage.IsBlend || (pbrMaterial ?? (MaterialBase)materialOverride)?.CastShadows == false)
            {
                continue;
            }

            var texture = RiggedModel.ResolveMeshTexture(mesh, _whiteTexture, context.Device);
            if (texture is null)
            {
                continue;
            }

            DrawRiggedMeshShadowCaster(
                riggedModel,
                mesh,
                (pbrMaterial is not null ? pbrMaterial.BaseColorTexture : materialOverride?.BasColor) ?? texture,
                coverage,
                pbrMaterial ?? (MaterialBase)materialOverride ?? _defaultMaterial,
                world,
                poseProvider,
                skinningMode,
                textureRegions,
                in dissolve,
                shadowLight,
                in context);
        }
    }

    private void DrawRiggedMesh(
        RiggedModel riggedModel,
        RiggedModel.RiggedModelMesh mesh,
        Texture2D texture,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningMode skinningMode,
        bool receiveShadows,
        LitDiffuseMaterial materialOverride,
        LitPbrMaterial pbrMaterial,
        Vector3 tintColor,
        float tintAmount,
        RiggedMaterialBlendMode? blendModeOverride,
        float opacity,
        Vector3 baseTintColor,
        float baseTintAmount,
        ISkinnedMeshTextureRegionSource textureRegions,
        in SkinnedDissolve dissolve,
        in RenderContext context,
        bool depthOnly = false,
        BackgroundMeshPass backgroundPass = null,
        float cameraOcclusion = 0f,
        CasaEngine.Framework.Scene.Entities.Components.CameraOccluderComponent cameraOccluder = null)
    {
        var vertexDeclaration = SkinningModeShaderResolver.ResolveVertexDeclaration(skinningMode);
        mesh.Initialize(context.Device, vertexDeclaration);
        if (mesh.IndexBuffer == null)
        {
            return;
        }

        var vertexBuffer = poseProvider.GetVertexBufferOverride(mesh, context.Device, vertexDeclaration) ?? mesh.VertexBuffer;
        if (vertexBuffer == null)
        {
            return;
        }

        // A lit-pbr material wins over the lit-diffuse override and the default material (ADR-0111).
        MaterialBase material;
        LitDiffuseMaterial diffuseMaterial = null;

        if (pbrMaterial is not null)
        {
            material = pbrMaterial;
        }
        else
        {
            diffuseMaterial = materialOverride ?? _defaultMaterial;
            material = diffuseMaterial;
        }

        // glTF-authored per-mesh overrides (double-sided / nearest filtering / alpha cutoff).
        RasterizerState rasterizerOverride = mesh.IsDoubleSided ? RasterizerState.CullNone : null;
        SamplerState samplerOverride = mesh.UseNearestFiltering ? SamplerState.PointClamp : null;

        var features = ResolveColourFeatures(material, diffuseMaterial, mesh);
        bool unlit = IsDrawnUnlit(mesh, materialOverride, pbrMaterial);
        var effectiveShader = ResolveColourShader(material, features, skinningMode, unlit);
        var resolvedShader = _shaderSelector!.Resolve(effectiveShader.ShaderId, features);
        if (!CameraOcclusionShaderBinder.CanDraw(resolvedShader.Shader, cameraOcclusion))
        {
            // A fading mesh whose shader has no dither is shown hidden (ADR-0394).
            cameraOccluder?.NoteMissingDither(material);
            return;
        }

        var meshWorld = world * poseProvider.GetMeshNodeTransform(mesh);

        var coverage = SkinnedMaterialCoverage.Resolve(mesh, materialOverride, pbrMaterial, blendModeOverride, opacity);
        bool supportsCoverage = resolvedShader.Shader.HasParameter(ShaderParameterNames.SkinnedSourceCoverage)
            && resolvedShader.Shader.HasParameter(ShaderParameterNames.SkinnedOverrideCoverage)
            && resolvedShader.Shader.HasParameter(ShaderParameterNames.SkinnedDoubleSided)
            && resolvedShader.Shader.HasParameter(ShaderParameterNames.SkinnedPremultiplyOutput)
            && resolvedShader.Shader.HasParameter(ShaderParameterNames.OpacityTexture);
        BlendState blendOverride = null;
        if (supportsCoverage && !coverage.IsLegacy)
        {
            // A blend mode asked by the component (ADR-0295) wins over the own state of a material override.
            blendOverride = coverage.IsBlend
                ? !coverage.IsSourceBlend && !coverage.IsComponentBlend && material.BlendState is not null
                    && !ReferenceEquals(material.BlendState, BlendState.Opaque)
                    && !ReferenceEquals(material.BlendState, BlendState.NonPremultiplied)
                    ? material.BlendState
                    : coverage.SourceBlendState
                : BlendState.Opaque;
            texture = coverage.ResolveColorTexture(texture);
        }

        DepthStencilState depthOverride = !supportsCoverage || coverage.IsLegacy ? null : coverage.IsBlend ? DepthStencilState.DepthRead : DepthStencilState.Default;

        // A debug view (ADR-0509) replaces the technique of the skinning effect only: a shader of the project is drawn as it
        // is, and counted once, not for its depth-only draw.
        var debugView = context.Frame.DebugState is { ReplacesShaders: true } state ? state : null;
        bool replaced = debugView != null && ReferenceEquals(resolvedShader.Shader, _shader) && material.ShaderAssetId == Guid.Empty;
        if (replaced && debugView.Mode == DebugRenderMode.Overdraw)
        {
            blendOverride = BlendState.Additive;
            depthOverride = DepthStencilState.DepthRead;
        }
        bool blendedSurface = replaced && DebugViewDraw.IsBlended(blendOverride ?? material.BlendState);
        if (replaced && debugView.Mode != DebugRenderMode.Overdraw && !depthOnly
            && !(blendedSurface && debugView.Mode == DebugRenderMode.Unlit))
        {
            blendOverride = BlendState.Opaque;
        }
        else if (debugView != null && !replaced && !depthOnly)
        {
            debugView.SkippedItems++;
        }
        if (backgroundPass is not null)
        {
            depthOverride = coverage.IsBlend ? DepthStencilState.DepthRead : DepthStencilState.Default;
            rasterizerOverride = backgroundPass.GetRasterizer(rasterizerOverride ?? material.RasterizerState ?? RasterizerState.CullCounterClockwise);
            // This draw sets its rasterizer again after each pass, so the line version has to be chosen here too.
            if (context.Frame.DebugState is { Mode: DebugRenderMode.Wireframe } debug)
            {
                rasterizerOverride = debug.Wireframe(rasterizerOverride);
            }
        }
        else if (depthOnly)
        {
            // The depth pass of a component in NearestLayer (ADR-0316): the same technique and parameters as the colour pass, so the
            // depth is the same, without colour writes. The colour pass keeps DepthRead, whose LessEqual test lets the nearest layer through.
            blendOverride = SkinnedMaterialCoverage.DepthOnlyBlendState;
            depthOverride = DepthStencilState.Default;
        }

        _stateCache.DebugState = context.Frame.DebugState;
        _stateCache.Apply(context.Device, material, blendOverride, depthOverride, rasterizerOverride, samplerOverride, context.Stats);
        if (supportsCoverage)
        {
            context.Device.SamplerStates[1] = samplerOverride ?? material.SamplerState ?? SamplerState.AnisotropicClamp;
        }

        if (!resolvedShader.TechniqueSelectedBySelector)
        {
            if (pbrMaterial is not null)
            {
                // LitPbrMaterial.SelectTechnique names the techniques of LitPbr.fx: the skinning effect has its own.
                resolvedShader.Shader.SelectTechnique(skinningMode == SkinningMode.DualQuaternion
                    ? "RiggedModelDrawPbrDualQuaternion"
                    : "RiggedModelDrawPbr");
            }
            else if (unlit)
            {
                resolvedShader.Shader.SelectTechnique(skinningMode == SkinningMode.DualQuaternion
                    ? "RiggedModelDrawUnlitDualQuaternion"
                    : "RiggedModelDrawUnlit");
            }
            else if (ReferenceEquals(resolvedShader.Shader, _shader)
                && effectiveShader.ShaderId == SkinningModeShaderResolver.Resolve(skinningMode).ShaderId)
            {
                resolvedShader.Shader.SelectTechnique(skinningMode == SkinningMode.DualQuaternion
                    ? "RiggedModelDrawDualQuaternion"
                    : "RiggedModelDraw");
            }
            else
            {
                material.SelectTechnique(resolvedShader.Shader, in context, features);
            }
        }

        _shaderCache.BindGlobals(resolvedShader.Shader, in context);
        if (pbrMaterial is not null)
        {
            BindPbrMaterial(pbrMaterial, resolvedShader.Shader, in context, meshWorld, texture);
        }
        else
        {
            material.Bind(resolvedShader.Shader, in context, meshWorld);

            if (diffuseMaterial.BasColor is null)
            {
                resolvedShader.Shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, texture, context.Stats);
                if (diffuseMaterial.NormalMap is not null)
                {
                    resolvedShader.Shader.SetTextureParameter(ShaderParameterNames.NormalTexture, diffuseMaterial.NormalMap, context.Stats);
                }

                if (diffuseMaterial.DetailTexture is not null)
                {
                    resolvedShader.Shader.SetParameter(ShaderParameterNames.HasDetailTexture, 1.0f);
                    resolvedShader.Shader.SetTextureParameter(ShaderParameterNames.DetailTexture, diffuseMaterial.DetailTexture, context.Stats);
                }
            }
        }

        if (unlit)
        {
            resolvedShader.Shader.SetParameter(ShaderParameterNames.BaseColor, mesh.ImportedMaterial.UnlitBaseColor);
        }

        // Per-mesh alpha cutoff wins over whatever the material bound above (0 = disabled).
        if (mesh.AlphaCutoff >= 0f)
        {
            resolvedShader.Shader.SetParameter(ShaderParameterNames.AlphaCutoff, mesh.AlphaCutoff);
        }

        if (supportsCoverage)
        {
            Texture2D materialTexture = pbrMaterial is not null ? pbrMaterial.BaseColorTexture : diffuseMaterial.BasColor;
            if (materialTexture is not null)
            {
                Texture2D resolvedTexture = coverage.ResolveColorTexture(materialTexture);
                if (!ReferenceEquals(materialTexture, resolvedTexture))
                {
                    resolvedShader.Shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, resolvedTexture, context.Stats);
                }
            }

            coverage.Bind(resolvedShader.Shader, _whiteTexture, context.Stats);
            resolvedShader.Shader.SetParameter(ShaderParameterNames.SkinnedDoubleSided, mesh.IsDoubleSided ? 1.0f : 0.0f);
            // A source BLEND material, and a blend mode asked by the component (ADR-0295), always premultiply (alpha, additive
            // or subtractive, ADR-0292); a transparent override keeps its former rule: only the AlphaBlend instance itself expects a premultiplied output.
            bool premultiply = coverage.IsSourceBlend || coverage.IsComponentBlend || ReferenceEquals(blendOverride, BlendState.AlphaBlend);
            resolvedShader.Shader.SetParameter(ShaderParameterNames.SkinnedPremultiplyOutput, premultiply ? 1.0f : 0.0f);
        }

        resolvedShader.Shader.SetParameter(ShaderParameterNames.ReceiveShadows, receiveShadows ? 1.0f : 0.0f);

        // Per-component tints (ADR-0295, ADR-0296), set for every mesh, neutral values included, so a tinted component never leaks into the next one.
        resolvedShader.Shader.SetParameter(ShaderParameterNames.SkinnedTintColor, tintColor);
        resolvedShader.Shader.SetParameter(ShaderParameterNames.SkinnedTintAmount, tintAmount);
        resolvedShader.Shader.SetParameter(ShaderParameterNames.SkinnedBaseTintColor, baseTintColor);
        resolvedShader.Shader.SetParameter(ShaderParameterNames.SkinnedBaseTintAmount, baseTintAmount);
        // Texture flipbook region of the mesh (ADR-0450), off when the component has none for it.
        SkinnedTextureFlipbookShaderBinder.Bind(resolvedShader.Shader, textureRegions, mesh);
        BindDissolve(resolvedShader.Shader, in dissolve, riggedModel.GetBindLargestDimension());

        if (skinningMode == SkinningMode.DualQuaternion && resolvedShader.Shader.HasParameter(ShaderParameterNames.BonesDualQuaternion))
        {
            resolvedShader.Shader.SetParameter(ShaderParameterNames.BonesDualQuaternion, poseProvider.DualQuaternionSkinningPalette);
        }
        else
        {
            resolvedShader.Shader.SetParameter(ShaderParameterNames.Bones, poseProvider.SkinningPalette);
        }

        if (replaced)
        {
            DebugViewDraw.SelectSkinned(_shader, debugView, skinningMode, diffuseMaterial, blendedSurface, in context);
        }
        else if (!depthOnly && context.Frame.DebugState is { UsesWhiteTextures: true } white)
        {
            var sampled = coverage.ResolveColorTexture(
                (pbrMaterial is not null ? pbrMaterial.BaseColorTexture : diffuseMaterial.BasColor) ?? texture);
            bool needsAlpha = coverage.IsBlend || mesh.AlphaCutoff > 0f
                || DebugViewDraw.NeedsTextureAlpha(material, material.BlendState);
            if (!ReferenceEquals(resolvedShader.Shader, _shader) || material.ShaderAssetId != Guid.Empty
                || !DebugViewDraw.WhitenSkinned(_shader, white, material, unlit, sampled, needsAlpha, in context))
            {
                white.SkippedItems++;
            }
        }

        bool dithered = CameraOcclusionShaderBinder.Begin(resolvedShader.Shader, cameraOcclusion, context.Device);
        context.Device.SetVertexBuffer(vertexBuffer);
        context.Device.Indices = mesh.IndexBuffer;

        for (int passIndex = 0; passIndex < resolvedShader.Shader.PassCount; passIndex++)
        {
            resolvedShader.Shader.ApplyPass(passIndex);
            if (backgroundPass is not null)
            {
                context.Device.DepthStencilState = depthOverride;
                context.Device.RasterizerState = rasterizerOverride;
            }
            context.Device.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                0,
                0,
                mesh.NumberOfVertices,
                0,
                mesh.NumberOfIndices / 3);
        }

        if (dithered)
        {
            CameraOcclusionShaderBinder.End(resolvedShader.Shader);
        }

        if (context.Stats is not null)
        {
            context.Stats.DrawCalls++;
        }
    }

    /// <summary>
    /// Binds a lit-pbr material for a skinned draw. When the material carries no base colour texture the texture of the mesh is
    /// bound in its place (HasBaseColorTexture = 1) without changing the material.
    /// </summary>
    internal static void BindPbrMaterial(
        LitPbrMaterial pbrMaterial,
        ShaderWrapper shader,
        in RenderContext context,
        Matrix meshWorld,
        Texture2D meshTexture)
    {
        pbrMaterial.Bind(shader, in context, meshWorld);

        if (pbrMaterial.BaseColorTexture is null)
        {
            shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, meshTexture, context.Stats);
            shader.SetParameter(ShaderParameterNames.HasBaseColorTexture, 1.0f);
            if (pbrMaterial.DetailTexture is not null)
            {
                shader.SetParameter(ShaderParameterNames.HasDetailTexture, 1.0f);
                shader.SetTextureParameter(ShaderParameterNames.DetailTexture, pbrMaterial.DetailTexture, context.Stats);
            }
        }
    }

    private void DrawRiggedMeshShadowCaster(
        RiggedModel riggedModel,
        RiggedModel.RiggedModelMesh mesh,
        Texture2D texture,
        SkinnedMaterialCoverage coverage,
        MaterialBase material,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningMode skinningMode,
        ISkinnedMeshTextureRegionSource textureRegions,
        in SkinnedDissolve dissolve,
        ShadowLight shadowLight,
        in RenderContext context)
    {
        var vertexDeclaration = SkinningModeShaderResolver.ResolveVertexDeclaration(skinningMode);
        mesh.Initialize(context.Device, vertexDeclaration);
        if (mesh.IndexBuffer == null)
        {
            return;
        }

        var vertexBuffer = poseProvider.GetVertexBufferOverride(mesh, context.Device, vertexDeclaration) ?? mesh.VertexBuffer;
        if (vertexBuffer == null)
        {
            return;
        }

        Matrix meshWorld = world * poseProvider.GetMeshNodeTransform(mesh);

        context.Device.RasterizerState = mesh.IsDoubleSided ? RasterizerState.CullNone : (material.RasterizerState ?? RasterizerState.CullCounterClockwise);
        var sampler = mesh.UseNearestFiltering ? SamplerState.PointClamp : (material.SamplerState ?? SamplerState.AnisotropicClamp);
        context.Device.SamplerStates[0] = sampler;
        context.Device.SamplerStates[1] = sampler;
        _shader.SelectTechnique(skinningMode == SkinningMode.DualQuaternion
            ? "RiggedModelShadowDepthDualQuaternion"
            : "RiggedModelShadowDepth");
        _shader.SetParameter(ShaderParameterNames.WorldViewProj, meshWorld * shadowLight.LightViewProjection);
        _shader.SetParameter(ShaderParameterNames.World, meshWorld);
        // Warped like the colour pass, from the camera of the view; the clip position is corrected by the light's Y row.
        DepthWarpShaderBinder.Bind(_shader, in context.Frame, in context.Environment, shadowLight.LightViewProjection);
        _shader.SetParameter(ShaderParameterNames.ShadowLinearDepthNear, shadowLight.LinearDepthNear);
        _shader.SetParameter(ShaderParameterNames.ShadowLinearDepthScale, shadowLight.LinearDepthScale);
        _shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, texture, context.Stats);
        coverage.Bind(_shader, _whiteTexture, context.Stats);
        SkinnedTextureFlipbookShaderBinder.Bind(_shader, textureRegions, mesh);
        BindDissolve(_shader, in dissolve, riggedModel.GetBindLargestDimension());

        if (skinningMode == SkinningMode.DualQuaternion && _shader.HasParameter(ShaderParameterNames.BonesDualQuaternion))
        {
            _shader.SetParameter(ShaderParameterNames.BonesDualQuaternion, poseProvider.DualQuaternionSkinningPalette);
        }
        else
        {
            _shader.SetParameter(ShaderParameterNames.Bones, poseProvider.SkinningPalette);
        }

        context.Device.SetVertexBuffer(vertexBuffer);
        context.Device.Indices = mesh.IndexBuffer;

        for (int passIndex = 0; passIndex < _shader.PassCount; passIndex++)
        {
            _shader.ApplyPass(passIndex);
            context.Device.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                0,
                0,
                mesh.NumberOfVertices,
                0,
                mesh.NumberOfIndices / 3);
        }

        if (context.Stats is not null)
        {
            context.Stats.DrawCalls++;
        }
    }

    private static int CompareTransparentMeshes(TransparentMesh left, TransparentMesh right)
    {
        int depth = left.Depth.CompareTo(right.Depth);
        return depth != 0 ? depth : left.SubmissionIndex.CompareTo(right.SubmissionIndex);
    }

    internal readonly record struct TransparentMesh(
        SkinnedMeshInfo Info,
        RiggedModel.RiggedModelMesh Mesh,
        Texture2D Texture,
        SkinningMode SkinningMode,
        float Depth,
        int SubmissionIndex,
        bool UsesNearestLayer);

    internal readonly record struct BackgroundMesh(
        SkinnedMeshInfo Info,
        RiggedModel.RiggedModelMesh Mesh,
        Texture2D Texture,
        SkinningMode SkinningMode,
        bool Blended,
        float Depth,
        int PrimitiveIndex);

    internal class SkinnedMeshInfo
    {
        public long SubmissionOrder;
        public int BackgroundPriority;
        public RiggedModel SkinnedMesh;
        public ISkinnedMeshPoseProvider PoseProvider;
        public SkinningModeSelection SkinningModeSelection { get; set; }
        public Matrix World { get; set; }
        public bool CastShadows { get; set; } = true;
        public bool ReceiveShadows { get; set; } = true;

        /// <summary>Per-component material override; null uses the renderer's default material.</summary>
        public LitDiffuseMaterial Material { get; set; }

        /// <summary>Per-component lit-pbr material (ADR-0111); when not null it wins over <see cref="Material"/>.</summary>
        public LitPbrMaterial PbrMaterial { get; set; }

        /// <summary>Per-component tint colour (ADR-0295).</summary>
        public Vector3 TintColor { get; set; } = Vector3.One;

        /// <summary>Per-component tint amount, 0 to 1.</summary>
        public float TintAmount { get; set; }

        /// <summary>Per-component base tint colour (ADR-0296).</summary>
        public Vector3 BaseTintColor { get; set; } = Vector3.One;

        /// <summary>Per-component base tint amount, 0 to 1.</summary>
        public float BaseTintAmount { get; set; }

        /// <summary>Per-component blend mode of the opaque and masked primitives; null is no override.</summary>
        public RiggedMaterialBlendMode? BlendModeOverride { get; set; }

        /// <summary>Per-component opacity, 0 to 1.</summary>
        public float Opacity { get; set; } = 1f;

        /// <summary>Per-component layering of the blended primitives (ADR-0316).</summary>
        public SkinnedBlendLayering BlendLayering { get; set; }

        /// <summary>The texture flipbook regions of the meshes (ADR-0450); null draws every region off.</summary>
        public ISkinnedMeshTextureRegionSource TextureRegions { get; set; }

        /// <summary>Per-component dissolve (ADR-0386).</summary>
        public SkinnedDissolve Dissolve { get; set; }

        public bool UseNearestFadedSurface { get; set; }

        /// <summary>The light the submitting component receives (ADR-0608).</summary>
        public ModelLighting Lighting { get; set; }

        /// <summary>The camera occlusion of the submitting entity in the view (ADR-0394); 0 draws the mesh.</summary>
        public float CameraOcclusion { get; set; }

        /// <summary>True when <see cref="CameraOcclusion"/> takes the mesh out of the colour and depth passes; its shadow stays.</summary>
        public bool IsCameraOccluded => CameraOcclusion >= 1f;

        /// <summary>The camera occluder that gave <see cref="CameraOcclusion"/>; null when none.</summary>
        public CasaEngine.Framework.Scene.Entities.Components.CameraOccluderComponent CameraOccluder { get; set; }

        /// <summary>Set once the nearest-layer depth of this component is written for this frame.</summary>
        public bool NearestLayerDepthWritten { get; set; }
    }
}
