using CasaEngine.Engine.Input;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.XAML;
using MGUI.Shared.Assets;
using MGUI.Shared.Input.Semantic;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace CasaEngine.Tests.UI;

/// <summary>
/// A screen written in code acts on the UI cancel action (ADR-0420): after the focused element, the screen at the top of the
/// highest layer gets a press of <c>Cancel</c> nothing consumed when it is an <see cref="IUIScreenCancelHandler"/>. Every press
/// goes through <see cref="UIRoot.RunFrame"/> and a navigation read from a mapping that binds <c>Cancel</c> to X, with the two
/// hooks <see cref="UIRoot"/> sets, on a headless desktop.
/// </summary>
[Collection(CasaEngine.Tests.Input.KeyboardLayoutCollection.Name)]
public sealed class UIScreenCancelHandlerTests : IDisposable
{
    private const string Header = """xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="320" Height="200" """;

    private readonly string _root = Directory.CreateTempSubdirectory("code-screen-cancel-").FullName;
    private readonly List<string> _calls = new();
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly ScreenStack _stack = new(null);
    private readonly UIScreenActionContext _context;
    private readonly Action _reportCancel;
    private readonly Func<InputAction, bool> _submitOrCancel;
    private int _frame;
    private int _cancelsNotHandled;

    public UIScreenCancelHandlerTests()
    {
        var inner = HeadlessUiTestHarness.NewDesktop().Runtime.AssetProvider;
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768, new VideoProvider(inner));
        _reportCancel = () =>
        {
            _cancelsNotHandled++;
            UIRoot.ReportCancelToTopScreen(_stack);
        };
        _submitOrCancel = action => UIRoot.HandleSubmitOrCancel(_stack, action);

        _context = new UIScreenActionContext
        {
            ScreenExists = _ => false,
            WorldExists = _ => false,
            AcquireSound = _ => throw new NotSupportedException(),
            IsTopScreen = screen => ReferenceEquals(_stack.Top, screen),
            OpenScreen = _ => { },
            CloseScreen = _ => _calls.Add("close"),
            ChangeWorld = _ => { },
            PlaySound = _ => { },
            Quit = () => _calls.Add("quit"),
            StartFade = _ => { },
            IsFadeRunning = () => false,
            HasUIInputMapping = true,
        };
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void AMenuWhoseFocusedButtonDoesNotConsume_GetsThePressOnce_OnTheSameFrame()
    {
        var menu = Push(new CodeMenu(_desktop));
        var navigation = Ready();
        Assert.True(menu.Window.TryGetElementByName("btnClose", out MGButton button));
        button.Focus();
        Settle(navigation);
        Assert.Same(button, _desktop.FocusedKeyboardHandler);

        Step(navigation, new KeyboardState(Keys.X));
        Assert.Equal(1, menu.Cancels);

        Step(navigation);
        Assert.Equal(1, menu.Cancels);
    }

    [Fact]
    public void AnOpenComboBox_ClosesFirst_AndASecondPressReachesTheMenu()
    {
        var menu = Push(new CodeMenu(_desktop));
        var navigation = Ready();
        var combo = new MGComboBox<string>(menu.Window);
        combo.SetItemsSource(new List<string> { "One", "Two" });
        Assert.True(menu.Panel.TryAddChild(combo));
        Settle(navigation);
        combo.Focus();
        Step(navigation);
        Assert.Same(combo, _desktop.FocusedKeyboardHandler);
        combo.IsDropdownOpen = true;
        Step(navigation);

        Press(navigation, Keys.X);

        Assert.False(combo.IsDropdownOpen);
        Assert.Equal(0, menu.Cancels);

        Press(navigation, Keys.X);

        Assert.Equal(1, menu.Cancels);
    }

    [Fact]
    public void AKeyTheFocusedTextBoxKeeps_DoesNotReachTheMenu()
    {
        var menu = Push(new CodeMenu(_desktop));
        var navigation = Ready(cancelKey: Keys.Space);
        var textBox = new MGTextBox(menu.Window);
        Assert.True(menu.Panel.TryAddChild(textBox));
        Settle(navigation);
        textBox.Focus();
        Step(navigation);
        Assert.Same(textBox, _desktop.FocusedKeyboardHandler);

        Press(navigation, Keys.Space);

        Assert.Equal(0, menu.Cancels);
    }

    [Fact]
    public void AScreenOfALowerLayerPushedAfterTheMenu_DoesNotTakeThePress()
    {
        var menu = Push(new CodeMenu(_desktop));
        var hud = Push(new CodeMenu(_desktop, UILayer.HUD));
        var navigation = Ready();

        Press(navigation, Keys.X);

        Assert.Equal(1, menu.Cancels);
        Assert.Equal(0, hud.Cancels);
    }

