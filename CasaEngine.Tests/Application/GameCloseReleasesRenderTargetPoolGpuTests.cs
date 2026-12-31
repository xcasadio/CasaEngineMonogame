using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>ADR-0244 (E8): closing the game disposes the render targets its pool keeps free.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GameCloseReleasesRenderTargetPoolGpuTests
{
    [GpuFact]
    public void Dispose_DisposesTheFreeTargetsOfThePool_AndLeavesTheAcquiredOnesToTheirOwners()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var pool = new RenderTargetPool(GpuDeviceHost.Instance.GraphicsDevice);
            RenderTarget2D free = pool.Acquire(16, 16);
            RenderTarget2D held = pool.Acquire(16, 16);
            pool.Release(free);

            DisposeGame(pool);

            Assert.True(free.IsDisposed);
            Assert.False(held.IsDisposed);
            Assert.Equal(1, pool.TotalCount);
            held.Dispose();
        });
    }

    // A game that never ran: no constructor, so no window and no services. Game.Dispose is told it already ran, so only
    // what CasaEngineGame releases itself runs.
    private static void DisposeGame(RenderTargetPool pool)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        GC.SuppressFinalize(game);
        typeof(Game).GetField("_isDisposed", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, true);
        typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.RenderTargetPool)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, pool);

        typeof(CasaEngineGame).GetMethod("Dispose", BindingFlags.Instance | BindingFlags.NonPublic, new[] { typeof(bool) })!
            .Invoke(game, new object[] { true });
    }
}
