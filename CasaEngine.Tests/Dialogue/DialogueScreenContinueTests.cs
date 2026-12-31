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
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.Dialogue;

/// <summary>
/// The dialogue box goes on with the UI submit action (ADR-0446): a press shows the whole line, then asks for what follows or
/// closes the box. Every press goes through <see cref="UIRoot.RunFrame"/> and a navigation read from a mapping that binds
/// <c>Submit</c> to Z, with the hook <see cref="UIRoot"/> sets, on a headless desktop.
/// </summary>
public sealed class DialogueScreenContinueTests
{
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly DialogueService _service = new();
    private readonly ScreenStack _stack = new(null);
    private readonly UINavigationInput _navigation;
    private int _closeRequests;
    private int _closedEvents;
    private int _frame;

    public DialogueScreenContinueTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop();
        _navigation = NavigationOf(_desktop);
        _navigation.SubmitOrCancelActionPressed = action => UIRoot.HandleSubmitOrCancel(_stack, action);
    }

    [Fact]
    public void APressWhileTyping_ShowsTheWholeLine_AndKeepsTheBoxOpen()
    {
        var screen = Open(charactersPerSecond: 10f);
        int completed = 0;
        screen.RevealCompleted += (_, _) => completed++;
        _service.ShowLine(new DialogueLine("A line typed slowly."));
        Step();
        Assert.True(screen.IsRevealing);

        Press();

        Assert.False(screen.IsRevealing);
        Assert.Null(screen.VisibleCharacterLimitForTests);
        Assert.Equal(1, completed);
        Assert.Equal(0, _closeRequests);
    }

    [Fact]
    public void APressOnAWholeLine_WithASubscriber_AsksForWhatFollows_Once()
    {
        var screen = Open();
        int requests = 0;
        screen.ContinueRequested += (_, _) => requests++;
        _service.ShowLine(new DialogueLine("Hello."));
        Step();

        Press();

        Assert.Equal(1, requests);
        Assert.Equal(0, _closeRequests);
        Assert.Equal(0, _closedEvents);
    }

    [Fact]
    public void APressOnAWholeLine_WithNoSubscriber_ClosesTheBox()
    {
        Open();
        _service.ShowLine(new DialogueLine("Hello."));
        Step();

        Press();

        Assert.Equal(1, _closeRequests);
        Assert.Equal(1, _closedEvents);
    }

    [Fact]
    public void ThePressThatShowsTheWholeLine_DoesNotAlsoGoOn()
    {
        var screen = Open(charactersPerSecond: 10f);
        int requests = 0;
        screen.ContinueRequested += (_, _) => requests++;
        _service.ShowLine(new DialogueLine("A line typed slowly."));
        Step();

        Press();
        Assert.Equal(0, requests);

        Press();
        Assert.Equal(1, requests);
    }

    [Fact]
    public void AHeldPress_CountsOnce()
    {
        var screen = Open();
        int requests = 0;
        screen.ContinueRequested += (_, _) => requests++;
        _service.ShowLine(new DialogueLine("Hello."));
        Step();

        for (int i = 0; i < 60; i++)
        {
            Step(new KeyboardState(Keys.Z));
        }

        Assert.Equal(1, requests);
    }

    [Fact]
    public void WithChoices_ThePressGoesToTheFocusedChoice()
    {
        var screen = Open();
        int requests = 0;
        int selected = -1;
        screen.ContinueRequested += (_, _) => requests++;
        _service.ChoiceSelected += (_, e) => selected = e.SelectedIndex;
        _service.ShowLine(new DialogueLine("Which one?"));
        _service.ShowChoices(new[] { "Yes", "No" });
        Step();
        screen.ChoiceButtonsForTests[1].Focus(KeyboardFocusSource.Programmatic);
        Step();

        Press();

        Assert.Equal(1, selected);
        Assert.Equal(0, requests);
        Assert.Equal(0, _closeRequests);
    }

    [Fact]
    public void APressWhileTheBoxOpens_IsIgnored()
    {
        var screen = new DialogueScreen(_service, OnCloseRequested)
        {
            CharactersPerSecond = 10f,
            OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 1.0 },
        };
        Push(screen);
        _service.ShowLine(new DialogueLine("A line typed slowly."));
        screen.Show();
        Step();

        Press();

        Assert.True(screen.IsOpening);
        Assert.True(screen.IsRevealing);
        Assert.Equal(0, _closeRequests);
    }

    [Fact]
    public void ABoxThatIsNotAtTheTop_DoesNotReact()
    {
        var screen = Open(charactersPerSecond: 10f);
        _service.ShowLine(new DialogueLine("A line typed slowly."));
        Step();
        _stack.PushBuilt(new TopScreen(_desktop, UILayer.Modal));

        Press();

        Assert.True(screen.IsRevealing);
    }

    [Fact]
    public void AScreenOfALowerLayerPushedAfterTheBox_DoesNotTakeThePress()
    {
        // A HUD pushed after the modal box (the demos' help panel) is the last of the stack, not the top of the highest layer.
        var screen = Open(charactersPerSecond: 10f);
        _service.ShowLine(new DialogueLine("A line typed slowly."));
        Step();
        _stack.PushBuilt(new TopScreen(_desktop, UILayer.HUD));

        Press();

        Assert.False(screen.IsRevealing);
    }

    [Fact]
    public void TurnedOff_TheBoxLetsThePressGoOn()
    {
        var screen = Open(charactersPerSecond: 10f);
        screen.ContinueOnSubmit = false;
        _service.ShowLine(new DialogueLine("A line typed slowly."));
        Step();

        Press();

        // The box did not act on it: the line is still typed. The press went on to the desktop, whose navigation gave the focus to
        // the box's close button. It used to run it as well: the author decided on 2026-12-31 that the next press does.
        Assert.True(screen.IsRevealing);
        Assert.NotNull(_desktop.FocusedKeyboardHandler);
        Assert.Equal(0, _closeRequests);

        Press();

        Assert.True(screen.IsRevealing);
        Assert.Equal(1, _closeRequests);
    }

    [Fact]
    public void WithoutAUIInputMapping_TheBoxDoesNotGoOnByItself()
    {
        var screen = Open(charactersPerSecond: 10f);
        _service.ShowLine(new DialogueLine("A line typed slowly."));
        StepWith(default, null);

        // MGUI reads Enter as Submit through its own tables, which have no hook for the engine.
        StepWith(new KeyboardState(Keys.Enter), null);
        StepWith(default, null);

        Assert.True(screen.IsRevealing);
        Assert.Equal(0, _closeRequests);
    }

    [Fact]
    public void AnAnimatedClosing_RaisesClosedAtItsEnd_Once()
    {
        var screen = Open();
        screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2 };
        _service.ShowLine(new DialogueLine("Hello."));
        Step();

        screen.Close();
        screen.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.1)));
        Assert.Equal(0, _closedEvents);

        screen.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.1)));
        Assert.Equal(1, _closedEvents);
        Assert.Equal(1, _closeRequests);
    }

    [Fact]
    public void AClosingWithoutAnimation_RaisesClosedDuringClose()
    {
        var screen = Open();
        _service.ShowLine(new DialogueLine("Hello."));

        screen.Close();

        Assert.Equal(1, _closedEvents);
    }

    [Fact]
    public void GoingOnFromAWholeLine_AllocatesNothing()
    {
        var screen = Open();
        EventHandler onContinue = static (_, _) => { };
        screen.ContinueRequested += onContinue;
        _service.ShowLine(new DialogueLine("Hello."));
        screen.HandleSubmit();

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            screen.HandleSubmit();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private DialogueScreen Open(float charactersPerSecond = 0f)
    {
        var screen = new DialogueScreen(_service, OnCloseRequested) { CharactersPerSecond = charactersPerSecond };
        Push(screen);
        screen.Show();
        return screen;
    }

    private void Push(DialogueScreen screen)
    {
        screen.Closed += (_, _) => _closedEvents++;
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        _stack.PushBuilt(screen);
    }

    private void OnCloseRequested() => _closeRequests++;

    private void Press()
    {
        Step(new KeyboardState(Keys.Z));
        Step();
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

    /// <summary>One frame of 16 ms through <see cref="UIRoot.RunFrame"/>, the code <see cref="UIRoot.Update"/> runs.</summary>
    private void Step(KeyboardState keyboard = default) => StepWith(keyboard, _navigation);

    private void StepWith(KeyboardState keyboard, UINavigationInput navigation)
    {
        _frame++;
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(16 * _frame),
            TimeSpan.FromMilliseconds(16),
            new MouseState(-100, -100, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            keyboard));
        UIRoot.RunFrame(_desktop, navigation, _stack, new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));
    }

    /// <summary>A screen pushed after the box, which is not a submit handler.</summary>
    private sealed class TopScreen : XamlUIScreenBase
    {
        private readonly UILayer _layer;

        public TopScreen(MGDesktop desktop, UILayer layer)
            : base(XamlDocumentSource.FromString(
                """<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="10" Height="10" />""",
                "top-screen.xaml"))
        {
            _layer = layer;
            BuildWindow(desktop);
        }

        public override UILayer Layer => _layer;

        protected override void OnWindowLoaded(MGWindow window)
        {
        }
    }
}
