using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>
/// Draws chosen entities of a world into a render target (ADR-0413), before the views. It uses the
/// renderers of the views on queues of their own (<see cref="IIsolatedSubmissions"/>), with the materials and the lights of the
/// world, and leaves out dynamic shadows, sky, ambient occlusion, bloom and camera occluders. A declared camera leaves out the fog
/// and the depth warp too; the camera of the view keeps them, since its image stands for what that view shows. The image is opaque: its alpha is 1 everywhere.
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

    /// <summary>
    /// Draws <paramref name="description"/> into <paramref name="target"/>. The state of the device, the render frame of the world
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
        environment = environment with { LinearColorActive = linear };
        if (!description.Camera.UsesView)
        {
            environment = environment with { FogMode = FogMode.Off, DepthWarpEnabled = false };
        }

        WorldLightCollector.Collect(description.World, _lighting, in environment, shot.Eye);

        var viewport = new Rectangle(0, 0, target.Width, target.Height);
        var frame = new RenderFrame(
            shot.View, shot.Projection, shot.Eye, viewport, in environment, _lighting) with
        {
            Ibl = ibl,
            // Both say that the background is already there: the renderers draw no sky.
            ViewSkyDrawn = true,
            BackgroundMeshesComposited = true,
        };

        using var guard = new GraphicsStateGuard(_graphicsDevice);
        _graphicsDevice.SetRenderTarget(target);
        _graphicsDevice.Viewport = new Viewport(viewport);
        _graphicsDevice.ScissorRectangle = viewport;
        _graphicsDevice.Clear(
            ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil,
            linear ? ColorSpace.Decode(description.Background) : description.Background.ToVector4(), 1.0f, 0);

        RenderFrame? previousFrame = description.World.SetCurrentRenderFrame(frame);
        int isolated = 0;
        try
        {
            for (; isolated < _isolations.Count; isolated++)
            {
                _isolations[isolated].BeginIsolatedSubmissions();
            }

            for (int i = 0; i < description.Targets.Count; i++)
            {
                DrawEntity(description.Targets[i], description.World);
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

            description.World.SetCurrentRenderFrame(previousFrame);
            _drawnEntities.Clear();
            _passView.World = null;
        }

        _spriteBatch.Begin(SpriteSortMode.Immediate, AlphaOnly, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        _spriteBatch.Draw(_whitePixel, viewport, Color.White);
        _spriteBatch.End();
    }

    // Not Entity.Draw: a designated entity is drawn although it or a parent is hidden, while its descendants keep their own
    // visibility, and the gameplay proxies, whose draw is meant for the player's view, are left out. An entity is drawn once.
    private void DrawEntity(Entity entity, Scene.World.World world)
    {
        if (!entity.IsActiveInWorld || !ReferenceEquals(entity.World, world) || !_drawnEntities.Add(entity))
        {
            return;
        }

        entity.RootComponent?.Draw(0f);

        var components = entity.ComponentList;
        for (int i = 0; i < components.Count; i++)
        {
            if (components[i] is PrimitiveComponent component)
            {
                component.Draw(0f);
            }
        }

        var children = entity.ChildList;
        for (int i = 0; i < children.Count; i++)
        {
            if (IsDrawnVisible(children[i]))
            {
                DrawEntity(children[i], world);
            }
        }
    }

    // The visibility of the entity alone, at the drawn step for an entity drawn on a render clock (ADR-0378).
    private static bool IsDrawnVisible(Entity entity)
        => entity.RootComponent != null && entity.RootComponent.TryGetDrawnVisibility(out bool drawn) ? drawn : entity.IsVisible;
}
