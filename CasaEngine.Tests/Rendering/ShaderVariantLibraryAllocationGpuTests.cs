using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Audit S12-D1: once a variant is resolved, asking for it again at each draw allocates nothing.
/// </summary>
public sealed class ShaderVariantLibraryAllocationGpuTests
{
    [GpuFact]
    public void Get_OfAResolvedVariant_AllocatesNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.LitPbrContentName);
            var shaderId = Guid.Parse("c5000000-0000-4000-8000-000000000001");
            using var manager = new ShaderManager(new AssetContentManager());
            manager.RegisterShader(shaderId, new ShaderWrapper(effect));
            var library = new ShaderVariantLibrary(manager);
            library.RegisterTechniqueAliases(shaderId, ShaderVariantLibrary.BuildLitPbrAliases());
            // Vertex colours give a composed technique name, the one that used to be built at each request.
            var key = new ShaderVariantKey(shaderId, ShaderFeature.VertexColor | ShaderFeature.AlphaTest);
            // Once to resolve the variant, once to warm the path of a resolved one.
            Assert.NotNull(library.Get(key));
            Assert.NotNull(library.Get(key));
            Assert.Equal("LitPbr_AlphaTest_VertexColor", effect.CurrentTechnique.Name);

            long before = AllocationWindow.Start();
            for (int draw = 0; draw < 100; draw++)
            {
                library.Get(key);
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, allocated);
            Assert.Equal("LitPbr_AlphaTest_VertexColor", effect.CurrentTechnique.Name);
        });
    }
}
