using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Audit S15-D30: a hot reload of the sprite shader disposes the previous effect of the renderer, so that effect must be the
/// renderer's own copy, not the one the content manager keeps and hands to everyone else.
/// </summary>
public sealed class SpriteRendererComponentShaderReloadTests
{
    [GpuFact]
    public void TwoReloads_LeaveTheEffectOfTheContentManagerAlive_AndDisposeTheOwnCopies()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = new WorldVideoHarness(null, GpuDeviceHost.Instance.GraphicsDevice);
            var content = GpuDeviceHost.Instance.Game.Content;
            Effect shared = content.Load<Effect>(BuiltInShaderCatalog.SpriteBatchContentName);
            harness.Renderer.LoadEffect(content);
            var own = (Effect)typeof(SpriteRendererComponent)
                .GetField("_effect", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(harness.Renderer)!;
            Effect first = shared.Clone();
            Effect second = shared.Clone();

            Assert.True(harness.Renderer.TryReloadBuiltInShader(BuiltInShaderCatalog.SpriteBatchContentName, first));
            Assert.True(harness.Renderer.TryReloadBuiltInShader(BuiltInShaderCatalog.SpriteBatchContentName, second));

            Assert.False(shared.IsDisposed);
            Assert.True(own.IsDisposed);
            Assert.True(first.IsDisposed);
            second.Dispose();
        });
    }
}