    [Fact]
    public void ATopScreenThatIsNoCancelHandler_LetsNoScreenOfALowerLayerHaveThePress()
    {
        var menu = Push(new CodeMenu(_desktop));
        Push(new PlainScreen(_desktop, UILayer.Modal));
        var navigation = Ready();

        Press(navigation, Keys.X);

        Assert.Equal(0, menu.Cancels);
    }

    [Fact]
    public void AFalseReturn_SendsThePressToNoOtherScreen()
    {
        var below = Push(new CodeMenu(_desktop));
        var top = Push(new CodeMenu(_desktop) { Result = false });
        var navigation = Ready();

        Press(navigation, Keys.X);

        Assert.Equal(1, top.Cancels);
        Assert.Equal(0, below.Cancels);
    }

    [Fact]
    public void AMenuThatLeavesTheStackDuringTheCall_DoesNotPassThePressToTheMenuItUncovers()
    {
        var below = Push(new CodeMenu(_desktop));
        var top = Push(new CodeMenu(_desktop));
        top.OnCancel = () => Remove(top);
        var navigation = Ready();

        Press(navigation, Keys.X);

        Assert.Equal(1, top.Cancels);
        Assert.Equal(0, below.Cancels);
        Assert.Same(below, _stack.Top);
    }

    [Fact]
    public void AKeyHeldTwoSeconds_CountsOnce()
    {
        var menu = Push(new CodeMenu(_desktop));
        var navigation = Ready();

        // 125 frames of 16 ms: two seconds of elapsed time.
        for (int i = 0; i < 125; i++)
        {
            Step(navigation, new KeyboardState(Keys.X));
        }

        Step(navigation);

        Assert.Equal(1, menu.Cancels);
    }

    [Fact]
    public void ASubMenuClosedByThePress_LeavesTheUncoveredMenuNothing_UntilTheKeyIsPressedAgain()
    {
        var menu = Push(new CodeMenu(_desktop));
        var subMenu = Push(new CodeMenu(_desktop));
        subMenu.OnCancel = () => Remove(subMenu);
        var navigation = Ready();

        for (int i = 0; i < 60; i++)
        {
            Step(navigation, new KeyboardState(Keys.X));
        }

        Assert.Equal(1, subMenu.Cancels);
        Assert.Equal(0, menu.Cancels);

        Step(navigation);
        Press(navigation, Keys.X);

        Assert.Equal(1, menu.Cancels);
    }

    [Fact]
    public void WhileTheMenuSuspendsTheNavigation_NothingReachesIt_AndAKeyHeldSinceThenCountsAfterItsRelease()
    {
        var menu = Push(new CodeMenu(_desktop) { Suspended = true });
        var navigation = Ready();

        Press(navigation, Keys.X);
        Assert.Equal(0, menu.Cancels);

        Step(navigation, new KeyboardState(Keys.X));
        menu.Suspended = false;
        for (int i = 0; i < 10; i++)
        {
            Step(navigation, new KeyboardState(Keys.X));
        }

        Assert.Equal(0, menu.Cancels);

        Step(navigation);
        Press(navigation, Keys.X);

        Assert.Equal(1, menu.Cancels);
    }

    [Fact]
    public void ADataDrivenScreenAtTheTop_KeepsItsCancelCommand_AndTheMenuBelowGetsNothing()
    {
        var menu = Push(new CodeMenu(_desktop));
        Push(BuildDataDriven(Markup("""<TextBlock Name="lbl" Text="Over" />""")));
        var navigation = Ready();

        Press(navigation, Keys.X);

        Assert.Equal(new[] { "close" }, _calls);
        Assert.Equal(0, menu.Cancels);
    }

    [Fact]
    public void ADataDrivenScreenPushedLast_KeepsTheCancel_EvenBelowTheLayerOfACodeScreen()
    {
        // Two target rules (ADR-0420): the data-driven path reads the last screen pushed, whatever its layer, and stays exclusive.
        var modal = Push(new CodeMenu(_desktop, UILayer.Modal));
        Push(BuildDataDriven(Markup("""<TextBlock Name="lbl" Text="Under" />""")));
        var navigation = Ready();

        Press(navigation, Keys.X);

        Assert.Equal(new[] { "close" }, _calls);
        Assert.Equal(0, modal.Cancels);
    }

