using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// <c>FirstScreenName</c> opens a screen once, in the runtime only (ADR-0078). <c>UpdateWorld</c> needs a game, so
/// these tests drive <see cref="GameManager.OpenFirstScreen"/> directly with a stand-in view and factory.
/// </summary>
public class FirstScreenTests
{
    private readonly GameManager _gameManager = new(null);
    private readonly List<string> _created = new();

    [Fact]
    public void TheDesignResolution_ExistsOnlyWhenTheProjectSetsScaleUI()
    {
        Assert.Null(GameManager.DesignResolutionOf(null));
        Assert.Null(GameManager.DesignResolutionOf(new VirtualResolutionSettings { Width = 320, Height = 180 }));
        Assert.Equal(
            new Point(320, 180),
            GameManager.DesignResolutionOf(new VirtualResolutionSettings { Width = 320, Height = 180, ScaleUI = true }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void AnEmptyName_OpensNothing_EvenWithoutAView(string? name)
    {
        _gameManager.OpenFirstScreen(GameplayExecutionPolicies.Runtime, name!, Create);

        Assert.Empty(_created);
    }

    [Fact]
    public void InTheRuntime_TheNamedScreenIsPushedOnTheActiveView()
    {
        var view = AddView();

        _gameManager.OpenFirstScreen(GameplayExecutionPolicies.Runtime, "Main Menu", Create);

        Assert.Equal(new[] { "Main Menu" }, _created);
        Assert.Single(view.Pushed);
    }

    [Fact]
    public void TheFirstScreen_OpensOnce()
    {
        var view = AddView();

        _gameManager.OpenFirstScreen(GameplayExecutionPolicies.Runtime, "Main Menu", Create);
        _gameManager.OpenFirstScreen(GameplayExecutionPolicies.Runtime, "Main Menu", Create);

        Assert.Single(view.Pushed);
    }

    [Fact]
    public void InTheRuntime_WithoutAnActiveView_ItThrowsAndNamesTheScreen()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => _gameManager.OpenFirstScreen(GameplayExecutionPolicies.Runtime, "Main Menu", Create));

        Assert.Contains("Main Menu", error.Message);
    }

    [Fact]
    public void InTheRuntime_WithAViewThatHostsNoUI_ItThrows()
    {
        AddViewWithRuntime(null);

        Assert.Throws<InvalidOperationException>(
            () => _gameManager.OpenFirstScreen(GameplayExecutionPolicies.Runtime, "Main Menu", Create));
    }

    public static TheoryData<string> EditorPolicies() => new() { "preview", "simulation" };

    private static GameplayExecutionPolicy EditorPolicy(string name)
        => name == "preview" ? GameplayExecutionPolicies.EditorPreview : GameplayExecutionPolicies.EditorSimulation;

    [Theory]
    [MemberData(nameof(EditorPolicies))]
    public void InTheEditor_NoScreenIsPushed_DespiteAnActiveViewAndAName(string policy)
    {
        var view = AddView();

        _gameManager.OpenFirstScreen(EditorPolicy(policy), "Main Menu", Create);

        Assert.Empty(_created);
        Assert.Empty(view.Pushed);
    }

    [Theory]
    [MemberData(nameof(EditorPolicies))]
    public void InTheEditor_NoActiveView_IsNotAnError(string policy)
    {
        _gameManager.OpenFirstScreen(EditorPolicy(policy), "Main Menu", Create);

        Assert.Empty(_created);
    }

    [Fact]
    public void AScreenThatFailsToPush_IsDisposed_AndTheFailureGoesThrough()
    {
        var view = AddView();
        view.PushFailure = new InvalidOperationException("Bad envelope.");
        var screen = new StubScreen();

        var error = Assert.Throws<InvalidOperationException>(
            () => _gameManager.OpenFirstScreen(GameplayExecutionPolicies.Runtime, "Main Menu", (_, _) => screen));

        Assert.Same(view.PushFailure, error);
        Assert.True(screen.IsDisposed);
    }

    /// <summary>
    /// A real screen on the real caller: <c>on_open_command</c> runs inside the push (ADR-0082), so an action that throws
    /// leaves a screen that never reached a stack, and whatever it held is given back by the caller.
    /// </summary>
    [Fact]
    public void AnOpenCommandThatThrows_LeavesTheScreenDisposedByItsCaller_AndNoHoldBehind()
    {
        string root = Directory.CreateTempSubdirectory("first-screen-").FullName;

        try
        {
            var assetId = Guid.NewGuid();
            var info = new AssetInfo(assetId) { Name = "Menu", FileName = "menu.uiscreen" };
            File.WriteAllText(Path.Combine(root, "menu.xaml"), """
                <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="320" Height="200">
                  <Button Name="btnPlay" Content="Play" />
                </Window>
                """);
            File.WriteAllText(Path.Combine(root, "menu.uiscreen"), $$"""
                {
                  "id": "{{assetId}}",
                  "name": "Menu",
                  "source_xaml_file": "menu.xaml",
                  "on_open_command": "Open",
                  "fonts": [ "pixel" ],
                  "ui_commands": [
                    {
                      "name": "Open",
                      "actions": [
                        { "type": "play_sound", "target": "Confirm" },
                        { "type": "fade_screen", "layer": "AboveUI", "blend_mode": "Subtractive", "from": [ 0, 0, 0 ], "to": [ 255, 255, 255 ], "duration_seconds": 0.5 }
                      ]
                    }
                  ]
                }
                """);

            var manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(new ProjectSettings(), root, id => id == assetId ? info : null),
            };
            manager.RegisterAssetLoader(typeof(UIScreenAsset), new DataDrivenScreenTests.EnvelopeLoader());

            var soundId = Guid.NewGuid();
            using var soundOwner = manager.Register(soundId, new SoundAsset { Name = "Confirm" });
            AssetHandle<SoundAsset>? sound = null;
            var font = new FontHold();
            var context = new UIScreenActionContext
            {
                ScreenExists = static _ => false,
                WorldExists = static _ => false,
                AcquireSound = _ => sound = manager.Acquire<SoundAsset>(soundId),
                AcquireFont = _ => font,
                IsTopScreen = static _ => false,
                OpenScreen = static _ => { },
                CloseScreen = static _ => { },
                ChangeWorld = static _ => { },
                PlaySound = static _ => { },
                Quit = static () => { },
                StartFade = static _ => throw new InvalidOperationException("Fade refused."),
                IsFadeRunning = static () => false,
            };

            var (desktop, _) = HeadlessUiTestHarness.NewDesktop(1024, 768);
            var view = AddView();
            view.OnPush = screen => ((XamlUIScreenBase)screen).BuildWindow(desktop); // What ScreenStack.Push does first.

            var error = Assert.Throws<InvalidOperationException>(
                () => _gameManager.OpenFirstScreen(
                    GameplayExecutionPolicies.Runtime,
                    "Menu",
                    (_, _) => new DataDrivenScreen(manager, assetId.ToString(), context)));

            Assert.Equal("Fade refused.", error.Message);
            Assert.Empty(view.Pushed);
            Assert.Empty(desktop.Windows);
            Assert.True(sound!.IsDisposed);
            Assert.True(font.IsDisposed);
            Assert.Equal(1, manager.CollectUnreferenced()); // The envelope: the sound still has its owner.
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class FontHold : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    private IUIScreen Create(string name, IUIViewRuntime view)
    {
        _created.Add(name);
        return new StubScreen();
    }

    private StubUIViewRuntime AddView()
    {
        var runtime = new StubUIViewRuntime();
        AddViewWithRuntime(runtime);
        return runtime;
    }

    private void AddViewWithRuntime(IUIViewRuntime? runtime)
    {
        var bounds = new Rectangle(0, 0, 320, 200);
        _gameManager.ViewManager.Add(new RenderView(new CasaEngine.Framework.Scene.World.World(), new PerspectiveCameraComponent(), new StubRenderSurface(bounds))
        {
            Host = new StubViewHost(bounds),
            UIView = runtime!,
        });
    }

    private sealed class StubScreen : IUIScreen, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public UILayer Layer => UILayer.Menu;

        public bool IsModal => false;

        public bool BlocksViewsBelow => false;

        public void Initialize(UIRoot root)
        {
        }

        public void Show()
        {
        }

        public void Hide()
        {
        }

        public void Update(GameTime gameTime)
        {
        }

        public IEnumerable<MGWindow> GetWindows() => Enumerable.Empty<MGWindow>();

        public void Dispose() => IsDisposed = true;
    }

    private sealed class StubRenderSurface : IRenderSurface
    {
        public StubRenderSurface(Rectangle viewportRect)
        {
            ViewportRect = viewportRect;
        }

        public bool IsBackBuffer => false;

        public Rectangle ViewportRect { get; }

        public RenderTarget2D? RenderTarget => null;

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }
    }

