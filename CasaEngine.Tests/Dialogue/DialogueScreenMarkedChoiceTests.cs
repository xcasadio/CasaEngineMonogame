using CasaEngine.Engine.Input;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.Dialogue;

/// <summary>
/// The marked answer of a dialogue box (ADR-0613): the one marked at first, and the event of a mark that moves. Every key, button and click goes through
/// <see cref="UIRoot.RunFrame"/> on a headless desktop, with the UI input mapping of a project or with what MGUI reads itself.
/// </summary>
public sealed class DialogueScreenMarkedChoiceTests
{
    private static readonly Point Away = new(-100, -100);
    private static readonly GamePadState NoButton = new(Vector2.Zero, Vector2.Zero, 0f, 0f, Array.Empty<Buttons>());

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly ScreenStack _stack;
    private UINavigationInput _navigation;
    private int _frame;

    public DialogueScreenMarkedChoiceTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        _stack = new ScreenStack(null, _desktop);
        _navigation = NavigationOf(_desktop);
        _navigation.SubmitOrCancelActionPressed = action => UIRoot.HandleSubmitOrCancel(_stack, action);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TheAnswerMarkedAtFirst_IsTheOneTheCallerAskedFor_AndOnePressValidatesIt(bool isModal, bool showsCloseButton)
    {
        var box = Open(isModal, showsCloseButton);
        Frames(4);

        box.Service.ShowChoices(["Yes", "No", "Later"], 1);
        Frames(4);
        Assert.Same(box.Screen.ChoiceButtonsForTests[1], _desktop.FocusedKeyboardHandler);
        Assert.True(_desktop.IsFocusShown);

        Tap(Keys.Z);
        Assert.Equal(1, box.Selected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutAnIndex_TheFirstAnswerIsMarked(bool showsCloseButton)
    {
        var box = Open(showsCloseButton: showsCloseButton);
        Frames(4);

        box.Service.ShowChoices(["Yes", "No"]);
        Frames(4);

        Assert.Same(box.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void ANewListOnAnOpenBox_StartsOnItsOwnFirstMark()
    {
        var box = Open();
        box.Service.ShowChoices(["Yes", "No"], 1);
        Frames(4);

        box.Service.ShowChoices(["One", "Two", "Three"], 2);
        Frames(4);
        Assert.Same(box.Screen.ChoiceButtonsForTests[2], _desktop.FocusedKeyboardHandler);

        box.Service.ShowChoices(["One", "Two", "Three"]);
        Frames(4);
        Assert.Same(box.Screen.ChoiceButtonsForTests[0], _desktop.FocusedKeyboardHandler);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void AnIndexOutsideTheList_IsRefused_BeforeAnythingChanges(int index)
    {
        var service = new DialogueService();
        service.ShowLine(new DialogueLine("Question?"));
        service.ShowChoices(["Left", "Right"], 1);
        int events = 0;
        service.StateChanged += (_, _) => events++;
        service.PresentationChanged += (_, _) => events++;

        Assert.Throws<ArgumentOutOfRangeException>(() => service.ShowChoices(["Yes", "No"], index));

        Assert.Equal(0, events);
        Assert.Equal(new[] { "Left", "Right" }, service.Choices);
        Assert.Equal(1, service.InitialChoiceIndex);
    }

    [Fact]
    public void TheFirstMark_GoesAwayWithItsList()
    {
        var service = new DialogueService();
        service.ShowChoices(["Yes", "No"], 1);
        service.SelectChoice(0);
        Assert.Equal(0, service.InitialChoiceIndex);

        service.ShowChoices(["Yes", "No"], 1);
        service.ShowLine(new DialogueLine("A line."));
        Assert.Equal(0, service.InitialChoiceIndex);

        service.ShowChoices(["Yes", "No"], 1);
        service.Close();
        Assert.Equal(0, service.InitialChoiceIndex);
    }

    [Fact]
    public void APresenterWrittenBefore_MarksItsFirstAnswer_AndRefusesAnother()
    {
        IDialoguePresenter presenter = new OldPresenter();

        Assert.True(presenter.ShowChoices(["Yes", "No"], 0));
        Assert.Equal(2, presenter.Choices.Count);
        Assert.Equal(0, presenter.InitialChoiceIndex);
        Assert.Throws<NotSupportedException>(() => presenter.ShowChoices(["Yes", "No"], 1));
    }

    [Fact]
    public void AKeyThatMovesTheMark_TellsItOnce()
    {
        var box = Ask(["Yes", "No", "Later"]);
        Assert.Equal(0, box.Screen.MarkedChoice);
        Assert.Empty(box.Moves);

        Tap(Keys.Down);
        Frames(4);
        Assert.Equal(["0>1 No"], box.Moves);
        Assert.Equal(1, box.Screen.MarkedChoice);

        Tap(Keys.Up);
        Frames(4);
        Assert.Equal(["0>1 No", "1>0 Yes"], box.Moves);
    }

    [Fact]
    public void AtTheEndsOfTheList_AnArrowMovesNothing_AndTellsNothing()
    {
        var box = Ask(["Yes", "No"]);

        Tap(Keys.Up);
        Frames(2);
        Assert.Equal(0, box.Screen.MarkedChoice);
        Assert.Empty(box.Moves);

        Tap(Keys.Down);
        Tap(Keys.Down);
        Frames(2);
        Assert.Equal(1, box.Screen.MarkedChoice);
        Assert.Equal(["0>1 No"], box.Moves);
    }

    /// <summary>Without a mapping MGUI reads the devices itself: a held direction repeats, and each answer it reaches is told.</summary>
    [Fact]
    public void AHeldGamepadDirection_TellsEachAnswerItReaches()
    {
        ReadDevicesDirectly();
        var box = Ask(["One", "Two", "Three"]);
        var down = new GamePadState(Vector2.Zero, Vector2.Zero, 0f, 0f, Buttons.DPadDown);

        Step(default, Away, gamePad: down);
        Assert.Equal(["0>1 Two"], box.Moves);

        for (int i = 0; i < 60; i++)
        {
            Step(default, Away, gamePad: down);
        }

        Assert.Equal(["0>1 Two", "1>2 Three"], box.Moves);
    }

    [Fact]
    public void Tab_GoesBackToTheStart_AndTellsIt()
    {
        ReadDevicesDirectly();
        var box = Ask(["Yes", "No"]);

        Tap(Keys.Tab);
        Frames(2);
        Tap(Keys.Tab);
        Frames(2);

        Assert.Equal(["0>1 No", "1>0 Yes"], box.Moves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCloseButton_KeepsTheLastMark(bool comesBackToAnother)
    {
        var box = Ask(["Yes", "No", "Later"], 2, showsCloseButton: true);
        box.Screen.CloseButtonForTests.Focus();
        Frames(4);
        Assert.Same(box.Screen.CloseButtonForTests, _desktop.FocusedKeyboardHandler);
        Assert.Equal(2, box.Screen.MarkedChoice);
        Assert.Empty(box.Moves);

        box.Screen.ChoiceButtonsForTests[comesBackToAnother ? 0 : 2].Focus();
        Frames(4);
        Assert.Equal(comesBackToAnother ? ["2>0 Yes"] : Array.Empty<string>(), box.Moves);
    }

    /// <summary>The press gives the focus without showing it: the player still saw the mark on the first answer.</summary>
    [Fact]
    public void AMousePressReleasedElsewhere_KeepsTheLastMark_UntilTheNextKey()
    {
        var box = Ask(["One", "Two", "Three"]);
        Point second = CenterOf(box.Screen.ChoiceButtonsForTests[1]);
        Step(default, second);
        Step(default, second, ButtonState.Pressed);
        Step(default, second, ButtonState.Pressed);
        Step(default, Away);
        Frames(4);
        Assert.Same(box.Screen.ChoiceButtonsForTests[1], _desktop.FocusedKeyboardHandler);
        Assert.Equal(0, box.Screen.MarkedChoice);
        Assert.Empty(box.Moves);

        Tap(Keys.Down);
        Frames(2);

        Assert.Equal(["0>2 Three"], box.Moves);
        Assert.Null(box.Selected);
    }

    [Fact]
    public void AHoverAndAClick_TellNothing()
    {
        var box = Ask(["Yes", "No"]);
        Point second = CenterOf(box.Screen.ChoiceButtonsForTests[1]);

        Step(default, second);
        Step(default, second);
        Assert.Equal(0, box.Screen.MarkedChoice);

        Step(default, second, ButtonState.Pressed);
        Step(default, second);
        Frames(2);
        Assert.Equal(1, box.Selected);
        Assert.Empty(box.Moves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AListThatOpens_IsReplaced_OrCloses_TellsNothing(bool isModal)
    {
        var box = Ask(["Yes", "No"], 1, isModal);
        Assert.Equal(1, box.Screen.MarkedChoice);

        box.Service.ShowChoices(["One", "Two", "Three"], 2);
        Assert.Equal(2, box.Screen.MarkedChoice);
        Frames(4);

        box.Service.ShowLine(new DialogueLine("Another line."));
        Assert.Equal(-1, box.Screen.MarkedChoice);
        Frames(4);

        Assert.Empty(box.Moves);
    }

    [Fact]
    public void ABoxUnderAnotherOne_TellsNothing_NorWhenItTakesTheKeysBack()
    {
        var box = Ask(["Yes", "No"]);
        Tap(Keys.Down);
        box.Moves.Clear();
        var above = Ask(["One", "Two"], 1);

        Tap(Keys.Up);
        Frames(2);
        Assert.Equal(["1>0 One"], above.Moves);
        Assert.Equal(1, box.Screen.MarkedChoice);

        Tap(Keys.Z);
        above.Screen.Close();
        Frames(4);

        Assert.Same(box.Screen.ChoiceButtonsForTests[1], _desktop.FocusedKeyboardHandler);
        Assert.Empty(box.Moves);
    }

    [Fact]
    public void AHandler_MayChooseTheAnswer()
    {
        var box = Ask(["Yes", "No"]);
        box.Screen.MarkedChoiceChanged += (_, e) => box.Service.SelectChoice(e.Index);

        Tap(Keys.Down);
        Frames(4);

        Assert.Equal(1, box.Selected);
        Assert.Equal(-1, box.Screen.MarkedChoice);
    }

    [Fact]
    public void AHandler_MayShowAnotherList()
    {
        var box = Ask(["Yes", "No"]);
        bool isReplaced = false;
        box.Screen.MarkedChoiceChanged += (_, _) =>
        {
            if (!isReplaced)
            {
                isReplaced = true;
                box.Service.ShowChoices(["One"]);
            }
        };

        Tap(Keys.Down);
        Frames(4);

        Assert.Equal(0, box.Screen.MarkedChoice);
        Assert.Same(Assert.Single(box.Screen.ChoiceButtonsForTests), _desktop.FocusedKeyboardHandler);
        Assert.Equal(["0>1 No"], box.Moves);
    }

    [Fact]
    public void AHandler_MayCloseTheBox()
    {
        var box = Ask(["Yes", "No"]);
        box.Screen.MarkedChoiceChanged += (_, _) => box.Screen.Close();

        Tap(Keys.Down);
        Frames(4);

        Assert.DoesNotContain(box.Screen, _stack.Screens);
    }

    [Fact]
    public void ABoxWhoseMarkDoesNotMove_AllocatesNothingForIt()
    {
        var box = Ask(["Yes", "No"]);
        var time = new GameTime(TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(16));
        box.Screen.Update(time);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            box.Screen.Update(time);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private Box Ask(string[] answers, int initialIndex = 0, bool isModal = false, bool showsCloseButton = false)
    {
        var box = Open(isModal, showsCloseButton);
        box.Service.ShowChoices(answers, initialIndex);
        Frames(4);
        Assert.Same(box.Screen.ChoiceButtonsForTests[initialIndex], _desktop.FocusedKeyboardHandler);
        return box;
    }

    private static Point CenterOf(MGButton button)
        => button.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, button.LayoutBounds.Center);

    private Box Open(bool isModal = false, bool showsCloseButton = false)
    {
        var box = new Box();
        box.Screen = new DialogueScreen(box.Service, () => _stack.Remove(box.Screen)) { Modal = isModal, ShowCloseButton = showsCloseButton };
        box.Service.ChoiceSelected += (_, e) => box.Selected = e.SelectedIndex;
        box.Screen.MarkedChoiceChanged += (_, e) => box.Moves.Add($"{e.PreviousIndex}>{e.Index} {e.Label}");
        box.Screen.BuildWindow(_desktop);
        _desktop.Windows.Add(box.Screen.WindowForTests);
        _stack.PushBuilt(box.Screen);
        box.Screen.Show();
        box.Service.ShowLine(new DialogueLine("A question?"));
        return box;
    }

    /// <summary>A project without a UI input mapping: MGUI reads the keyboard and the gamepad itself.</summary>
    private void ReadDevicesDirectly()
    {
        _navigation = null;
        _desktop.UseRawNavigationInput = true;
    }

    private void Tap(Keys key)
    {
        Step(new KeyboardState(key), Away);
        Frames(1);
    }

    private void Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Step(default, Away);
        }
    }

    private void Step(KeyboardState keyboard, Point mouse, ButtonState left = ButtonState.Released, GamePadState? gamePad = null)
    {
        _frame++;
        _runtime.Input.GamePad.StateOverride = gamePad ?? NoButton;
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
        return new UINavigationInput(desktop, mapping);
    }

    private static InputMapping Entry(string name, Keys key)
        => new() { Name = name, KeyButton = new KeyButton(key), AlternativeKeyButton = new KeyButton() };

    private sealed class Box
    {
        public DialogueService Service { get; } = new();

        public DialogueScreen Screen { get; set; }

        public int? Selected { get; set; }

        public List<string> Moves { get; } = new();
    }

    /// <summary>A presenter of a game that only has the members the interface had before ADR-0613.</summary>
    private sealed class OldPresenter : IDialoguePresenter
    {
        public DialogueRuntimeState State => DialogueRuntimeState.AwaitingChoice;

        public DialogueLine CurrentLine => DialogueLine.Empty;

        public bool IsOpen => true;

        public IReadOnlyList<string> Choices { get; private set; } = Array.Empty<string>();

        public bool HasChoices => Choices.Count > 0;

        public event EventHandler<DialoguePresentationChangedEventArgs> PresentationChanged { add { } remove { } }

        public event EventHandler<DialogueChoiceSelectedEventArgs> ChoiceSelected { add { } remove { } }

        public bool ShowLine(DialogueLine line) => false;

        public bool ShowChoices(IReadOnlyList<string> labels)
        {
            Choices = labels;
            return true;
        }

        public bool SelectChoice(int index) => false;

        public bool Close() => false;
    }
}
