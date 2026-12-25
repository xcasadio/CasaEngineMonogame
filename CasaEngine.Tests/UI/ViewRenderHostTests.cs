using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The host of a view interface listens to the game, which outlives the views. Once released, the game holds no reference to
/// it: an interface remade for each world would otherwise add subscribers without end.
/// </summary>
public class ViewRenderHostTests
{
    private sealed class NoInput : IWindowInputSource
    {
        public WindowInputSnapshot GetSnapshot() => default;
    }

    [Fact]
    public void AReleasedHost_LeavesNoSubscriberOnTheGame()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var surface = new BackBufferSurface(new Rectangle(0, 0, 320, 200));
        var first = new ViewRenderHost(game, surface, new NoInput());
        var second = new ViewRenderHost(game, surface, new NoInput());
        Assert.Equal(2, SubscriberCount(game, "PreviewUpdate"));
        Assert.Equal(2, SubscriberCount(game, "EndUpdate"));

        first.Dispose();
        Assert.Equal(1, SubscriberCount(game, "PreviewUpdate"));
        Assert.Equal(1, SubscriberCount(game, "EndUpdate"));

        second.Dispose();
        second.Dispose();
        Assert.Equal(0, SubscriberCount(game, "PreviewUpdate"));
        Assert.Equal(0, SubscriberCount(game, "EndUpdate"));
    }

    [Fact]
    public void ALiveHost_ForwardsTheEventsOfTheGame_AndAReleasedOneDoesNot()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var host = new ViewRenderHost(game, new BackBufferSurface(new Rectangle(0, 0, 320, 200)), new NoInput());
        int previews = 0;
        int ends = 0;
        host.PreviewUpdate += (_, _) => previews++;
        host.EndUpdate += (_, _) => ends++;

        Raise(game);
        host.Dispose();
        Raise(game);

        Assert.Equal(1, previews);
        Assert.Equal(1, ends);
    }

    [Fact]
    public void LookingForTheViewOfASurface_AllocatesNothing()
    {
        var surface = new BackBufferSurface(new Rectangle(0, 0, 64, 64));
        var world = new CasaEngine.Framework.Scene.World.World();
        var views = new List<RenderView>
        {
            new(world, null!, new BackBufferSurface(new Rectangle(0, 0, 64, 64))),
            new(world, null!, surface)
        };
        Assert.Same(views[1], ViewRenderHost.FindView(views, surface));

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            ViewRenderHost.FindView(views, surface);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    private static void Raise(CasaEngineGame game)
    {
        (EventField(game, "PreviewUpdate") as EventHandler<TimeSpan>)?.Invoke(game, TimeSpan.Zero);
        (EventField(game, "EndUpdate") as EventHandler<EventArgs>)?.Invoke(game, EventArgs.Empty);
    }

    private static int SubscriberCount(CasaEngineGame game, string name) => EventField(game, name)?.GetInvocationList().Length ?? 0;

    private static Delegate? EventField(CasaEngineGame game, string name)
        => (Delegate?)typeof(CasaEngineGame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(game);
}
