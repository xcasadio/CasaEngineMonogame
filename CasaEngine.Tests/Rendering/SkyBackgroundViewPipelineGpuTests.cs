using System.Reflection;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The textures of a sky pipeline can be released by the game that made it.</summary>
[Collection(GpuDeviceCollection.Name)]
public class SkyBackgroundViewPipelineGpuTests
{
    [GpuFact]
    public void Dispose_ReleasesTheResources_AndALaterDrawMakesNewOnes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var pipeline = new SkyBackgroundViewPipeline(new SkySettings());
            Prepare(pipeline);
            var resources = Resources(pipeline);
            Assert.Equal(4, resources.Count);

            var disposable = Assert.IsAssignableFrom<IDisposable>(pipeline);
            disposable.Dispose();
            disposable.Dispose();

            Assert.All(resources, resource => Assert.True(resource.IsDisposed));
            Assert.Empty(Resources(pipeline));

            Prepare(pipeline);
            Assert.All(Resources(pipeline), resource => Assert.False(resource.IsDisposed));
            disposable.Dispose();
        });
    }

    private static void Prepare(SkyBackgroundViewPipeline pipeline)
    {
        Method("EnsureResources").Invoke(pipeline, [GpuDeviceHost.Instance.GraphicsDevice]);
        Method("EnsureLinearGradientTexture").Invoke(pipeline, null);
    }

    private static MethodInfo Method(string name)
        => typeof(SkyBackgroundViewPipeline).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static List<GraphicsResource> Resources(SkyBackgroundViewPipeline pipeline)
        => typeof(SkyBackgroundViewPipeline).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Select(field => field.GetValue(pipeline)).OfType<GraphicsResource>().ToList();
}
