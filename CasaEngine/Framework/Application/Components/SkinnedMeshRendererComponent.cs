using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;

using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components;

public class SkinnedMeshRendererComponent : DrawableGameComponent, IViewFlushableRenderer
{
    private readonly List<SkinnedMeshInfo> _meshInfos = new();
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
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(poseProvider);

        _meshInfos.Add(new SkinnedMeshInfo
        {
            SkinnedMesh = mesh,
            PoseProvider = poseProvider,
            SkinningModeSelection = skinningModeSelection,
            World = world,
            CastShadows = castShadows,
            ReceiveShadows = receiveShadows,
            Material = material,
            PbrMaterial = pbrMaterial,
        });
    }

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
        if (ReferenceEquals(RiggedModel.DefaultTexture, _whiteTexture))
        {
            RiggedModel.DefaultTexture = null;
        }

        _whiteTexture?.Dispose();
        _whiteTexture = null;
        base.UnloadContent();
    }

    /// <summary>
    /// Registers the skinning effect under the four skinning shader ids and builds the shader selector. The shader manager and the
    /// variant library exist only when <paramref name="assetContentManager"/> is given. <see cref="_shader"/> must be loaded.
    /// </summary>
    internal void MountShaders(AssetContentManager assetContentManager)
    {
        var linearBlendShader = SkinningModeShaderResolver.Resolve(SkinningMode.LinearBlend);
        var dualQuaternionShader = SkinningModeShaderResolver.Resolve(SkinningMode.DualQuaternion);
        var linearBlendPbrShader = SkinningModeShaderResolver.ResolvePbr(SkinningMode.LinearBlend);
        var dualQuaternionPbrShader = SkinningModeShaderResolver.ResolvePbr(SkinningMode.DualQuaternion);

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
        }

        _shaderSelector = new RenderShaderSelector(_shader, _shaderManager, _variantLibrary);
        _shaderSelector.RegisterShader(linearBlendShader.ShaderId, _shader);
        _shaderSelector.RegisterShader(dualQuaternionShader.ShaderId, _shader);
        _shaderSelector.RegisterShader(linearBlendPbrShader.ShaderId, _shader);
        _shaderSelector.RegisterShader(dualQuaternionPbrShader.ShaderId, _shader);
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

        foreach (var meshInfo in _meshInfos)
        {
            if (meshInfo.SkinnedMesh == null)
            {
                continue;
            }

            if (meshInfo.PoseProvider == null)
            {
                continue;
            }

            SkinningMode effectiveSkinningMode = SkinningModeSelectionResolver.ResolveEffective(
                meshInfo.SkinningModeSelection,
                meshInfo.SkinnedMesh.SkinningMode,
                meshInfo.PoseProvider.CanUseDualQuaternionSkinning);

            DrawRiggedModel(
                meshInfo.SkinnedMesh,
                meshInfo.World,
                meshInfo.PoseProvider,
                effectiveSkinningMode,
                meshInfo.ReceiveShadows,
                meshInfo.Material,
                meshInfo.PbrMaterial,
                in context);
        }

        _meshInfos.Clear();
    }

    private void DrawShadowCasters(in RenderContext context)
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

        using var guard = new GraphicsStateGuard(context.Device);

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

        foreach (var meshInfo in _meshInfos)
        {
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
        if (prepass is null || !prepass.IsActive || !prepass.BeginDraw(context.Device))
        {
            return;
        }

        try
        {
            foreach (var meshInfo in _meshInfos)
            {
                if (meshInfo.SkinnedMesh == null || meshInfo.PoseProvider == null)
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
                        in context);
                }
            }
        }
        finally
        {
            prepass.EndDraw(context.Device);
        }
    }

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

        context.Device.RasterizerState = rasterizerState;
        context.Device.SamplerStates[0] = samplerState;

        shader.SelectTechnique(skinningMode == SkinningMode.DualQuaternion
            ? SceneDepthPrepass.SkinnedDualQuaternionTechniqueName
            : SceneDepthPrepass.SkinnedTechniqueName);
        shader.SetParameter(ShaderParameterNames.WorldViewProj, meshWorld * context.Frame.ViewProjection);
        shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, maskTexture, context.Stats);
        shader.SetParameter(ShaderParameterNames.AlphaCutoff, alphaCutoff);

        if (skinningMode == SkinningMode.DualQuaternion && shader.HasParameter(ShaderParameterNames.BonesDualQuaternion))
        {
            shader.SetParameter(ShaderParameterNames.BonesDualQuaternion, poseProvider.DualQuaternionSkinningPalette);
        }
        else
        {
            shader.SetParameter(ShaderParameterNames.Bones, poseProvider.SkinningPalette);
        }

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

        if (context.Stats is not null)
        {
            context.Stats.SceneDepthSkinnedDraws++;
            context.Stats.DrawCalls++;
        }
    }

    private void DrawRiggedModel(
        RiggedModel riggedModel,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningMode skinningMode,
        bool receiveShadows,
        LitDiffuseMaterial materialOverride,
        LitPbrMaterial pbrMaterial,
        in RenderContext context)
    {
        for (int meshIndex = 0; meshIndex < riggedModel.Meshes.Length; meshIndex++)
        {
            var mesh = riggedModel.Meshes[meshIndex];
            var texture = RiggedModel.ResolveMeshTexture(mesh, _whiteTexture, context.Device);
            if (texture == null)
            {
                continue;
            }

            DrawRiggedMesh(riggedModel, mesh, texture, world, poseProvider, skinningMode, receiveShadows, materialOverride, pbrMaterial, in context);
        }
    }

    private void DrawRiggedModelShadowCasters(
        RiggedModel riggedModel,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningMode skinningMode,
        ShadowLight shadowLight,
        in RenderContext context)
    {
        for (int meshIndex = 0; meshIndex < riggedModel.Meshes.Length; meshIndex++)
        {
            DrawRiggedMeshShadowCaster(
                riggedModel,
                riggedModel.Meshes[meshIndex],
                world,
                poseProvider,
                skinningMode,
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

        // A lit-pbr material wins over the lit-diffuse override and the default material (ADR-0111); it takes the mesh
        // texture around its own Bind (BindPbrMaterial).
        MaterialBase material;
        LitDiffuseMaterial diffuseMaterial = null;
        Texture2D originalBasColor = null;

        if (pbrMaterial is not null)
        {
            material = pbrMaterial;
        }
        else
        {
            // The mesh texture must win only when the material carries none of its own.
            // We temporarily set/restore BasColor instead of mutating it permanently so that
            // a user-provided material (materialOverride) is never left holding a stray
            // reference to this mesh's texture.
            diffuseMaterial = materialOverride ?? _defaultMaterial;
            material = diffuseMaterial;
            originalBasColor = diffuseMaterial.BasColor;
            if (originalBasColor == null)
            {
                diffuseMaterial.BasColor = texture;
            }
        }

        // glTF-authored per-mesh overrides (double-sided / nearest filtering / alpha cutoff).
        RasterizerState rasterizerOverride = mesh.IsDoubleSided ? RasterizerState.CullNone : null;
        SamplerState samplerOverride = mesh.UseNearestFiltering ? SamplerState.PointClamp : null;

        var features = RenderFeatureResolver.ResolveSkinned(material, mesh);
        var effectiveShader = EffectiveShaderResolver.Resolve(material, features, skinningMode);
        var resolvedShader = _shaderSelector!.Resolve(effectiveShader.ShaderId, features);
        var meshWorld = world * poseProvider.GetMeshNodeTransform(mesh);

        _stateCache.Apply(context.Device, material, rasterizerOverride, samplerOverride, context.Stats);

        if (!resolvedShader.TechniqueSelectedBySelector)
        {
            if (pbrMaterial is not null)
            {
                // LitPbrMaterial.SelectTechnique names the techniques of LitPbr.fx: the skinning effect has its own.
                resolvedShader.Shader.SelectTechnique(skinningMode == SkinningMode.DualQuaternion
                    ? "RiggedModelDrawPbrDualQuaternion"
                    : "RiggedModelDrawPbr");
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

            if (originalBasColor == null)
            {
                diffuseMaterial.BasColor = null;
            }
        }

        // Per-mesh alpha cutoff wins over whatever the material bound above (0 = disabled).
        if (mesh.AlphaCutoff >= 0f)
        {
            resolvedShader.Shader.SetParameter(ShaderParameterNames.AlphaCutoff, mesh.AlphaCutoff);
        }

        resolvedShader.Shader.SetParameter(ShaderParameterNames.ReceiveShadows, receiveShadows ? 1.0f : 0.0f);

        if (skinningMode == SkinningMode.DualQuaternion && resolvedShader.Shader.HasParameter(ShaderParameterNames.BonesDualQuaternion))
        {
            resolvedShader.Shader.SetParameter(ShaderParameterNames.BonesDualQuaternion, poseProvider.DualQuaternionSkinningPalette);
        }
        else
        {
            resolvedShader.Shader.SetParameter(ShaderParameterNames.Bones, poseProvider.SkinningPalette);
        }

        context.Device.SetVertexBuffer(vertexBuffer);
        context.Device.Indices = mesh.IndexBuffer;

        for (int passIndex = 0; passIndex < resolvedShader.Shader.PassCount; passIndex++)
        {
            resolvedShader.Shader.ApplyPass(passIndex);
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

    /// <summary>
    /// Binds a lit-pbr material for a skinned draw. When the material carries no base colour texture the texture of the mesh is
    /// bound in its place (HasBaseColorTexture = 1) for the duration of the bind, then the material is given back untouched
    /// (<see cref="LitPbrMaterial.BaseColorTexture"/> null again), as the lit-diffuse path does with <c>BasColor</c>. No allocation.
    /// </summary>
    internal static void BindPbrMaterial(
        LitPbrMaterial pbrMaterial,
        ShaderWrapper shader,
        in RenderContext context,
        Matrix meshWorld,
        Texture2D meshTexture)
    {
        bool borrowMeshTexture = pbrMaterial.BaseColorTexture == null;
        if (borrowMeshTexture)
        {
            pbrMaterial.BaseColorTexture = meshTexture;
        }

        pbrMaterial.Bind(shader, in context, meshWorld);

        if (borrowMeshTexture)
        {
            pbrMaterial.BaseColorTexture = null;
        }
    }

    private void DrawRiggedMeshShadowCaster(
        RiggedModel riggedModel,
        RiggedModel.RiggedModelMesh mesh,
        Matrix world,
        ISkinnedMeshPoseProvider poseProvider,
        SkinningMode skinningMode,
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

        _shader.SelectTechnique(skinningMode == SkinningMode.DualQuaternion
            ? "RiggedModelShadowDepthDualQuaternion"
            : "RiggedModelShadowDepth");
        _shader.SetParameter(ShaderParameterNames.WorldViewProj, meshWorld * shadowLight.LightViewProjection);
        _shader.SetParameter(ShaderParameterNames.ShadowLinearDepthNear, shadowLight.LinearDepthNear);
        _shader.SetParameter(ShaderParameterNames.ShadowLinearDepthScale, shadowLight.LinearDepthScale);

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

    private class SkinnedMeshInfo
    {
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
    }
}
