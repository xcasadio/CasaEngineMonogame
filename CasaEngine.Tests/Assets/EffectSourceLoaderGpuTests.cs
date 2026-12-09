using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Shaders;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>
/// ADR-0297, the runtime proof on the fixture <c>Projects/SourceEffectSample</c>: once the tooling compiled the project's
/// <c>.fx</c>, <see cref="AssetContentManager.Acquire{T}(Guid)"/> by the catalogue id gives an <see cref="Effect"/> that
/// declares the effect's parameters; after the source changes, a load from disk refuses the stale derived file. The project is
/// copied to a temporary folder so the test may edit it. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class EffectSourceLoaderGpuTests
{
    [GpuFact]
    public void TheCataloguedSource_LoadsFromItsDerivedFile_ThenIsRefusedOnceStale()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            Assert.True(ProjectEffectCache.Compile(root, SourceEffectSampleCopy.EffectFileName, TargetPlatform.DesktopGL).Succeeded);

            GpuDeviceHost.Instance.Invoke(() =>
            {
                AssetContentManager manager = NewManager(GpuDeviceHost.Instance.GraphicsDevice, root);

                using (AssetHandle<Effect> handle = manager.Acquire<Effect>(SourceEffectSampleCopy.EffectId))
                {
                    Effect effect = handle.Asset;
                    Assert.NotNull(effect.Parameters["SceneTexture"]);
                    Assert.NotNull(effect.Parameters["ViewSize"]);
                    Assert.NotNull(effect.Parameters["RippleStrength"]);
                    Assert.NotNull(effect.Techniques["Ripple"]);
                }

                string sourcePath = Path.Combine(root, "Effects", "Ripple.fx");
                string source = File.ReadAllText(sourcePath);
                Assert.Contains("float RippleStrength = 2.0f;", source);
                File.WriteAllText(sourcePath, source.Replace("float RippleStrength = 2.0f;", "float RippleStrength = 3.0f;"));

                // The instance nobody holds is freed, so the next acquisition reads the file again.
                manager.CollectUnreferenced();

                var error = Assert.Throws<InvalidOperationException>(() => manager.Acquire<Effect>(SourceEffectSampleCopy.EffectId));
                Assert.Contains(Path.GetFullPath(sourcePath), error.Message);
                Assert.Contains(ProjectEffectCache.GetCachePath(root, "Effects/Ripple.fx"), error.Message);
                Assert.Contains("it is stale: 'Effects/Ripple.fx' changed since it was compiled", error.Message);
                Assert.Contains("open the project in the editor", error.Message);
            });
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    /// <summary>A manager over the copied project, whose catalogue is the project's own <c>AssetInfos.json</c>.</summary>
    internal static AssetContentManager NewManager(GraphicsDevice device, string root)
    {
        var infos = new Dictionary<Guid, AssetInfo>();
        JObject catalogue = JObject.Parse(File.ReadAllText(Path.Combine(root, "AssetInfos.json")));
        foreach (JToken entry in catalogue["asset_infos"]!)
        {
            var id = Guid.Parse((string)entry["id"]!);
            infos[id] = new AssetInfo(id) { Name = (string)entry["name"]!, FileName = (string)entry["file_name"]! };
        }

        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, root, id => infos.GetValueOrDefault(id)),
        };
        manager.Initialize(device);
        AssetLoaderRegistry.RegisterLoaders(manager);
        return manager;
    }
}
