using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>
/// Draws chosen entities of a world into a render target (ADR-0413), before the views. It uses the
/// renderers of the views on queues of their own (<see cref="IIsolatedSubmissions"/>), with the materials and the lights of the
/// world, and leaves out dynamic shadows, sky, ambient occlusion, bloom and camera occluders. A declared camera leaves out the fog,
/// the depth warp and the tints of the render groups (ADR-0436) too; the camera of the view keeps them, since its image stands for what that view shows. The image
/// is opaque, with an alpha of 1 everywhere, or has a transparent background (<see cref="RenderTransparent"/>).
/// </summary>
internal sealed class SceneCapturePass
{
    // The lit shaders write the alpha of the texture even for an opaque material, so what they leave there is not a coverage.
    private static readonly BlendState AlphaOnly = new()
    {
        Name = "SceneCapture.AlphaOnly",
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.One,
        AlphaDestinationBlend = Blend.Zero,
        ColorWriteChannels = ColorWriteChannels.Alpha,
    };

    private readonly GraphicsDevice _graphicsDevice;
    private readonly SpriteBatch _spriteBatch;
    private readonly Texture2D _whitePixel;
    private readonly List<IViewFlushableRenderer> _renderers = new();
    private readonly List<IIsolatedSubmissions> _isolations = new();
    private readonly LightingContext _lighting = new();
    private readonly HashSet<Entity> _drawnEntities = new();
    private ShaderWrapper _coverageShader;

    // Lends its transparent queue and its counters to the flush; it is never registered nor presented.
    private readonly RenderView _passView = new(null, null, null) { Name = "Scene capture" };

