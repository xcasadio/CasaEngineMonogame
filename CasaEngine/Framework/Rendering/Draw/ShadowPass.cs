using CasaEngine.Core.Logging;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Rendering.Shadows;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Draw;

/// <summary>
/// Renders static shadow casters into a single directional shadow atlas.
/// V1 only supports the first visible shadow-casting directional light.
/// </summary>
public sealed class ShadowPass : RenderPass
{
    private const SurfaceFormat PreferredShadowMapSurfaceFormat = SurfaceFormat.Single;
    private const SurfaceFormat FallbackShadowMapSurfaceFormat = SurfaceFormat.Color;

    private RenderTarget2D _shadowMapAtlas;

    // The sizes the device refused: each is tried once and warned about once.
    private readonly HashSet<int> _refusedResolutions = new();

    // A seam for a test: the creation of the map for a size and a format.
    internal Func<GraphicsDevice, int, SurfaceFormat, RenderTarget2D> CreateShadowMapAtlas { get; set; } = AcquireShadowMapAtlas;

    public ShaderWrapper ShadowShader { get; set; }

    public ShadowPass() : base(RenderPassType.ShadowPass)
    {
    }

    public override void Execute(
        RenderContext context,
        IReadOnlyList<RenderItem> items,
        RenderStateCache stateCache,
        ShaderBindCache shaderCache,
        RenderShaderSelector shaderSelector)
    {
        if (ShadowShader is null || context.Shadows is null || context.Lighting is null)
        {
            return;
        }

        context.Shadows.Clear();
        if (!TryCreateShadowLight(context.Shadows.Settings, context.Lighting, context.Frame.CameraPosition, out ShadowLight shadowLight))
        {
            return;
        }

        int resolution = shadowLight.AtlasViewport.Width;
        EnsureShadowMapAtlas(context.Device, resolution);
        if (_shadowMapAtlas is null)
        {
            return;
        }

        context.Shadows.ShadowMapAtlas = _shadowMapAtlas;
        context.Shadows.AddVisibleLight(shadowLight);

        using var guard = new GraphicsStateGuard(context.Device);

        context.Device.SetRenderTarget(_shadowMapAtlas);
        context.Device.Viewport = new Viewport(0, 0, resolution, resolution);
        context.Device.Clear(Color.White);
        context.Device.BlendState = BlendState.Opaque;
        context.Device.DepthStencilState = DepthStencilState.Default;
        context.Device.RasterizerState = RasterizerState.CullCounterClockwise;
        context.Device.SetVertexBuffer(null);
        context.Device.Indices = null;

        if (context.Stats is not null)
        {
            context.Stats.EffectBinds++;
        }

        DrawShadowCasterItems(items, in shadowLight, in context);
        DrawShadowCasterItems(context.ShadowCasterItems, in shadowLight, in context);
    }

    private void DrawShadowCasterItems(IReadOnlyList<RenderItem> items, in ShadowLight shadowLight, in RenderContext context)
    {
        if (items is null)
        {
            return;
        }

        for (int i = 0; i < items.Count; i++)
        {
            RenderItem item = items[i];
            if (!item.EffectiveCastShadows
                || item.Material.Queue >= RenderQueue.Transparent
                || item.Mesh.VertexBuffer is null
                || item.Mesh.IndexBuffer is null)
            {
                continue;
            }

            DrawShadowCaster(item, shadowLight, in context);
        }
    }

