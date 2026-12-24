using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>A view that is gone must not stay alive through the events of the game.</summary>
public class ViewRenderHostLifetimeTests
{
    [Fact]
    public void A_disposed_host_is_released_by_the_game()
    {
        var game = CreateGame();
        WeakReference host = CreateAndDispose(game);

        Collect();

        Assert.False(host.IsAlive);
        GC.KeepAlive(game);
    }

    // Control: the same host dies once the game no longer calls it, so only the events hold it.
    [Fact]
    public void Without_the_events_of_the_game_the_host_is_released()
    {
        var game = CreateGame();
        WeakReference host = CreateAndDispose(game);
        foreach (string name in new[] { "PreviewUpdate", "EndUpdate" })
            typeof(CasaEngineGame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, null);

        Collect();

        Assert.False(host.IsAlive);
        GC.KeepAlive(game);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndDispose(CasaEngineGame game)
    {
        var host = new ViewRenderHost(game, new StubSurface(), new StubWindowInputSource());
        host.Dispose();
        return new WeakReference(host);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static CasaEngineGame CreateGame()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        GC.SuppressFinalize(game);
        return game;
    }

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private sealed class StubWindowInputSource : IWindowInputSource
    {
        public WindowInputSnapshot GetSnapshot() => WindowInputSnapshot.Empty;
    }

    private sealed class StubSurface : IRenderSurface
    {
        public bool IsBackBuffer => false;
        public Rectangle ViewportRect => new(0, 0, 320, 240);
        public RenderTarget2D RenderTarget => null;
        public void Apply(GraphicsDevice graphicsDevice) { }
        public void Restore(GraphicsDevice graphicsDevice) { }
    }
}
