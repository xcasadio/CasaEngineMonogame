using CasaEngine.Engine.Input;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.XAML;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.UI;

/// <summary>
/// A screen written in code declares, through <see cref="IUIScreenInputPolicy"/>, that the navigation is suspended and which
/// directions navigate (ADR-0395), on a headless desktop through the very frame <see cref="UIRoot.RunFrame"/> runs.
/// </summary>
public sealed class UIScreenInputPolicyTests
{
    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
                Left="0" Top="0" Width="400" Height="200">
          <StackPanel Orientation="Horizontal" Spacing="16" Padding="16">
            <Button Name="btnLeft" Content="Left" />
            <Button Name="btnRight" Content="Right" />
          </StackPanel>
        </Window>
        """;

    private static readonly Point Away = new(-100, -100);

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private int _frame;

    public UIScreenInputPolicyTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        UIRoot.BlockPointerWhileSuspended(_desktop);
    }

    [Fact]
    public void ACodeScreenThatSuspends_RunsNoCommandOnSubmit_AndAClickDoesNotMoveTheFocus()
    {
        var navigation = NavigationOf(_desktop);
        var screen = Build();
        var stack = StackOf(screen);
        Settle(stack, navigation);
        screen.Right.Focus(KeyboardFocusSource.Programmatic);
        Step(stack, navigation);

        screen.Suspended = true;
        Step(stack, navigation);
        Assert.True(stack.IsNavigationSuspended);
        Assert.True(_desktop.IsNavigationInputSuspended);

        Tap(stack, navigation, Keys.Z);
        Click(stack, navigation, Centre(screen.Left));

        Assert.Equal(0, screen.RightPresses);
        Assert.Equal(0, screen.LeftPresses);
        Assert.Same(screen.Right, _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AfterTheSuspension_AKeyHeldThroughIt_ActsOnlyOnceReleased()
    {
        var navigation = NavigationOf(_desktop);
        var screen = Build();
        var stack = StackOf(screen);
        Settle(stack, navigation);
        screen.Right.Focus(KeyboardFocusSource.Programmatic);
        Step(stack, navigation);

        screen.Suspended = true;
        Step(stack, navigation, new KeyboardState(Keys.Z));
        Step(stack, navigation, new KeyboardState(Keys.Z));

        screen.Suspended = false;
        Step(stack, navigation, new KeyboardState(Keys.Z));
        Step(stack, navigation, new KeyboardState(Keys.Z));
        Assert.False(stack.IsNavigationSuspended);
        Assert.Equal(0, screen.RightPresses);

        Step(stack, navigation);
        Tap(stack, navigation, Keys.Z);

        Assert.Equal(1, screen.RightPresses);
    }

    [Fact]
    public void ACodeScreenThatDeclaresVertical_IgnoresLeft_AndAllMovesAgain()
    {
        var navigation = NavigationOf(_desktop);
        var screen = Build();
        var stack = StackOf(screen);
        Settle(stack, navigation);
        screen.Right.Focus(KeyboardFocusSource.Programmatic);
        Step(stack, navigation);

        screen.Directions = UIScreenNavigationDirections.Vertical;
        Tap(stack, navigation, Keys.Left);
        Assert.Equal(UIScreenNavigationDirections.Vertical, navigation.NavigationDirections);
        Assert.Same(screen.Right, _desktop.FocusedKeyboardHandler);

        screen.Directions = UIScreenNavigationDirections.All;
        Tap(stack, navigation, Keys.Left);
        Assert.Same(screen.Left, _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AScreenThatDoesNotImplementThePolicy_NeverSuspends_AndKeepsAllDirections()
    {
        var stack = new ScreenStack(null);
        stack.PushBuilt(new ScreenWithoutPolicy());

        Assert.False(stack.IsNavigationSuspended);
        Assert.Equal(UIScreenNavigationDirections.All, stack.NavigationDirections);
    }

    [Fact]
    public void AUIScreenBase_DeclaresNothingByDefault()
    {
        var screen = new PolicyScreen();

        Assert.False(screen.IsNavigationSuspended);
        Assert.Equal(UIScreenNavigationDirections.All, screen.NavigationDirections);
    }

    [Fact]
    public void ReadingThePolicyOfTheTop_AllocatesNothing()
    {
        var screen = Build();
        var stack = StackOf(screen);
        screen.Suspended = true;
        screen.Directions = UIScreenNavigationDirections.Horizontal;
        _ = stack.IsNavigationSuspended;
        _ = stack.NavigationDirections;

        long before = GC.GetAllocatedBytesForCurrentThread();
        bool suspended = false;
        for (int i = 0; i < 100; i++)
        {
            suspended |= stack.IsNavigationSuspended;
            suspended |= stack.NavigationDirections == UIScreenNavigationDirections.All;
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(suspended);
        Assert.Equal(0, allocated);
    }

    private CodeScreen Build()
    {
        var screen = new CodeScreen();
        _desktop.Windows.Add(screen.BuildWindow(_desktop));
        return screen;
    }

    private static ScreenStack StackOf(IUIScreen screen)
    {
        var stack = new ScreenStack(null);
        stack.PushBuilt(screen);
        return stack;
    }

    private static Point Centre(MGButton button)
        => button.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, button.LayoutBounds.Center);

    private static UINavigationInput NavigationOf(MGDesktop desktop)
    {
        var mapping = new ButtonsMapping { Name = "ui-mapping" };
        mapping.Buttons.Add(Entry("Submit", Keys.Z));
        mapping.Buttons.Add(Entry("Cancel", Keys.X));
        mapping.Buttons.Add(Entry("NavigateUp", Keys.Up));
        mapping.Buttons.Add(Entry("NavigateDown", Keys.Down));
        mapping.Buttons.Add(Entry("NavigateLeft", Keys.Left));
        mapping.Buttons.Add(Entry("NavigateRight", Keys.Right));
        return new UINavigationInput(desktop, mapping);
    }

    private static InputMapping Entry(string name, Keys key)
        => new() { Name = name, KeyButton = new KeyButton(key), AlternativeKeyButton = new KeyButton() };

    private void Settle(ScreenStack stack, UINavigationInput navigation)
    {
        for (int i = 0; i < 4; i++)
        {
            Step(stack, navigation);
        }
    }

    private void Tap(ScreenStack stack, UINavigationInput navigation, Keys key)
    {
        Step(stack, navigation, new KeyboardState(key));
        Step(stack, navigation);
    }

    private void Click(ScreenStack stack, UINavigationInput navigation, Point point)
    {
        Step(stack, navigation, mouse: point, left: ButtonState.Pressed);
        Step(stack, navigation, mouse: point);
    }

    /// <summary>One frame through <see cref="UIRoot.RunFrame"/>, the code <see cref="UIRoot.Update"/> runs.</summary>
    private void Step(
        ScreenStack stack,
        UINavigationInput navigation,
        KeyboardState keyboard = default,
        Point? mouse = null,
        ButtonState left = ButtonState.Released)
    {
        _frame++;
        Point at = mouse ?? Away;
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(16 * _frame),
            TimeSpan.FromMilliseconds(16),
            new MouseState(at.X, at.Y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            keyboard));
        UIRoot.RunFrame(_desktop, navigation, stack, new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));
    }

    /// <summary>A screen written in code, whose policy the test changes between frames.</summary>
    private sealed class CodeScreen : XamlUIScreenBase
    {
        public CodeScreen()
            : base(XamlDocumentSource.FromString(Markup, "policy-test.xaml"))
        {
        }

        public bool Suspended { get; set; }

        public UIScreenNavigationDirections Directions { get; set; } = UIScreenNavigationDirections.All;

        public MGButton Left { get; private set; } = null!;

        public MGButton Right { get; private set; } = null!;

        public int LeftPresses { get; private set; }

        public int RightPresses { get; private set; }

        public override UILayer Layer => UILayer.Menu;

        public override bool IsNavigationSuspended => Suspended;

        public override UIScreenNavigationDirections NavigationDirections => Directions;

        protected override void OnWindowLoaded(MGWindow window)
        {
            Left = FindControl<MGButton>("btnLeft");
            Right = FindControl<MGButton>("btnRight");
            Left.AddCommandHandler((_, _) => LeftPresses++);
            Right.AddCommandHandler((_, _) => RightPresses++);
        }
    }

    /// <summary>A <see cref="UIScreenBase"/> that overrides nothing of the policy.</summary>
    private sealed class PolicyScreen : UIScreenBase
    {
        public override UILayer Layer => UILayer.Menu;

        protected override void OnInitialize(UIRoot root)
        {
        }

        public override IEnumerable<MGWindow> GetWindows() => Array.Empty<MGWindow>();
    }

    /// <summary>A screen written before the policy existed: it implements <see cref="IUIScreen"/> only.</summary>
    private sealed class ScreenWithoutPolicy : IUIScreen
    {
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

        public IEnumerable<MGWindow> GetWindows() => Array.Empty<MGWindow>();
    }
}