    private void DrawShadowCaster(in RenderItem item, in ShadowLight shadowLight, in RenderContext context)
    {
        GraphicsDevice device = context.Device;
        RenderStats stats = context.Stats;
        device.SetVertexBuffer(item.Mesh.VertexBuffer);
        device.Indices = item.Mesh.IndexBuffer;
        // ADR-0329, D14: the shadow pass keeps the state without the depth bias of the material; the light has its own bias.
        device.RasterizerState = MaterialRasterizerStates.WithoutDepthBias(item.Material, item.CompiledMaterial);

        bool usesTextureAlpha = ConfigureMaterialMask(item.Material, stats, out float alphaCutoff);
        if (usesTextureAlpha)
        {
            // The mask is read through sampler 0 with the material's own sampler, as SceneDepthPass does. Left unset, the
            // shadow of a mask would depend on whatever the previous draw left in sampler 0, and the mask texture's filtering
            // parameters would switch at every frame between that sampler and the material's. The guard restores sampler 0.
            device.SamplerStates[0] = item.CompiledMaterial?.SamplerState
                ?? item.Material.SamplerState
                ?? SamplerState.AnisotropicClamp;
        }

        ShadowShader!.SelectTechnique(usesTextureAlpha ? "ShadowDepth_Textured" : "ShadowDepth_Solid");
        ShadowShader.SetParameter(ShaderParameterNames.WorldViewProj, item.World * shadowLight.LightViewProjection);
        ShadowShader.SetParameter(ShaderParameterNames.World, item.World);
        // The caster is warped like the colour pass draws it, from the camera of the view; the clip position is corrected by the Y
        // row of the LIGHT view-projection, the one the shadow map is drawn with.
        DepthWarpShaderBinder.Bind(ShadowShader, in context.Frame, in context.Environment, shadowLight.LightViewProjection);
        ShadowShader.SetParameter(ShaderParameterNames.ShadowLinearDepthNear, shadowLight.LinearDepthNear);
        ShadowShader.SetParameter(ShaderParameterNames.ShadowLinearDepthScale, shadowLight.LinearDepthScale);
        ShadowShader.SetParameter(ShaderParameterNames.AlphaCutoff, alphaCutoff);
        // ADR-0324: the cut-out of an alpha-tested caster follows the texture coordinates of the colour pass.
        UvTransformShaderBinder.Bind(ShadowShader, in item.UvTransform);

        if (item.SubMesh is { } subMesh)
        {
            for (int passIndex = 0; passIndex < ShadowShader.PassCount; passIndex++)
            {
                ShadowShader.ApplyPass(passIndex);
                device.DrawIndexedPrimitives(item.Mesh.PrimitiveType, subMesh.VertexOffset, subMesh.IndexStart, subMesh.PrimitiveCount);
            }
        }
        else
        {
            int primitiveCount = item.Mesh.IndexBuffer.IndexCount / 3;
            for (int passIndex = 0; passIndex < ShadowShader.PassCount; passIndex++)
            {
                ShadowShader.ApplyPass(passIndex);
                device.DrawIndexedPrimitives(item.Mesh.PrimitiveType, 0, 0, primitiveCount);
            }
        }

        if (stats is not null)
        {
            stats.DrawCalls++;
        }
    }

    private bool ConfigureMaterialMask(MaterialBase material, RenderStats stats, out float alphaCutoff)
    {
        Texture2D maskTexture = material.ShadowMaskTexture;
        if (maskTexture is not null)
        {
            alphaCutoff = material.AlphaCutoff;
            ShadowShader!.SetTextureParameter(ShaderParameterNames.BasColorTexture, maskTexture, stats);
            return true;
        }

        alphaCutoff = 0.0f;
        return false;
    }

    internal void EnsureShadowMapAtlas(GraphicsDevice device, int resolution)
    {
        if (_shadowMapAtlas is not null
            && !_shadowMapAtlas.IsDisposed
            && _shadowMapAtlas.Width == resolution
            && _shadowMapAtlas.Height == resolution)
        {
            return;
        }

        ReleaseShadowMapAtlas();

        if (_refusedResolutions.Contains(resolution))
        {
            return;
        }

        _shadowMapAtlas = TryAcquireShadowMapAtlas(device, resolution, PreferredShadowMapSurfaceFormat)
            ?? TryAcquireShadowMapAtlas(device, resolution, FallbackShadowMapSurfaceFormat);

        if (_shadowMapAtlas is null)
        {
            _refusedResolutions.Add(resolution);
            Logs.WriteWarning($"The shadow map of {resolution} x {resolution} cannot be created: the image is drawn without shadows.");
        }
    }