    [Fact]
    public void APressThatSkipsAVideo_IsConsumed_AndReachesNoScreen()
    {
        var menu = Push(new CodeMenu(_desktop));
        var screen = Push(BuildDataDriven(Markup("""<Video Name="vid" SourceName="clip" IsSkippable="True" />""")));
        var navigation = Ready();
        Assert.True(Assert.Single(screen.GetWindows()).TryGetElementByName("vid", out MGVideo video));
        Assert.True(video.IsPlaying);

        Press(navigation, Keys.X);

        Assert.False(video.IsPlaying);
        Assert.Empty(_calls);
        Assert.Equal(0, menu.Cancels);
    }

    [Fact]
    public void AModalDialogueBoxAboveTheMenu_IgnoresTheCancel_AndTheMenuGetsNothing()
    {
        var menu = Push(new CodeMenu(_desktop));
        var service = new DialogueService();
        int closeRequests = 0;
        var box = new DialogueScreen(service, () => closeRequests++) { CharactersPerSecond = 10f };
        box.BuildWindow(_desktop);
        _desktop.Windows.Add(box.WindowForTests);
        _stack.PushBuilt(box);
        box.Show();
        service.ShowLine(new DialogueLine("A line typed slowly."));
        var navigation = Ready();
        Assert.True(box.IsRevealing);

        Press(navigation, Keys.X);

        Assert.True(box.IsRevealing);
        Assert.False(box.IsClosing);
        Assert.Equal(0, closeRequests);
        // The press did reach the engine's step that chooses a screen: the box, not the desktop, kept it from the menu.
        Assert.Equal(1, _cancelsNotHandled);
        Assert.Equal(0, menu.Cancels);
    }

    [Fact]
    public void WithoutAUIInputMapping_TheMenuGetsNothing()
    {
        var menu = Push(new CodeMenu(_desktop));
        for (int i = 0; i < 4; i++)
        {
            Step(null);
        }

        // MGUI reads Escape as Cancel through its own tables, which have no hook for the engine.
        Step(null, new KeyboardState(Keys.Escape));
        Step(null);

        Assert.Equal(0, menu.Cancels);
    }

    [Fact]
    public void ChoosingAndCallingTheScreen_AHundredTimes_AllocatesNothing()
    {
        var menu = Push(new CodeMenu(_desktop));
        Push(new CodeMenu(_desktop, UILayer.HUD));
        UIRoot.ReportCancelToTopScreen(_stack);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            UIRoot.ReportCancelToTopScreen(_stack);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(101, menu.Cancels);
    }

    private T Push<T>(T screen) where T : IUIScreen
    {
        _stack.PushBuilt(screen);
        return screen;
    }

    private void Remove(IUIScreen screen)
    {
        _stack.RemoveBuilt(screen);
        foreach (var window in screen.GetWindows())
        {
            _desktop.Windows.Remove(window);
        }
    }

    /// <summary>The navigation with the two hooks <see cref="UIRoot"/> sets, after a few frames that let the focus settle.</summary>
    private UINavigationInput Ready(Keys cancelKey = Keys.X)
    {
        var mapping = new ButtonsMapping { Name = "ui-mapping" };
        mapping.Buttons.Add(Entry("Submit", Keys.Z));
        mapping.Buttons.Add(Entry("Cancel", cancelKey));
        mapping.Buttons.Add(Entry("NavigateUp", Keys.Up));
        mapping.Buttons.Add(Entry("NavigateDown", Keys.Down));
        mapping.Buttons.Add(Entry("NavigateLeft", Keys.Left));
        mapping.Buttons.Add(Entry("NavigateRight", Keys.Right));

        var navigation = new UINavigationInput(_desktop, mapping)
        {
            CancelNotHandled = _reportCancel,
            SubmitOrCancelActionPressed = _submitOrCancel,
        };

        Settle(navigation);
        return navigation;
    }

    private static InputMapping Entry(string name, Keys key)
        => new() { Name = name, KeyButton = new KeyButton(key), AlternativeKeyButton = new KeyButton() };

    private void Settle(UINavigationInput navigation)
    {
        for (int i = 0; i < 4; i++)
        {
            Step(navigation);
        }
    }

    private void Press(UINavigationInput navigation, Keys key)
    {
        Step(navigation, new KeyboardState(key));
        Step(navigation);
    }

