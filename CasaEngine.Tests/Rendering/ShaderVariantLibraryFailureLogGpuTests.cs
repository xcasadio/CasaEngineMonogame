using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>Audit S12-D2: a variant without a technique is reported once, and again after its effect is replaced.</summary>
public sealed class ShaderVariantLibraryFailureLogGpuTests
{
    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    [GpuFact]
    public void AVariantWithoutATechnique_IsReportedOnce_PerEffect()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.LitPbrContentName);
            var shaderId = Guid.Parse("c5000000-0000-4000-8000-000000000002");
            using var manager = new ShaderManager(new AssetContentManager());
            var wrapper = new ShaderWrapper(effect);
            manager.RegisterShader(shaderId, wrapper);
            var library = new ShaderVariantLibrary(manager);
            // Without aliases LitPbr has none of the canonical technique names.
            var key = new ShaderVariantKey(shaderId, ShaderFeature.None);
            var logger = new WarningLogger();
            Logs.AddLogger(logger);
            try
            {
                for (int draw = 0; draw < 100; draw++)
                {
                    library.Get(key);
                }

                Assert.Single(logger.Warnings, warning => warning.Contains("no compatible technique"));

                wrapper.ReplaceEffect(effect.Clone(), disposePreviousEffect: false);
                library.Get(key);
                library.Get(key);

                Assert.Equal(2, logger.Warnings.Count(warning => warning.Contains("no compatible technique")));
            }
            finally
            {
                Logs.RemoveLogger(logger);
            }
        });
    }
}