    private sealed class StubViewHost : IViewHost, IViewScreenBoundsHost
    {
        public StubViewHost(Rectangle screenBounds)
        {
            ScreenBounds = screenBounds;
        }

        public ViewId ViewId => ViewId.Empty;

        public int Width => ScreenBounds.Width;

        public int Height => ScreenBounds.Height;

        public bool IsVisible => true;

        public Rectangle ScreenBounds { get; }

        public event Action<IViewHost, int, int>? Resized;

        public event Action<IViewHost>? Closed;

        public void NotifyResized(int newWidth, int newHeight)
        {
            Resized?.Invoke(this, newWidth, newHeight);
        }

        public void Dispose()
        {
            Closed?.Invoke(this);
        }
    }

    internal sealed class StubUIViewRuntime : IUIViewRuntime
    {
        public List<IUIScreen> Pushed { get; } = new();

        public Exception? PushFailure { get; set; }

        public Action? Disposed { get; set; }

        public Action<IUIScreen>? OnPush { get; set; }

        public bool IsPointerOverUI => false;

        public bool IsPointerCaptured => false;

        public bool IsKeyboardCaptured => false;

        public UIViewInputState InputState => new(false, false, false, IsModal);

        public bool HasModalInput => IsModal;

        public bool IsModal { get; set; }

        public UIViewMetrics Metrics { get; private set; } = new(new Point(1, 1), new Point(1, 1), 1.0f, Rectangle.Empty);

        public int Updates { get; private set; }

        public TimeSpan LastTotalTime { get; private set; }

        public void Update(GameTime gameTime)
        {
            LastTotalTime = gameTime.TotalGameTime;
            Updates++;
        }

        public void Draw()
        {
        }

        public void UpdateMetrics(UIViewMetrics metrics)
        {
            Metrics = metrics;
        }

        public void PushScreen(IUIScreen screen)
        {
            if (PushFailure != null)
            {
                throw PushFailure;
            }

            OnPush?.Invoke(screen);
            Pushed.Add(screen);
        }

        public IUIScreen? PopScreen() => null;

        public void RemoveScreen(IUIScreen screen)
        {
        }

        public void Dispose() => Disposed?.Invoke();
    }
}