    /// <summary>One frame of 16 ms through <see cref="UIRoot.RunFrame"/>, the code <see cref="UIRoot.Update"/> runs.</summary>
    private void Step(UINavigationInput navigation, KeyboardState keyboard = default)
    {
        _frame++;
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(16 * _frame),
            TimeSpan.FromMilliseconds(16),
            new MouseState(-100, -100, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            keyboard));
        UIRoot.RunFrame(_desktop, navigation, _stack, new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));
    }

    private static string Markup(string content)
        => $"""
            <Window {Header}>
              <StackPanel Orientation="Vertical" Spacing="8" Padding="16">
                <Button Name="btnPlay" CommandName="Play" Content="Play" />
                {content}
              </StackPanel>
            </Window>
            """;

    /// <summary>A data-driven screen whose <c>cancel_command</c> closes it, which <see cref="_calls"/> records.</summary>
    private DataDrivenScreen BuildDataDriven(string markup)
    {
        string envelopePath = Path.Combine(_root, $"screen{_stack.Screens.Count}.uiscreen");
        string xamlFile = $"screen{_stack.Screens.Count}.xaml";
        File.WriteAllText(Path.Combine(_root, xamlFile), markup);
        var asset = new UIScreenAsset { SourceXamlFile = xamlFile, DefaultFocus = "btnPlay", CancelCommand = "Back" };
        asset.UICommands.Add(Command("Play", "quit"));
        asset.UICommands.Add(Command("Back", "close_screen"));

        var screen = new DataDrivenScreen(asset, envelopePath, _context);
        _desktop.Windows.Add(screen.BuildWindow(_desktop));
        return screen;
    }

    private static UIScreenCommandData Command(string name, string actionType)
    {
        var holder = new UIScreenAsset();
        holder.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "holder",
            ["ui_commands"] = new JArray(new JObject
            {
                ["name"] = name,
                ["actions"] = new JArray(new JObject { ["type"] = actionType }),
            }),
        });

        return Assert.Single(holder.UICommands);
    }

    /// <summary>A menu written in code that counts the cancel presses it gets.</summary>
    private sealed class CodeMenu : XamlUIScreenBase, IUIScreenCancelHandler
    {
        private readonly UILayer _layer;

        public CodeMenu(MGDesktop desktop, UILayer layer = UILayer.Menu)
            : base(XamlDocumentSource.FromString(
                $"""
                 <Window {Header}>
                   <StackPanel Name="panel" Orientation="Vertical" Spacing="8" Padding="16">
                     <Button Name="btnClose" Content="Close" />
                   </StackPanel>
                 </Window>
                 """,
                "code-menu.xaml"))
        {
            _layer = layer;
            desktop.Windows.Add(BuildWindow(desktop));
        }

        public override UILayer Layer => _layer;

        public override bool IsNavigationSuspended => Suspended;

        public bool Suspended { get; set; }

        public bool Result { get; set; } = true;

        public Action OnCancel { get; set; }

        public int Cancels { get; private set; }

        public new MGWindow Window => base.Window;

        public MGStackPanel Panel => FindControl<MGStackPanel>("panel");

        public bool HandleCancel()
        {
            Cancels++;
            OnCancel?.Invoke();
            return Result;
        }

        protected override void OnWindowLoaded(MGWindow window)
        {
        }
    }

    /// <summary>A screen written in code that does not act on the cancel action.</summary>
    private sealed class PlainScreen : XamlUIScreenBase
    {
        private readonly UILayer _layer;

        public PlainScreen(MGDesktop desktop, UILayer layer)
            : base(XamlDocumentSource.FromString($"""<Window {Header} />""", "plain-screen.xaml"))
        {
            _layer = layer;
            desktop.Windows.Add(BuildWindow(desktop));
        }

        public override UILayer Layer => _layer;

        protected override void OnWindowLoaded(MGWindow window)
        {
        }
    }

    private sealed class VideoProvider(IUIAssetProvider inner) : IUIAssetProvider, IUIVideoCreationScope
    {
        private List<IUIVideo> _scope;

        public void BeginVideoCreationScope(List<IUIVideo> created) => _scope = created;

        public void EndVideoCreationScope() => _scope = null;

        public IUIImageResource LoadImage(string assetName) => inner.LoadImage(assetName);

        public bool TryLoadImage(string assetName, out IUIImageResource image) => inner.TryLoadImage(assetName, out image);

        public bool TryCreateVideo(string name, out IUIVideo video)
        {
            video = new FakeVideo();
            _scope?.Add(video);
            return true;
        }
    }

    /// <summary>Never ends by itself, and shows no image.</summary>
    private sealed class FakeVideo : IUIVideo
    {
        public IUIImageResource CurrentImage => null;

        public Rectangle? CurrentSourceRect => null;

        public bool IsEnded => false;

        public void Advance(TimeSpan elapsed)
        {
        }

        public void Restart()
        {
        }

        public void Dispose()
        {
        }
    }
}
