using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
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

    private sealed class HeldDevices : IWindowInputSource
    {
        public WindowInputSnapshot GetSnapshot() => new(
            new KeyboardState(Keys.A),
            new MouseState(MouseX, 20, Wheel, ButtonState.Pressed, ButtonState.Released, ButtonState.Released,
                ButtonState.Released, ButtonState.Released, HorizontalWheel));

        public int MouseX { get; set; } = 10;
        public int Wheel { get; set; } = 120;
        public int HorizontalWheel { get; set; }
    }

    /// <summary>A play session of the editor: the view of its host shows the game, another view previews something.</summary>
    private static (CasaEngineGame Game, ViewRenderHost GameView, ViewRenderHost Preview, HeldDevices Devices) NewHostedViews()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorFullGame);
        var main = HeadlessGameRig.NewView("Main");
        var preview = HeadlessGameRig.NewView("Preview");
        rig.Manager.Host = new HeadlessGameRig.StandInHost(main);
        rig.Manager.ViewManager.Add(main);
        rig.Manager.ViewManager.Add(preview);
        var devices = new HeldDevices();
        return (rig.Game, new ViewRenderHost(rig.Game, main.Surface, devices), new ViewRenderHost(rig.Game, preview.Surface, devices),
            devices);
    }

    [Fact]
    public void APausedGame_GetsNoUpdateOfItsInterfaceWhileAPreviewKeepsItsOwn()
    {
        var (game, gameView, preview, _) = NewHostedViews();
        int gameUpdates = 0;
        int previewUpdates = 0;
        gameView.PreviewUpdate += (_, _) => gameUpdates++;
        gameView.EndUpdate += (_, _) => gameUpdates++;
        preview.PreviewUpdate += (_, _) => previewUpdates++;
        preview.EndUpdate += (_, _) => previewUpdates++;

        game.SimulationClock.Pause();
        game.SimulationClock.BeginFrame(HeadlessGameRig.Time(), 1f / 60f);
        Raise(game);
        Assert.Equal((0, 2), (gameUpdates, previewUpdates));

        game.SimulationClock.RequestSteps(1);
        game.SimulationClock.BeginFrame(HeadlessGameRig.Time(), 1f / 60f);
        Raise(game);

        Assert.Equal((2, 4), (gameUpdates, previewUpdates));
    }

    [Fact]
    public void ToolsThatTakeTheInput_LeaveTheInterfaceOfTheGameAtRest()
    {
        var (game, gameView, preview, devices) = NewHostedViews();
        var before = gameView.GetMouseState();
        Assert.Equal(ButtonState.Pressed, before.LeftButton);

        game.DebugInputCapture = DebugInputCapture.Keyboard | DebugInputCapture.Mouse;
        devices.MouseX = 300;

        Assert.Empty(gameView.GetKeyboardState().GetPressedKeys());
        var mouse = gameView.GetMouseState();
        Assert.Equal(ButtonState.Released, mouse.LeftButton);
        Assert.Equal((before.X, before.Y, before.ScrollWheelValue), (mouse.X, mouse.Y, mouse.ScrollWheelValue));
        Assert.True(preview.GetKeyboardState().IsKeyDown(Keys.A));
        Assert.Equal(ButtonState.Pressed, preview.GetMouseState().LeftButton);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AWheelTurnedWhileTheInterfaceCouldNotSeeIt_DoesNotReachItAfterwards(bool paused)
    {
        var (game, gameView, preview, devices) = NewHostedViews();
        var before = gameView.GetMouseState();

        if (paused)
        {
            game.SimulationClock.Pause();
            game.SimulationClock.BeginFrame(HeadlessGameRig.Time(), 1f / 60f);
        }
        else
        {
            game.DebugInputCapture = DebugInputCapture.Mouse;
        }

        Raise(game);
        gameView.GetMouseState();
        devices.Wheel = 1320;
        devices.HorizontalWheel = 600;
        Raise(game);

        game.SimulationClock.Resume();
        game.SimulationClock.BeginFrame(HeadlessGameRig.Time(), 1f / 60f);
        game.DebugInputCapture = DebugInputCapture.None;
        Raise(game);
        var after = gameView.GetMouseState();

        Assert.Equal((before.ScrollWheelValue, before.HorizontalScrollWheelValue),
            (after.ScrollWheelValue, after.HorizontalScrollWheelValue));
        Assert.Equal(1320, preview.GetMouseState().ScrollWheelValue);

        // What is turned from there reaches it.
        devices.Wheel += 120;
        Assert.Equal(before.ScrollWheelValue + 120, gameView.GetMouseState().ScrollWheelValue);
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
