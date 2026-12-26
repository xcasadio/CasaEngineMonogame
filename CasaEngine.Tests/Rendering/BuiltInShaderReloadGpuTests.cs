using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Audit S12-D5 and S13-D6: a hot reload of a built-in shader disposes only what the engine made. The effect of the content
/// manager, which it keeps and hands to everyone else, stays alive.
/// </summary>
public sealed class BuiltInShaderReloadGpuTests
{
    [GpuFact]
    public void TwoReloadsOfAMeshShader_KeepTheContentEffect_AndDisposeTheFirstClone()
        => ReloadStaticMeshShaderTwice(BuiltInShaderCatalog.LitForwardContentName);

    [GpuFact]
    public void TwoReloadsOfTheSkyShader_KeepTheContentEffect_AndDisposeTheFirstClone()
        => ReloadStaticMeshShaderTwice(BuiltInShaderCatalog.SkyCubemapContentName);

    [GpuFact]
    public void TwoReloadsOfTheSkinnedShader_KeepTheContentEffect_AndDisposeTheFirstClone()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            using var renderer = new SkinnedMeshRendererComponent(game);
            renderer.Initialize();
            AssertReloads(
                game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName),
                effect => renderer.TryReloadBuiltInShader(BuiltInShaderCatalog.SkinEffectContentName, effect));
        });
    }

    private static void ReloadStaticMeshShaderTwice(string contentName)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            using var renderer = new StaticMeshRendererComponent(game);
            renderer.Initialize();
            AssertReloads(
                game.Content.Load<Effect>(contentName),
                effect => renderer.TryReloadBuiltInShader(contentName, effect));
        });
    }

    private static void AssertReloads(Effect shared, Func<Effect, bool> reload)
    {
        Effect first = shared.Clone();
        Effect second = shared.Clone();

        Assert.True(reload(first));
        Assert.False(shared.IsDisposed);
        Assert.True(reload(second));

        Assert.False(shared.IsDisposed);
        Assert.True(first.IsDisposed);
        second.Dispose();
    }
}