    /// <param name="renderers">The renderers of the views, in their order: the ones that can be isolated draw the captures.</param>
    /// <param name="whitePixel">A white texture, owned by the caller.</param>
    public SceneCapturePass(
        GraphicsDevice graphicsDevice,
        IReadOnlyList<IViewFlushableRenderer> renderers,
        SpriteBatch spriteBatch,
        Texture2D whitePixel)
    {
        _graphicsDevice = graphicsDevice;
        _spriteBatch = spriteBatch;
        _whitePixel = whitePixel;
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] is IIsolatedSubmissions isolation)
            {
                _isolations.Add(isolation);
                if (isolation.DrawsIsolatedSubmissions)
                {
                    _renderers.Add(renderers[i]);
                }
            }
        }
    }

    /// <summary>Gives the pass the shader of the transparent images, or replaces it.</summary>
    public void SetCoverageEffect(Effect effect)
    {
        if (_coverageShader == null)
        {
            _coverageShader = new ShaderWrapper(effect);
        }
        else
        {
            _coverageShader.ReplaceEffect(effect);
        }
    }

    /// <summary>
    /// Draws the opaque image of <paramref name="description"/> into <paramref name="target"/>. The state of the device, the render frame of the world
    /// and the pending submissions of the renderers are the same afterwards, even after an exception.
    /// </summary>
    /// <param name="environment">The environment of the source view.</param>
    /// <param name="linear">True for linear light, before the tone curve; false for display colours.</param>
    public void Render(
        SceneCaptureDescription description,
        in SceneCaptureShot shot,
        ResolvedEnvironmentSettings environment,
        RenderTarget2D target,
        bool linear,
        IblCache ibl)
    {
        Color background = description.Background ?? Color.Black;
        RenderFrame frame = CreateFrame(description, in shot, environment, linear, ibl);
        using var guard = new GraphicsStateGuard(_graphicsDevice);
        DrawEntities(description, in frame, target, linear ? ColorSpace.Decode(background) : background.ToVector4());

        _spriteBatch.Begin(SpriteSortMode.Immediate, AlphaOnly, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        _spriteBatch.Draw(_whitePixel, target.Bounds, Color.White);
        _spriteBatch.End();
    }

    /// <summary>
    /// Draws the image of <paramref name="description"/> on a transparent background into <paramref name="target"/>: the colour
    /// premultiplied by the coverage, and the coverage as the alpha. The coverage is measured, by drawing the entities over black and
    /// over white into <paramref name="onBlack"/> and <paramref name="onWhite"/>, which have the size of the target and a depth buffer:
    /// the alpha the materials write says nothing of it. What <see cref="Render"/> leaves as it was, this leaves too.
    /// </summary>
    public void RenderTransparent(
        SceneCaptureDescription description,
        in SceneCaptureShot shot,
        ResolvedEnvironmentSettings environment,
        RenderTarget2D onBlack,
        RenderTarget2D onWhite,
        RenderTarget2D target,
        bool linear,
        IblCache ibl)
    {
        if (_coverageShader == null)
        {
            throw new InvalidOperationException("The CaptureCoverage shader is not loaded.");
        }

        RenderFrame frame = CreateFrame(description, in shot, environment, linear, ibl);
        using var guard = new GraphicsStateGuard(_graphicsDevice);
        DrawEntities(description, in frame, onBlack, new Vector4(0f, 0f, 0f, 1f));
        DrawEntities(description, in frame, onWhite, Vector4.One);

        try
        {
            BindTarget(target);
            _coverageShader.SetParameter(ShaderParameterNames.CaptureOnWhiteTexture, onWhite);
            _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None,
                RasterizerState.CullNone, _coverageShader.Effect);
            _spriteBatch.Draw(onBlack, target.Bounds, Color.White);
            _spriteBatch.End();
        }
        finally
        {
            // The guard gives the samplers back, not the textures: the working target must not stay bound.
            _graphicsDevice.Textures[1] = null;
        }
    }

    private RenderFrame CreateFrame(
        SceneCaptureDescription description, in SceneCaptureShot shot, ResolvedEnvironmentSettings environment, bool linear, IblCache ibl)
    {
        environment = environment with { LinearColorActive = linear };
        if (!description.Camera.UsesView)
        {
            environment = environment with { FogMode = FogMode.Off, DepthWarpEnabled = false };
        }

        WorldLightCollector.Collect(description.World, _lighting, in environment, shot.LightEye);

        var viewport = new Rectangle(0, 0, description.PixelWidth, description.PixelHeight);
        return new RenderFrame(
            shot.View, shot.Projection, shot.Eye, viewport, in environment, _lighting) with
        {
            Ibl = ibl,
            // Both say that the background is already there: the renderers draw no sky.
            ViewSkyDrawn = true,
            BackgroundMeshesComposited = true,
        };
    }

    private void BindTarget(RenderTarget2D target)
    {
        _graphicsDevice.SetRenderTarget(target);
        _graphicsDevice.Viewport = new Viewport(target.Bounds);
        _graphicsDevice.ScissorRectangle = target.Bounds;
    }

    private void DrawEntities(SceneCaptureDescription description, in RenderFrame frame, RenderTarget2D target, Vector4 clear)
    {
        BindTarget(target);
        _graphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, clear, 1.0f, 0);

        RenderFrame? previousFrame = description.World.SetCurrentRenderFrame(frame);
        RenderGroupSystem renderGroups = description.World.RuntimeSystems.RenderGroups;
        bool tintsWereLeftOut = renderGroups.AreTintsLeftOut;
        renderGroups.AreTintsLeftOut = !description.Camera.UsesView;
        int isolated = 0;
        try
        {
            for (; isolated < _isolations.Count; isolated++)
            {
                _isolations[isolated].BeginIsolatedSubmissions();
            }

            for (int i = 0; i < description.Targets.Count; i++)
            {
                Entity designated = description.Targets[i];
                DrawEntity(designated, description.World, renderGroups, renderGroups.HasHides ? renderGroups.GetGroup(designated) : null);
            }

            _passView.World = description.World;
            _passView.RenderStats.Reset();
            DefaultViewPipeline.FlushRenderers(_graphicsDevice, _passView, in frame, _renderers);
        }
        finally
        {
            while (isolated > 0)
            {
                _isolations[--isolated].EndIsolatedSubmissions();
            }

            renderGroups.AreTintsLeftOut = tintsWereLeftOut;
            description.World.SetCurrentRenderFrame(previousFrame);
            _drawnEntities.Clear();
            _passView.World = null;
        }
    }

    // Not Entity.Draw: a designated entity is drawn although it or a parent is hidden, while its descendants keep their own
    // visibility, and the gameplay proxies, whose draw is meant for the player's view, are left out. An entity is drawn once.
    // A hidden render group (ADR-0463) follows the same rule: the one of the designated entity is drawn, another one is not. Its
    // children are still visited, since they follow their own group.
    private void DrawEntity(Entity entity, Scene.World.World world, RenderGroupSystem renderGroups, string designatedGroup)
    {
        if (!entity.IsActiveInWorld || !ReferenceEquals(entity.World, world) || !_drawnEntities.Add(entity))
        {
            return;
        }

        if (!renderGroups.IsDrawnHidden(entity) || string.Equals(renderGroups.GetGroup(entity), designatedGroup, StringComparison.Ordinal))
        {
            DrawOwnComponents(entity);
        }

        var children = entity.ChildList;
        for (int i = 0; i < children.Count; i++)
        {
            if (IsDrawnVisible(children[i]))
            {
                DrawEntity(children[i], world, renderGroups, designatedGroup);
            }
        }
    }

    private static void DrawOwnComponents(Entity entity)
    {
        entity.RootComponent?.Draw(0f);

        var components = entity.ComponentList;
        for (int i = 0; i < components.Count; i++)
        {
            if (components[i] is PrimitiveComponent component)
            {
                component.Draw(0f);
            }
        }
    }

    // The visibility of the entity alone, at the drawn step for an entity drawn on a render clock (ADR-0378).
    private static bool IsDrawnVisible(Entity entity)
        => entity.RootComponent != null && entity.RootComponent.TryGetDrawnVisibility(out bool drawn) ? drawn : entity.IsVisible;
}
