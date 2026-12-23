using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.UI;

/// <summary>The states of <see cref="GameScreenManager"/>: its end of session and the views a transition reaches.</summary>
public class GameScreenManagerTests
{
    private readonly ViewManager _viewManager = new();
    private readonly GameScreenManager _screenManager;

    public GameScreenManagerTests()
    {
        _screenManager = new GameScreenManager(_viewManager);
    }

    [Fact]
    public void WithoutDefaultViews_ATransitionReachesEveryView()
    {
        var (_, first) = AddView();
        var (_, second) = AddView();
        _screenManager.RegisterFactory("Splash", () => new EmptyScreen());

        _screenManager.TransitionTo("Splash");

        Assert.Single(first.Pushed);
        Assert.Single(second.Pushed);
    }

    [Fact]
    public void WithDefaultViews_ATransitionReachesThemOnly()
    {
        var (game, gameUI) = AddView();
        var (_, previewUI) = AddView();
        _screenManager.DefaultViews = () => [game];
        _screenManager.RegisterFactory("Splash", () => new EmptyScreen());

        _screenManager.TransitionTo("Splash");

        Assert.Single(gameUI.Pushed);
        Assert.Empty(previewUI.Pushed);
    }

    [Fact]
    public void WithDefaultViews_ATransitionWithTargetViewsReachesTheTargets()
    {
        var (game, gameUI) = AddView();
        var (other, otherUI) = AddView();
        _screenManager.DefaultViews = () => [game];
        _screenManager.RegisterFactory("Splash", () => new EmptyScreen());

        _screenManager.TransitionTo("Splash", [other.Id]);

        Assert.Empty(gameUI.Pushed);
        Assert.Single(otherUI.Pushed);
    }

    [Fact]
    public void TheSameState_OpensAgainAfterAReset()
    {
        var (_, ui) = AddView();
        _screenManager.RegisterFactory("Splash", () => new EmptyScreen());
        _screenManager.TransitionTo("Splash");
        _screenManager.TransitionTo("Splash");
        Assert.Single(ui.Pushed);

        _screenManager.Reset();
        Assert.Null(_screenManager.CurrentState);
        _screenManager.RegisterFactory("Splash", () => new EmptyScreen());
        _screenManager.TransitionTo("Splash");

        Assert.Equal(2, ui.Pushed.Count);
    }

    [Fact]
    public void AReset_ForgetsTheFactories()
    {
        var (_, ui) = AddView();
        _screenManager.RegisterFactory("Splash", () => new EmptyScreen());

        _screenManager.Reset();
        _screenManager.TransitionTo("Splash");

        Assert.Empty(ui.Pushed);
        Assert.False(_screenManager.UnregisterFactory("Splash"));
    }

    [Fact]
    public void ARemovedFactory_CreatesNoScreenAnyMore()
    {
        var (_, ui) = AddView();
        _screenManager.RegisterFactory("Splash", () => new EmptyScreen());

        Assert.True(_screenManager.UnregisterFactory("splash"));
        _screenManager.TransitionTo("Splash");

        Assert.Empty(ui.Pushed);
    }

    [Fact]
    public void AScreenThatCreatesAViewWhileItOpens_DoesNotBreakTheTransition()
    {
        var (_, ui) = AddView();
        _screenManager.RegisterFactory("Garage", () =>
        {
            AddView();
            return new EmptyScreen();
        });

        _screenManager.TransitionTo("Garage");

        Assert.Single(ui.Pushed);
        Assert.Equal(2, _viewManager.Views.Count);
    }

    private (RenderView View, FirstScreenTests.StubUIViewRuntime UI) AddView()
    {
        var ui = new FirstScreenTests.StubUIViewRuntime();
        var view = new RenderView(new World(), new PerspectiveCameraComponent(), new BackBufferSurface(new Rectangle(0, 0, 320, 200))) { UIView = ui };
        _viewManager.Add(view);
        return (view, ui);
    }

    private sealed class EmptyScreen : IUIScreen
    {
        public UILayer Layer => UILayer.Menu;
        public bool IsModal => false;
        public bool BlocksViewsBelow => false;
        public void Initialize(UIRoot root) { }
        public void Show() { }
        public void Hide() { }
        public void Update(GameTime gameTime) { }
        public IEnumerable<MGWindow> GetWindows() => [];
    }
}
