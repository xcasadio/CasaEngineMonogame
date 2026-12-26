using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Audit S12: a project effect that is broken, then repaired or extended, is taken up without a restart.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ShaderRepairGpuTests
{
    private static readonly Guid ShaderId = Guid.Parse("c6000000-0000-4000-8000-000000000001");

    [GpuFact]
    public void Resolve_AfterABrokenEffectIsReplaced_GivesItWithItsTechnique()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var fallbackEffect = CompileEffect(device, "Opaque");
            using var repaired = CompileEffect(device, "Opaque", "Opaque_VertexColor");
            AssetCatalog.ClearInternal();
            AssetCatalog.AddInternal(new AssetInfo(ShaderId) { Name = "broken", FileName = "broken.fx" });
            try
            {
                var assetContentManager = new AssetContentManager();
                assetContentManager.RegisterAssetLoader(typeof(Effect), new BrokenLoader());
                using var manager = new ShaderManager(assetContentManager);
                var fallback = new ShaderWrapper(fallbackEffect);
                var selector = new RenderShaderSelector(fallback, manager, new ShaderVariantLibrary(manager));
                Assert.Same(fallback, selector.Resolve(ShaderId, ShaderFeature.VertexColor).Shader);

                assetContentManager.Replace(ShaderId, repaired);
                var resolved = selector.Resolve(ShaderId, ShaderFeature.VertexColor);

                Assert.Same(repaired, resolved.Shader.Effect);
                Assert.True(resolved.TechniqueSelectedBySelector);
                Assert.Equal("Opaque_VertexColor", repaired.CurrentTechnique.Name);
            }
            finally
            {
                AssetCatalog.ClearInternal();
            }
        });
    }

    [GpuFact]
    public void Get_AfterAReloadAddsTheTechnique_NoLongerKeepsTheFallbackOne()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var before = CompileEffect(device, "Opaque");
            var after = CompileEffect(device, "Opaque", "Opaque_VertexColor");
            using var manager = new ShaderManager(new AssetContentManager());
            var wrapper = new ShaderWrapper(before);
            manager.RegisterShader(ShaderId, wrapper);
            var library = new ShaderVariantLibrary(manager);
            var key = new ShaderVariantKey(ShaderId, ShaderFeature.VertexColor);
            library.Get(key);
            Assert.Equal("Opaque", before.CurrentTechnique.Name);

            wrapper.ReplaceEffect(after);
            library.Get(key);

            Assert.Equal("Opaque_VertexColor", after.CurrentTechnique.Name);
            after.Dispose();
        });
    }

    private static Effect CompileEffect(GraphicsDevice device, params string[] techniques)
    {
        var source = "float4x4 WorldViewProj;\n"
            + "float4 VS(float4 position : POSITION0) : SV_POSITION { return mul(position, WorldViewProj); }\n"
            + "float4 PS() : COLOR0 { return float4(1, 1, 1, 1); }\n";
        foreach (var technique in techniques)
        {
            source += "technique " + technique + " { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 PS(); } }\n";
        }

        var path = Path.Combine(Path.GetTempPath(), "shader-repair-" + Guid.NewGuid().ToString("N") + ".fx");
        File.WriteAllText(path, source);
        try
        {
            var compiled = ShaderCompiler.Compile(path, string.Empty, TargetPlatform.DesktopGL, EffectProcessorDebugMode.Optimize);
            Assert.True(compiled.ByteCode is { Length: > 0 }, "the trial shader did not compile: " + compiled.Logs);
            return new Effect(device, compiled.ByteCode);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class BrokenLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
            => throw new InvalidOperationException("broken effect");

        public bool IsFileSupported(string fileName) => true;
    }
}
