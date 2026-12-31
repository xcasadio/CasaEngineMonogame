using CasaEngine.Engine.Input;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.XAML;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.Dialogue;

/// <summary>
/// Several dialogue boxes live together and one of them takes the keys (ADR-0569): <see cref="DialogueScreen.Modal"/>,
/// <see cref="IUIScreenInputPolicy.AcceptsInput"/> and <see cref="ScreenStack.InputScreen"/>. Every key and click goes through
/// <see cref="UIRoot.RunFrame"/> on a headless desktop, with the hook <see cref="UIRoot"/> sets.
/// </summary>
public sealed class DialogueScreenLiveBoxesTests
{
    private static readonly Point Away = new(-100, -100);

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly ScreenStack _stack;
    private readonly UINavigationInput _navigation;
    private int _frame;

    public DialogueScreenLiveBoxesTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        _stack = new ScreenStack(null, _desktop);
        _navigation = NavigationOf(_desktop);
        _navigation.SubmitOrCancelActionPressed = action => UIRoot.HandleSubmitOrCancel(_stack, action);
    }

    [Fact]
    public void ABox_IsModalAndWaitsForKeys_ByDefault()
    {
        var screen = new DialogueScreen(new DialogueService(), () => { });

        Assert.True(screen.Modal);
        Assert.True(screen.IsModal);
        Assert.True(screen.AcceptsInput);
        Assert.Equal(UIScreenNavigationDirections.All, screen.NavigationDirections);
    }

    [Fact]
    public void TwoBoxes_TypeAtTheSameTime()
    {
        var first = Open();
        var second = Open();

        Frames(20);

        Assert.True(first.Screen.VisibleCharacterLimitForTests > 0);
        Assert.Equal(first.Screen.VisibleCharacterLimitForTests, second.Screen.VisibleCharacterLimitForTests);
    }

    [Fact]
    public void AModalBoxAbove_StillFreezesTheOnesBelow()
    {
        var below = Open();
        Frames(20);
        Open(modal: true);
        int? typed = below.Screen.VisibleCharacterLimitForTests;

        Frames(20);

        Assert.Equal(typed, below.Screen.VisibleCharacterLimitForTests);
    }

    [Fact]
    public void APress_ActsOnTheLastOpenedBoxOnly_AndTheKeysGoBackWhenItCloses()
    {
        var first = Open();
        var second = Open();
        Frames(2);

        Tap(Keys.Z);
        Assert.False(second.Screen.IsRevealing);
        Assert.True(first.Screen.IsRevealing);

        Tap(Keys.Z);
        Assert.DoesNotContain(second.Screen, _stack.Screens);
        Assert.Same(first.Screen, _stack.InputScreen);
        Assert.True(first.Screen.IsRevealing);

        Tap(Keys.Z);
        Assert.False(first.Screen.IsRevealing);
    }

    [Fact]
    public void ABoxThatCloses_KeepsTheKeysUntilTheEndOfItsAnimation()
    {
        var below = Open();
        var above = Open();
        above.Screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2 };
        above.Screen.CompleteReveal();
        Frames(2);
        Tap(Keys.Z);
        Assert.True(above.Screen.IsClosing);

        Tap(Keys.Z);
        Assert.True(above.Screen.IsClosing);
        Assert.True(below.Screen.IsRevealing);

        Frames(15);
        Assert.Same(below.Screen, Assert.Single(_stack.Screens));
        Tap(Keys.Z);
        Assert.False(below.Screen.IsRevealing);
    }

    [Fact]
    public void ABoxThatWaitsForNoKey_LeavesThemToTheOneBelow()
    {
        var below = Open();
        var above = Open(acceptsInput: false);
        Frames(2);

        Tap(Keys.Z);

        Assert.False(below.Screen.IsRevealing);
        Assert.True(above.Screen.IsRevealing);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABoxThatWaitsForNoKey_AboveChoices_LeavesThemTheKeys(bool isAnimating)
    {
        var below = Open(choices: new[] { "Yes", "No" });
        Frames(4);
        var above = Open(acceptsInput: false, openSeconds: isAnimating ? 10.0 : 0.0);
        Frames(4);
        Assert.Equal(isAnimating, above.Screen.IsOpening);

        Tap(Keys.Down);
        Tap(Keys.Z);

        Assert.Equal(1, below.Selected);
        Assert.True(above.Screen.IsRevealing);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ABoxThatTakesTheKeys_NeverLetsAPressReachTheChoicesOfAnother(bool isAnimating, bool continueOnSubmit)
    {
        var below = Open(choices: new[] { "Yes", "No" });
        Frames(4);
        Assert.Same(below.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);
        var above = Open(openSeconds: isAnimating ? 10.0 : 0.0);
        above.Screen.ContinueOnSubmit = continueOnSubmit;
        Frames(4);

        Tap(Keys.Down);
        Tap(Keys.Z);

        Assert.Null(below.Selected);
        Assert.Same(below.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void ABoxThatShowsChoices_WaitsForKeys_AndTakesTheFocusFromAnother()
    {
        var below = Open(choices: new[] { "Yes", "No" });
        Frames(4);
        var above = Open(acceptsInput: false, choices: new[] { "One", "Two" });
        Frames(4);
        Assert.True(above.Screen.AcceptsInput);
        Assert.Same(above.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);

        Tap(Keys.Down);
        Tap(Keys.Z);

        Assert.Equal(1, above.Selected);
        Assert.Null(below.Selected);
    }

    /// <summary>A question has a default answer: one press validates it, even for a player who only used the mouse before.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AQuestion_MarksItsFirstAnswer_AndOnePressValidatesIt(bool isBoxModal)
    {
        Click(new Point(900, 700));
        var box = Open(modal: isBoxModal, choices: new[] { "Yes", "No" });
        Frames(4);
        Assert.Same(box.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);
        Assert.True(_desktop.IsFocusShown);

        Tap(Keys.Z);

        Assert.Equal(0, box.Selected);
    }

    [Fact]
    public void ChoicesThatLeaveABoxThatStaysOpen_GiveTheFocusBack()
    {
        var below = Open(choices: new[] { "Yes", "No" });
        Frames(4);
        var above = Open(acceptsInput: false, choices: new[] { "One", "Two" });
        Frames(4);

        above.Service.ShowLine(new DialogueLine("Another line."));
        Frames(4);

        Assert.False(above.Screen.AcceptsInput);
        Assert.Same(below.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void ChoicesThatLeaveTheOnlyBox_LeaveTheKeyboardToTheGame()
    {
        var box = Open(choices: new[] { "Yes", "No" });
        Frames(4);

        box.Service.ShowLine(new DialogueLine("Another line."));
        Frames(4);

        Assert.Null(_desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AMenuOpenedAboveChoices_GivesThemBackTheirSelection()
    {
        var box = Open(choices: new[] { "Yes", "No" });
        Frames(4);
        Tap(Keys.Down);
        Assert.Same(box.Screen.ChoiceButtonsForTests[1], _desktop.FocusedKeyboardHandler);

        var menu = new MenuScreen(_desktop, UILayer.Menu, isModal: true);
        _stack.Push(menu);
        Frames(2);
        menu.Button.Focus();
        Frames(4);
        Assert.Same(menu.Button, _desktop.FocusedKeyboardHandler);
        _stack.Remove(menu);
        Frames(4);

        Assert.Same(box.Screen.ChoiceButtonsForTests[1], _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AMenuThatClosesItselfOnAPress_GivesTheChoicesBackTheirSelection()
    {
        var box = Open(choices: new[] { "Yes", "No" });
        Frames(4);
        Tap(Keys.Down);
        var menu = new MenuScreen(_desktop, UILayer.Menu, isModal: true);
        menu.Pressed = () => _stack.Remove(menu);
        _stack.Push(menu);
        Frames(2);
        menu.Button.Focus();
        Frames(4);

        Tap(Keys.Z);
        Frames(4);

        Assert.DoesNotContain(menu, _stack.Screens);
        Assert.Same(box.Screen.ChoiceButtonsForTests[1], _desktop.FocusedKeyboardHandler);
        Assert.Null(box.Selected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AModalMenuOfALowerLayer_AboveABox_GetsSubmit(bool isBoxModal)
    {
        var box = Open(modal: isBoxModal);
        Frames(2);
        var menu = new MenuScreen(_desktop, UILayer.Menu, isModal: true);
        _stack.Push(menu);
        Frames(2);
        menu.Button.Focus();
        Frames(4);

        Tap(Keys.Z);

        Assert.Equal(1, menu.Presses);
        Assert.True(box.Screen.IsRevealing);
    }

    [Fact]
    public void AHudPushedAfterAModalBox_DoesNotGetSubmit()
    {
        var box = Open(modal: true);
        _stack.Push(new MenuScreen(_desktop, UILayer.HUD, isModal: false));
        Frames(2);

        Tap(Keys.Z);

        Assert.False(box.Screen.IsRevealing);
    }

    [Theory]
    [InlineData(UILayer.HUD, false)]
    [InlineData(UILayer.Menu, false)]
    [InlineData(UILayer.Menu, true)]
    [InlineData(UILayer.Tooltip, false)]
    public void AMenuThatIsNotModal_AboveABox_GetsSubmitWhileItHasTheFocus(UILayer layer, bool isAnimating)
    {
        var box = Open(openSeconds: isAnimating ? 10.0 : 0.0);
        Frames(2);
        var menu = new MenuScreen(_desktop, layer, isModal: false);
        _stack.Push(menu);
        Frames(2);
        menu.Button.Focus();
        Frames(4);

        Tap(Keys.Z);
        Assert.Equal(1, menu.Presses);
        Assert.Equal(isAnimating, box.Screen.IsOpening);
        Assert.True(box.Screen.IsRevealing);

        _stack.Remove(menu);
        Frames(4);
        Tap(Keys.Z);
        Assert.Equal(1, menu.Presses);
        Assert.Equal(isAnimating, box.Screen.IsRevealing);
    }

    [Theory]
    [InlineData(UILayer.HUD)]
    [InlineData(UILayer.Tooltip)]
    public void AHudWithoutTheFocus_AboveABox_LeavesItSubmit(UILayer layer)
    {
        var box = Open();
        PushHud(layer);
        Frames(2);

        Tap(Keys.Z);

        Assert.False(box.Screen.IsRevealing);
    }

    [Fact]
    public void ChoicesShownUnderAHudWithoutTheFocus_TakeIt()
    {
        var box = Open();
        PushHud(UILayer.HUD);
        Frames(4);

        box.Service.ShowChoices(["Yes", "No"]);
        Frames(4);
        Assert.Same(box.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);

        Tap(Keys.Down);
        Tap(Keys.Z);
        Assert.Equal(1, box.Selected);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void APressWhileABoxOpensOrCloses_ChoosesNothing(bool isClosing, bool hasHud)
    {
        var box = Open(openSeconds: isClosing ? 0.0 : 0.3, choices: ["Yes", "No"]);
        box.Screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 10 };
        if (hasHud)
        {
            PushHud(UILayer.HUD);
        }

        Frames(4);
        Assert.Same(box.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);
        if (isClosing)
        {
            box.Screen.Close();
        }

        Tap(Keys.Z);
        Assert.True(isClosing ? box.Screen.IsClosing : box.Screen.IsOpening);
        Assert.Null(box.Selected);

        if (!isClosing)
        {
            Frames(30);
            Tap(Keys.Z);
            Assert.Equal(0, box.Selected);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AClickWhileABoxCloses_ChoosesNothing(bool hasHud)
    {
        var box = Open(choices: ["Yes", "No"]);
        box.Screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 10 };
        if (hasHud)
        {
            PushHud(UILayer.HUD);
        }

        Frames(4);
        Point choice = box.Screen.ChoiceButtonsForTests[0].LayoutBounds.Center;
        box.Screen.Close();
        Frames(1);

        Click(choice);

        Assert.True(box.Screen.IsClosing);
        Assert.Null(box.Selected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHudWithoutTheFocus_ThatSuspendsTheNavigation_LeavesSubmitToTheBox(bool isBoxModal)
    {
        var box = Open(modal: isBoxModal);
        PushHud(UILayer.HUD).Suspended = true;
        Frames(2);

        Tap(Keys.Z);

        Assert.True(_stack.IsNavigationSuspended);
        Assert.False(box.Screen.IsRevealing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMenuWithTheFocus_GetsNoSubmit_WhileItOrTheScreenAboveSuspendsTheNavigation(bool isMenuSuspended)
    {
        var menu = new MenuScreen(_desktop, UILayer.Menu, isModal: false);
        _stack.Push(menu);
        var hud = PushHud(UILayer.HUD);
        Frames(2);
        menu.Button.Focus();
        Frames(4);
        (isMenuSuspended ? menu : hud).Suspended = true;

        Tap(Keys.Z);
        Assert.Equal(0, menu.Presses);

        (isMenuSuspended ? menu : hud).Suspended = false;
        Frames(1);
        Tap(Keys.Z);
        Assert.Equal(1, menu.Presses);
    }

    [Fact]
    public void AMenuThatHadTheFocusBeforeItsPush_GetsSubmitOnceOnTheStack()
    {
        var box = Open();
        var menu = new MenuScreen(_desktop, UILayer.Menu, isModal: false);
        _desktop.Windows.Add(menu.BuildWindow(_desktop));
        Frames(2);
        menu.Button.Focus();
        Frames(4);
        Assert.Same(menu.Button, _desktop.FocusedKeyboardHandler);
        Assert.Same(box.Screen, _stack.SubmitScreen);

        _stack.PushBuilt(menu);

        Assert.Same(menu, _stack.SubmitScreen);
    }

    [Fact]
    public void AMenuWhoseFocusedButtonIsHidden_LeavesSubmitToTheBoxAtOnce()
    {
        var box = Open();
        var menu = new MenuScreen(_desktop, UILayer.Menu, isModal: false);
        _stack.Push(menu);
        Frames(2);
        menu.Button.Focus();
        Frames(4);
        Assert.Same(menu, _stack.SubmitScreen);

        menu.Button.Visibility = Visibility.Collapsed;

        Assert.Same(menu.Button, _desktop.FocusedKeyboardHandler);
        Assert.Same(box.Screen, _stack.SubmitScreen);
    }

    [Fact]
    public void AMenuWithTheFocus_KeepsIt_WhenABoxUnderItShowsChoices()
    {
        var box = Open();
        var menu = new MenuScreen(_desktop, UILayer.Menu, isModal: false);
        _stack.Push(menu);
        Frames(2);
        menu.Button.Focus();
        Frames(4);

        box.Service.ShowChoices(["Yes", "No"]);
        Frames(4);
        Assert.Same(menu.Button, _desktop.FocusedKeyboardHandler);

        _stack.Remove(menu);
        Frames(4);
        Assert.Same(box.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void FindingTheScreenThatGetsSubmit_AllocatesNothing()
    {
        var box = Open(choices: new[] { "Yes", "No" });
        PushHud(UILayer.HUD);
        Frames(4);
        bool found = ReferenceEquals(_stack.SubmitScreen, box.Screen);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            found &= ReferenceEquals(_stack.SubmitScreen, box.Screen);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(found);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void AMenuUnderABoxThatWaitsForNoKey_KeepsItsDirectionsAndItsSuspension()
    {
        var menu = new MenuScreen(_desktop, UILayer.Menu, isModal: false) { Directions = UIScreenNavigationDirections.Vertical };
        _stack.Push(menu);
        var box = Open(acceptsInput: false);

        Assert.Same(box.Screen, _stack.Top);
        Assert.Same(menu, _stack.InputScreen);
        Assert.Equal(UIScreenNavigationDirections.Vertical, _stack.NavigationDirections);

        menu.Suspended = true;
        Assert.True(_stack.IsNavigationSuspended);
    }

    [Fact]
    public void ADataDrivenMenuUnderABoxThatWaitsForNoKey_RunsItsCommands()
    {
        string root = Directory.CreateTempSubdirectory("dialogue-live-boxes-").FullName;
        try
        {
            int quits = 0;
            var menu = DataDrivenMenu(root, () => quits++);
            _desktop.Windows.Add(menu.BuildWindow(_desktop));
            _stack.PushBuilt(menu);
            Frames(4);
            var box = Open(acceptsInput: false);
            Frames(4);

            Tap(Keys.S);
            Assert.Equal(1, quits);
            Assert.True(box.Screen.IsRevealing);

            box.Screen.AcceptsInput = true;
            Tap(Keys.S);
            Assert.Equal(1, quits);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ADataDrivenMenu_GetsTheCancel_UnlessTheBoxAboveItTakesTheKeys()
    {
        string root = Directory.CreateTempSubdirectory("dialogue-cancel-command-").FullName;
        try
        {
            int quits = 0;
            _navigation.CancelNotHandled = () => UIRoot.ReportCancelToTopScreen(_stack);
            var menu = DataDrivenMenu(root, () => quits++, cancelCommand: "Quit");
            _desktop.Windows.Add(menu.BuildWindow(_desktop));
            _stack.PushBuilt(menu);
            Frames(4);
            var box = Open(acceptsInput: false);
            Frames(4);

            Tap(Keys.X);
            Assert.Equal(1, quits);

            box.Screen.AcceptsInput = true;
            Frames(2);
            Tap(Keys.X);
            Assert.Equal(1, quits);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AClick_ChoosesInTheBoxUnderTheCursor_WhateverTakesTheKeys()
    {
        var below = Open(choices: new[] { "Yes", "No" });
        var above = Open();
        Frames(4);
        above.Screen.WindowForTests.Top = 0;
        Frames(2);
        MGButton button = below.Screen.ChoiceButtonsForTests[1];

        Click(button.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, button.LayoutBounds.Center));

        Assert.Equal(1, below.Selected);
        Assert.True(above.Screen.IsRevealing);
    }

    [Fact]
    public void AScreenWithAPolicyWrittenBefore_TakesTheKeys()
    {
        var screen = new ScreenWithOldPolicy();
        _stack.PushBuilt(screen);

        Assert.Same(screen, _stack.InputScreen);
        Assert.Equal(UIScreenNavigationDirections.Horizontal, _stack.NavigationDirections);
    }

    [Fact]
    public void WithNoScreenThatTakesTheKeys_NothingIsSuspended()
    {
        Open(acceptsInput: false);

        Assert.Null(_stack.InputScreen);
        Assert.False(_stack.IsNavigationSuspended);
        Assert.Equal(UIScreenNavigationDirections.All, _stack.NavigationDirections);
    }

    [Fact]
    public void AModalScreenThatWaitsForNoKey_HidesTheOnesItFreezes()
    {
        Open();
        Open(modal: true, acceptsInput: false);

        Assert.Null(_stack.InputScreen);
        Assert.Null(UIRoot.TopOfHighestLayer(_stack));
    }

    [Fact]
    public void TheDirectionNone_AcceptsNoAxis()
    {
        Assert.False(UIScreenNavigationDirectionsNames.Accepts(UIScreenNavigationDirections.None, isVertical: true));
        Assert.False(UIScreenNavigationDirectionsNames.Accepts(UIScreenNavigationDirections.None, isVertical: false));
    }

    [Fact]
    public void FindingTheScreenThatTakesTheKeys_AllocatesNothing()
    {
        var below = Open(choices: new[] { "Yes", "No" });
        Open(acceptsInput: false);
        Frames(4);
        bool found = ReferenceEquals(_stack.InputScreen, below.Screen);
        _ = UIRoot.TopOfHighestLayer(_stack);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            found &= ReferenceEquals(_stack.InputScreen, below.Screen);
            found &= ReferenceEquals(UIRoot.TopOfHighestLayer(_stack), below.Screen);
            found &= _stack.NavigationDirections == UIScreenNavigationDirections.All;
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(found);
        Assert.Equal(0, allocated);
    }

    private Box Open(
        bool modal = false,
        bool acceptsInput = true,
        double openSeconds = 0.0,
        string[] choices = null)
    {
        var box = new Box();
        box.Screen = new DialogueScreen(box.Service, () => _stack.Remove(box.Screen))
        {
            Modal = modal,
            AcceptsInput = acceptsInput,
            ShowCloseButton = false,
            CharactersPerSecond = 10f,
            OpenAnimation = openSeconds > 0.0 ? new DialogueWindowAnimation { DurationSeconds = openSeconds } : null,
        };
        box.Service.ChoiceSelected += (_, e) => box.Selected = e.SelectedIndex;
        box.Screen.BuildWindow(_desktop);
        _desktop.Windows.Add(box.Screen.WindowForTests);
        _stack.PushBuilt(box.Screen);
        box.Screen.Show();
        box.Service.ShowLine(new DialogueLine("A line that is typed slowly."));
        if (choices != null)
        {
            box.Service.ShowChoices(choices);
        }

        return box;
    }

    /// <summary>Opens a screen that is not modal and has nothing to focus.</summary>
    private MenuScreen PushHud(UILayer layer)
    {
        var hud = new MenuScreen(_desktop, layer, isModal: false);
        _stack.Push(hud);
        hud.Button.Visibility = Visibility.Collapsed;
        return hud;
    }

    private DataDrivenScreen DataDrivenMenu(string root, Action quit, string cancelCommand = null)
    {
        File.WriteAllText(Path.Combine(root, "screen.xaml"), """
            <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="100" Height="80">
              <Button Name="btn" Content="Go" />
            </Window>
            """);
        var asset = new UIScreenAsset();
        asset.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Menu",
            ["ui_commands"] = new JArray(new JObject
            {
                ["name"] = "Quit",
                ["actions"] = new JArray(new JObject { ["type"] = "quit" }),
            }),
            ["input_commands"] = new JArray(new JObject { ["input"] = "start", ["command"] = "Quit" }),
        });
        asset.SourceXamlFile = "screen.xaml";
        asset.CancelCommand = cancelCommand;
        return new DataDrivenScreen(asset, Path.Combine(root, "Menu.uiscreen"), new UIScreenActionContext
        {
            ScreenExists = _ => false,
            WorldExists = _ => false,
            AcquireSound = _ => throw new NotSupportedException(),
            IsTopScreen = screen => ReferenceEquals(_stack.InputScreen, screen),
            OpenScreen = _ => { },
            CloseScreen = _ => { },
            ChangeWorld = _ => { },
            PlaySound = _ => { },
            Quit = quit,
            StartFade = _ => { },
            IsFadeRunning = () => false,
            HasUIInputMapping = true,
            InputExists = name => _navigation.HasEntry(name),
            WasInputPressed = name => _navigation.WasEntryPressed(name),
        });
    }

    private void Tap(Keys key)
    {
        Step(new KeyboardState(key), Away);
        Frames(1);
    }

    private void Click(Point point)
    {
        Step(default, point, ButtonState.Pressed);
        Step(default, point);
    }

    private void Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Step(default, Away);
        }
    }

    private void Step(KeyboardState keyboard, Point mouse, ButtonState left = ButtonState.Released)
    {
        _frame++;
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(16 * _frame),
            TimeSpan.FromMilliseconds(16),
            new MouseState(mouse.X, mouse.Y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            keyboard));
        UIRoot.RunFrame(_desktop, _navigation, _stack, new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));
    }

    private static UINavigationInput NavigationOf(MGDesktop desktop)
    {
        var mapping = new ButtonsMapping { Name = "ui-mapping" };
        mapping.Buttons.Add(Entry("Submit", Keys.Z));
        mapping.Buttons.Add(Entry("Cancel", Keys.X));
        mapping.Buttons.Add(Entry("NavigateUp", Keys.Up));
        mapping.Buttons.Add(Entry("NavigateDown", Keys.Down));
        mapping.Buttons.Add(Entry("NavigateLeft", Keys.Left));
        mapping.Buttons.Add(Entry("NavigateRight", Keys.Right));
        mapping.Buttons.Add(Entry("start", Keys.S));
        return new UINavigationInput(desktop, mapping);
    }

    private static InputMapping Entry(string name, Keys key)
        => new() { Name = name, KeyButton = new KeyButton(key), AlternativeKeyButton = new KeyButton() };

    private sealed class Box
    {
        public DialogueService Service { get; } = new();

        public DialogueScreen Screen { get; set; }

        public int? Selected { get; set; }
    }

    /// <summary>A screen written in code with one button.</summary>
    private sealed class MenuScreen : XamlUIScreenBase
    {
        private readonly MGDesktop _desktop;
        private readonly UILayer _layer;
        private readonly bool _isModal;

        public MenuScreen(MGDesktop desktop, UILayer layer, bool isModal)
            : base(XamlDocumentSource.FromString(
                """
                <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="700" Top="0" Width="100" Height="80">
                  <Button Name="btn" Content="Go" />
                </Window>
                """,
                "menu-screen.xaml"))
        {
            _desktop = desktop;
            _layer = layer;
            _isModal = isModal;
        }

        public MGButton Button { get; private set; }

        public Action Pressed { get; set; }

        public int Presses { get; private set; }

        public bool Suspended { get; set; }

        public UIScreenNavigationDirections Directions { get; init; } = UIScreenNavigationDirections.All;

        public override UILayer Layer => _layer;

        public override bool IsModal => _isModal;

        public override bool IsNavigationSuspended => Suspended;

        public override UIScreenNavigationDirections NavigationDirections => Directions;

        protected override void OnInitialize(UIRoot root) => BuildWindow(_desktop);

        protected override void OnWindowLoaded(MGWindow window)
        {
            Button = FindControl<MGButton>("btn");
            Button.AddCommandHandler((_, _) =>
            {
                Presses++;
                Pressed?.Invoke();
            });
        }
    }

    /// <summary>A screen that implements the two members the policy had before ADR-0569.</summary>
    private sealed class ScreenWithOldPolicy : IUIScreen, IUIScreenInputPolicy
    {
        public UILayer Layer => UILayer.Menu;

        public bool IsModal => false;

        public bool BlocksViewsBelow => false;

        public bool IsNavigationSuspended => false;

        public UIScreenNavigationDirections NavigationDirections => UIScreenNavigationDirections.Horizontal;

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
