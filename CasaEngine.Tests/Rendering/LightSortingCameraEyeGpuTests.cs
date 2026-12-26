using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The render pipeline ranks the local lights of a view from the eye of its camera, which under a scaled parent is not where
/// the camera component is (ADR-0432). Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class LightSortingCameraEyeGpuTests
{
    [GpuFact]
    public void TheLightsOfAView_AreRankedFromTheEyeOfItsCamera()
    {
        var eye = new Vector3(10f, 0f, 0f);
        var first = Vector3.Zero;
        int count = 0;
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var previousShared = RenderTargetPool.Shared;
            using var pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = pool;
            try
            {
                using var spriteBatch = new SpriteBatch(device);
                using var pipeline = new RenderPipeline(device, Array.Empty<IViewFlushableRenderer>(), spriteBatch);
                pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
                using var surface = new RenderTargetSurface(device, 32, 24, SurfaceFormat.Color, DepthFormat.Depth24, pool);

                var world = EntityLeavesWorldDetachTests.CreateWorld();
                var camera = new PerspectiveCameraComponent { LocalPosition = eye };
                var parent = new TransformComponent { LocalScale = new Vector3(3f) };
                _ = new Entity { RootComponent = parent };
                parent.AddChildComponent(camera);
                camera.NearPlane = 1f;
                camera.FarPlane = 1000f;
                camera.OnScreenResized(32, 24);

                // As many lights as a view keeps where the camera component is, then one more at the eye.
                for (int i = 0; i < LightingContext.MaxPointLights; i++)
                {
                    world.AddEntity(CreatePointLight(eye * 3f));
                }

                world.AddEntity(CreatePointLight(eye));
                world.Update(1f / 60f);
                var view = new RenderView(world, camera, surface);

                pipeline.Render(new[] { view });

                count = view.Lighting.ActivePointLightCount;
                first = view.Lighting.PointLights[0].Position;
            }
            finally
            {
                RenderTargetPool.Shared = previousShared;
            }
        });

        Assert.Equal(LightingContext.MaxPointLights, count);
        Assert.Equal(eye, first);
    }

    private static Entity CreatePointLight(Vector3 position) => new()
    {
        RootComponent = new LightComponent { Type = LightType.Point, Range = 100f, LocalPosition = position },
    };
}