    private RenderTarget2D TryAcquireShadowMapAtlas(GraphicsDevice device, int resolution, SurfaceFormat surfaceFormat)
    {
        try
        {
            return CreateShadowMapAtlas(device, resolution, surfaceFormat);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    private static RenderTarget2D AcquireShadowMapAtlas(GraphicsDevice device, int resolution, SurfaceFormat surfaceFormat)
    {
        var renderTargetPool = RenderTargetPool.Resolve(null);
        return renderTargetPool?.Acquire(resolution, resolution, surfaceFormat, DepthFormat.Depth24)
            ?? new RenderTarget2D(device, resolution, resolution, false, surfaceFormat, DepthFormat.Depth24);
    }

    private void ReleaseShadowMapAtlas()
    {
        if (_shadowMapAtlas is null)
        {
            return;
        }

        var renderTargetPool = RenderTargetPool.Resolve(null);
        if (renderTargetPool is not null)
        {
            renderTargetPool.Release(_shadowMapAtlas);
        }
        else
        {
            _shadowMapAtlas.Dispose();
        }

        _shadowMapAtlas = null;
    }

    /// <summary>
    /// The light of the shadow map of a view: false when its shadows are off or no directional light casts one. The pass
    /// and the search for off-screen casters (<see cref="Scene.World.World.Draw(in RenderFrame)"/>) both ask here, so they
    /// cannot disagree on the volume.
    /// </summary>
    internal static bool TryCreateShadowLight(
        ShadowSettings settings,
        LightingContext lighting,
        Vector3 cameraPosition,
        out ShadowLight shadowLight)
    {
        shadowLight = default;
        if (settings is not { Enabled: true } || lighting is null)
        {
            return false;
        }

        int lightIndex = FindShadowCastingDirectionalLightIndex(lighting);
        if (lightIndex < 0)
        {
            return false;
        }

        shadowLight = CreateDirectionalShadowLight(
            settings,
            lightIndex,
            cameraPosition,
            lighting.DirectionalLights[lightIndex].Direction,
            Math.Max(1, settings.Resolution));
        return true;
    }

    private static int FindShadowCastingDirectionalLightIndex(LightingContext lighting)
    {
        for (int i = 0; i < lighting.ActiveDirectionalLightCount; i++)
        {
            if (lighting.DirectionalLights[i].CastShadows)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Builds the light of the directional shadow map from the settings: the orthographic matrix centred on the focus point (the
    /// <see cref="ShadowSettings.FocusPosition"/>, else the camera) with no linear depth, or, with
    /// <see cref="ShadowProjection.Perspective"/>, the perspective matrix and the linear depth range the casters and the
    /// receiver share.
    /// </summary>
    internal static ShadowLight CreateDirectionalShadowLight(
        ShadowSettings settings,
        int lightIndex,
        Vector3 cameraPosition,
        Vector3 lightDirection,
        int resolution)
    {
        Vector3 focus = settings.FocusPosition ?? cameraPosition;
        Matrix lightViewProjection;
        float linearDepthNear = 0.0f;
        float linearDepthScale = 0.0f;

        if (settings.Projection == ShadowProjection.Perspective)
        {
            lightViewProjection = BuildPerspectiveShadowViewProjection(
                focus,
                lightDirection,
                settings.LightDistance,
                settings.ViewWidth,
                settings.ViewHeight,
                settings.NearPlane,
                settings.FarPlane);
            linearDepthNear = settings.NearPlane;
            linearDepthScale = 1.0f / (ResolvePerspectiveFarPlane(settings.NearPlane, settings.FarPlane) - settings.NearPlane);
        }
        else
        {
            lightViewProjection = BuildDirectionalShadowViewProjection(
                focus,
                lightDirection,
                settings.MaxDistance,
                settings.DepthRange,
                resolution);
        }

        return new ShadowLight(
            ShadowLightType.Directional,
            lightIndex,
            lightViewProjection,
            new Rectangle(0, 0, resolution, resolution),
            settings.DepthBias,
            settings.NormalBias,
            linearDepthNear,
            linearDepthScale);
    }

    /// <summary>
    /// Far plane of the perspective shadow map actually used: the requested one, raised just above the near plane when it is not
    /// above it, so the projection is always valid for settings kept in their bounds.
    /// </summary>
    internal static float ResolvePerspectiveFarPlane(float nearPlane, float farPlane)
        => MathF.Max(farPlane, nearPlane * 1.01f + 0.01f);

    /// <summary>
    /// Half-side, in world units, of the square the shadow map covers around the camera: the maximum distance, at least 1.
    /// </summary>
    internal static float ResolveLateralExtent(float maxDistance)
        => MathF.Max(1.0f, maxDistance);

    /// <summary>
    /// Distance, in world units, from the centre of the shadow map back to the light and (doubled) to the far plane: the
    /// depth range when it is positive (at least 1), otherwise the lateral extent.
    /// </summary>
    internal static float ResolveDepthExtent(float lateralExtent, float depthRange)
        => depthRange > 0.0f ? MathF.Max(1.0f, depthRange) : lateralExtent;

    internal static Matrix BuildDirectionalShadowViewProjection(Vector3 cameraPosition, Vector3 lightDirection, float maxDistance, int resolution)
        => BuildDirectionalShadowViewProjection(cameraPosition, lightDirection, maxDistance, 0.0f, resolution);

    /// <summary>
    /// Builds the orthographic light matrix of the shadow map. The map covers a square of half-side <paramref name="maxDistance"/>
    /// (the lateral extent) around the camera. With a <paramref name="depthRange"/> of 0 the light and the far plane follow the
    /// lateral extent; with a positive value the light is placed <paramref name="depthRange"/> upstream of the camera and the far
    /// plane at twice that distance, the lateral extent staying <paramref name="maxDistance"/>.
    /// </summary>
    internal static Matrix BuildDirectionalShadowViewProjection(Vector3 cameraPosition, Vector3 lightDirection, float maxDistance, float depthRange, int resolution)
    {
        Vector3 direction = lightDirection;
        if (direction.LengthSquared() <= 0.0001f)
        {
            direction = Vector3.Normalize(new Vector3(-0.5f, -1.0f, -0.5f));
        }
        else
        {
            direction.Normalize();
        }

        float clampedDistance = ResolveLateralExtent(maxDistance);
        float depthExtent = ResolveDepthExtent(clampedDistance, depthRange);
        Vector3 target = cameraPosition;
        Vector3 position = target - direction * depthExtent;
        Vector3 up = MathF.Abs(Vector3.Dot(direction, Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;

        Matrix view = Matrix.CreateLookAt(position, target, up);

        // Move the map by whole texels only: a sub-texel shift as the camera moves would rasterize the casters at a
        // new offset every frame, and static shadow edges would crawl.
        float texelSize = clampedDistance * 2.0f / resolution;
        view.M41 = MathF.Round(view.M41 / texelSize) * texelSize;
        view.M42 = MathF.Round(view.M42 / texelSize) * texelSize;

        Matrix projection = Matrix.CreateOrthographic(clampedDistance * 2.0f, clampedDistance * 2.0f, 0.1f, depthExtent * 2.0f);
        return view * projection;
    }

    /// <summary>
    /// Builds the perspective light matrix of the shadow map: a virtual light placed <paramref name="lightDistance"/> from
    /// <paramref name="focus"/> against the light direction, looking at it. The map covers a <paramref name="viewWidth"/> by
    /// <paramref name="viewHeight"/> rectangle at the distance of the focus point (the projection plane is the near plane, so the
    /// rectangle is scaled by <c>nearPlane / lightDistance</c>). The map is not moved by whole texels: with a perspective the
    /// texel size depends on the depth, so no single step keeps the edges still. For settings kept in their bounds the function
    /// neither throws nor returns a non-finite term.
    /// </summary>
    internal static Matrix BuildPerspectiveShadowViewProjection(
        Vector3 focus,
        Vector3 lightDirection,
        float lightDistance,
        float viewWidth,
        float viewHeight,
        float nearPlane,
        float farPlane)
    {
        Vector3 direction = lightDirection;
        if (direction.LengthSquared() <= 0.0001f)
        {
            direction = Vector3.Normalize(new Vector3(-0.5f, -1.0f, -0.5f));
        }
        else
        {
            direction.Normalize();
        }

        Vector3 position = focus - direction * lightDistance;
        Vector3 up = MathF.Abs(Vector3.Dot(direction, Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;

        Matrix view = Matrix.CreateLookAt(position, focus, up);
        Matrix projection = Matrix.CreatePerspective(
            viewWidth * nearPlane / lightDistance,
            viewHeight * nearPlane / lightDistance,
            nearPlane,
            ResolvePerspectiveFarPlane(nearPlane, farPlane));
        return view * projection;
    }
}