using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.Serialization;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using TextureAsset = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Tests.Particles;

[Collection(GpuDeviceCollection.Name)]
public sealed class ParticleTextureRecoveryTests
{
    [GpuFact]
    public void ANewPreviewRetriesARepairedTextureWithoutRetryingEachDraw()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(game, new GameComponentCollection());
            int lookups = 0;
            var manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), _ =>
                {
                    lookups++;
                    return null;
                }),
            };
            manager.RegisterAssetLoader(typeof(TextureAsset), new AssetLoader<TextureAsset>());
            typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.AssetContentManager)}>k__BackingField",
                BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, manager);
            using var renderer = new ParticleRendererComponent(game);
            var textureId = Guid.NewGuid();
            using var warnings = WarningCapture.Start();

            var fallback = renderer.ResolveTexture(textureId);
            Assert.Same(fallback, renderer.ResolveTexture(textureId));
            Assert.Equal(1, lookups);
            Assert.Single(warnings.Containing(textureId.ToString()));

            var imageId = Guid.NewGuid();
            using var image = manager.Register(imageId, new Texture2D(device, 8, 8));
            using var texture = manager.Register(textureId, new TextureAsset(imageId, device));
            Assert.Same(fallback, renderer.ResolveTexture(textureId));

            ParticlePreviewResources.BeginPreview(game);

            Assert.Same(image.Asset, renderer.ResolveTexture(textureId));
            Assert.Equal(1, lookups);
            Assert.Single(warnings.Containing(textureId.ToString()));
        });
    }
}
