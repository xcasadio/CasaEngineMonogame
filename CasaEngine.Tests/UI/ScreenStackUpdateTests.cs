using CasaEngine.Framework.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The order of <see cref="ScreenStack.Update"/> when screens leave or join the stack during it (ADR-0405): no screen that
/// stays on the stack is skipped, a screen removed before the loop reaches it is not updated, and a screen pushed during
/// the loop is updated on the same frame. The screens own no window, so the stack needs no <see cref="UIRoot"/>.
/// </summary>
public sealed class ScreenStackUpdateTests
{
    private readonly ScreenStack _stack = new(null);
    private readonly GameTime _gameTime = new();

    [Fact]
    public void AScreenThatRemovesItself_DuringItsUpdate_SkipsNoScreenAboveIt()
    {
        var a = Push("A");
        var b = Push("B");
        var c = Push("C");
        a.OnUpdate = () => _stack.Remove(a);

        _stack.Update(_gameTime);

        Assert.Equal(1, a.Updates);
        Assert.Equal(1, b.Updates);
        Assert.Equal(1, c.Updates);
        Assert.Equal(new IUIScreen[] { b, c }, _stack.Screens);
        Assert.Equal(1, a.Hides);
    }

    [Fact]
    public void AScreenThatPopsItself_DuringItsUpdate_SkipsNothing()
    {
        var a = Push("A");
        var b = Push("B");
        b.OnUpdate = () => Assert.Same(b, _stack.Pop());

        _stack.Update(_gameTime);

        Assert.Equal(1, a.Updates);
        Assert.Equal(1, b.Updates);
        Assert.Equal(new IUIScreen[] { a }, _stack.Screens);
    }

    [Fact]
    public void AScreenThatRemovesAnUpdatedScreen_SkipsNoScreenAboveIt()
    {
        var a = Push("A");
        var b = Push("B");
        var c = Push("C");
        b.OnUpdate = () => _stack.Remove(a);

        _stack.Update(_gameTime);

        Assert.Equal(1, a.Updates);
        Assert.Equal(1, b.Updates);
        Assert.Equal(1, c.Updates);
        Assert.Equal(new IUIScreen[] { b, c }, _stack.Screens);
    }

    [Fact]
    public void AScreenRemovedBeforeTheLoopReachesIt_IsNotUpdated_AndTheNextOneIs()
    {
        var a = Push("A");
        var b = Push("B");
        var c = Push("C");
        a.OnUpdate = () => _stack.Remove(b);

        _stack.Update(_gameTime);

        Assert.Equal(1, a.Updates);
        Assert.Equal(0, b.Updates);
        Assert.Equal(1, c.Updates);
    }

    [Fact]
    public void AScreenThatClearsTheStack_EndsTheLoop()
    {
        var a = Push("A");
        var b = Push("B");
        a.OnUpdate = () => _stack.Clear();

        _stack.Update(_gameTime);

        Assert.Equal(1, a.Updates);
        Assert.Equal(0, b.Updates);
        Assert.Empty(_stack.Screens);
    }

    [Fact]
    public void AScreenPushedDuringTheLoop_IsUpdatedOnTheSameFrame()
    {
        var a = Push("A");
        var b = new CountingScreen("B");
        a.OnUpdate = () => _stack.Push(b);

        _stack.Update(_gameTime);

        Assert.Equal(1, b.Updates);
    }

    [Fact]
    public void AScreenThatPushesAnotherAndThenRemovesItself_LetsTheNewOneUpdateOnTheSameFrame()
    {
        var a = Push("A");
        var b = new CountingScreen("B");
        a.OnUpdate = () =>
        {
            _stack.Push(b);
            _stack.Remove(a);
        };

        _stack.Update(_gameTime);

        Assert.Equal(1, b.Updates);
        Assert.Equal(new IUIScreen[] { b }, _stack.Screens);
    }

    [Fact]
    public void AScreenThatRemovesItselfAndThenPushesAnother_LetsTheNewOneUpdateOnTheSameFrame()
    {
        var a = Push("A");
        var b = new CountingScreen("B");
        a.OnUpdate = () =>
        {
            _stack.Remove(a);
            _stack.Push(b);
        };

        _stack.Update(_gameTime);

        Assert.Equal(1, b.Updates);
        Assert.Equal(new IUIScreen[] { b }, _stack.Screens);
    }

    [Fact]
    public void ARemovalUnderAModalScreen_SkipsNoScreenAtOrAboveIt()
    {
        var frozen = Push("Frozen");
        var modal = Push("Modal", blocks: true);
        var top = Push("Top");
        modal.OnUpdate = () => _stack.Remove(frozen);

        _stack.Update(_gameTime);

        Assert.Equal(0, frozen.Updates);
        Assert.Equal(1, modal.Updates);
        Assert.Equal(1, top.Updates);
    }

    [Fact]
    public void ARemovalOutsideTheLoop_ChangesNothingForTheNextUpdate()
    {
        var a = Push("A");
        var b = Push("B");
        var c = Push("C");
        a.OnUpdate = () => _stack.Remove(a);
        _stack.Update(_gameTime);

        _stack.Remove(b);
        _stack.Update(_gameTime);

        Assert.Equal(1, a.Updates);
        Assert.Equal(1, b.Updates);
        Assert.Equal(2, c.Updates);
    }

    [Fact]
    public void Update_AllocatesNothing()
    {
        Push("A");
        Push("B", blocks: true);
        Push("C");
        _stack.Update(_gameTime);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            _stack.Update(_gameTime);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    private CountingScreen Push(string name, bool blocks = false)
    {
        var screen = new CountingScreen(name) { Blocks = blocks };
        _stack.Push(screen);
        return screen;
    }

    /// <summary>A screen with no window that counts its updates and can act on the stack during one.</summary>
    private sealed class CountingScreen : IUIScreen
    {
        public CountingScreen(string name) => Name = name;

        public string Name { get; }

        public bool Blocks { get; init; }

        public Action? OnUpdate { get; set; }

        public int Updates { get; private set; }

        public int Hides { get; private set; }

        public UILayer Layer => UILayer.HUD;

        public bool IsModal => Blocks;

        public bool BlocksViewsBelow => Blocks;

        public void Initialize(UIRoot root)
        {
        }

        public void Show()
        {
        }

        public void Hide() => Hides++;

        public void Update(GameTime gameTime)
        {
            Updates++;
            OnUpdate?.Invoke();
        }

        public IEnumerable<MGWindow> GetWindows() => Array.Empty<MGWindow>();

        public override string ToString() => Name;
    }
}
