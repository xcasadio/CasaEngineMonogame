using CasaEngine.Engine.Input;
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

/// <summary>A dialogue box that opens and closes with an animation in seconds (ADR-0394) and suspends the navigation meanwhile
/// (ADR-0395), on a headless desktop.</summary>
public sealed class DialogueScreenAnimationTests
{
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly DialogueService _service = new();
    private int _closeRequests;
    private int _frame;

    public DialogueScreenAnimationTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop();
    }

    [Fact]
    public void WithoutAnAnimation_TheBoxOpensAndClosesAtOnce()
    {
        var screen = Build();
        _service.ShowLine(new DialogueLine("Hello."));
        screen.Show();

        Assert.False(screen.IsOpening);
        Assert.False(screen.IsNavigationSuspended);
        Assert.Equal(1f, screen.WindowForTests.Scale);
        Assert.Equal(1f, screen.WindowForTests.Opacity);

        screen.Close();
        Assert.Equal(1, _closeRequests);
    }

    [Fact]
    public void HalfwayThroughTheOpening_TheBoxIsHalfwayAlongTheCurve()
    {
        var screen = Build();
        screen.OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2, Scale = 0f, Opacity = 0f, Easing = "QuadOut" };
        _service.ShowLine(new DialogueLine("Hello."));
        screen.Show();
        Assert.Equal(0f, screen.WindowForTests.Opacity);

        Update(screen, 0.1);

        // QuadOut at half the time: 1 - (1 - 0.5)^2.
        Assert.True(screen.IsOpening);
        Assert.Equal(0.75f, screen.WindowForTests.Scale, 3);
        Assert.Equal(0.75f, screen.WindowForTests.Opacity, 3);

        Update(screen, 0.1);

        Assert.False(screen.IsOpening);
        Assert.Equal(1f, screen.WindowForTests.Scale);
        Assert.Equal(1f, screen.WindowForTests.Opacity);
    }

    [Fact]
    public void WhileItOpens_TheMiddleOfTheBottomEdgeStaysStill()
    {
        var screen = Build();
        screen.OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2, Scale = 0.5f, Easing = "Linear" };
        _service.ShowLine(new DialogueLine("Hello."));
        screen.Show();
        (int left, int top) = screen.LayoutPositionForTests;

        Update(screen, 0.1);

        MGWindow window = screen.WindowForTests;
        float scale = window.Scale;
        Assert.Equal(0.75f, scale, 3);
        Assert.InRange(window.Left + scale * window.WindowWidth / 2f, left + window.WindowWidth / 2f - 1f, left + window.WindowWidth / 2f + 1f);
        Assert.InRange(window.Top + scale * window.WindowHeight, top + window.WindowHeight - 1f, top + window.WindowHeight + 1f);

        Update(screen, 0.1);
        Assert.Equal((left, top), (window.Left, window.Top));
    }

    [Fact]
    public void TheReveal_StartsAtTheEndOfTheOpening()
    {
        var screen = Build();
        screen.CharactersPerSecond = 60f;
        screen.OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2, Scale = 0f };
        _service.ShowLine(new DialogueLine("Hello there."));
        screen.Show();

        Update(screen, 0.1);
        Assert.Equal(0, screen.VisibleCharacterLimitForTests);

        Update(screen, 0.1);
        Assert.False(screen.IsOpening);
        Assert.Equal(0, screen.VisibleCharacterLimitForTests);

        // 1/60 s past the end of the opening: the first character.
        Update(screen, 0.02);
        Assert.Equal(1, screen.VisibleCharacterLimitForTests);
    }

    [Fact]
    public void Closing_AsksToCloseOnlyAtTheEndOfTheAnimation()
    {
        var screen = Build();
        screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2, Scale = 0.5f, Opacity = 0f, Easing = "Linear" };
        _service.ShowLine(new DialogueLine("Hello."));
        screen.Show();

        screen.Close();
        Assert.True(screen.IsClosing);
        Assert.Equal(0, _closeRequests);

        Update(screen, 0.1);
        screen.Close();
        Assert.Equal(0, _closeRequests);
        Assert.Equal(0.75f, screen.WindowForTests.Scale, 3);
        Assert.Equal(0.5f, screen.WindowForTests.Opacity, 3);

        Update(screen, 0.1);
        Assert.False(screen.IsClosing);
        Assert.Equal(1, _closeRequests);
    }

    [Fact]
    public void WhileItAnimates_TheBoxSuspendsTheNavigation_UnlessTheGameSaysOtherwise()
    {
        var screen = Build();
        screen.OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2 };
        _service.ShowLine(new DialogueLine("Hello."));
        screen.Show();
        Assert.True(screen.IsNavigationSuspended);

        screen.SuspendNavigationWhileAnimating = false;
        Assert.False(screen.IsNavigationSuspended);

        screen.SuspendNavigationWhileAnimating = true;
        Update(screen, 0.2);
        Assert.False(screen.IsNavigationSuspended);
    }

    [Fact]
    public void APressDuringTheOpening_ValidatesNoChoice()
    {
        UIRoot.BlockPointerWhileSuspended(_desktop);
        var navigation = NavigationOf(_desktop);
        var screen = Build();
        var stack = new ScreenStack(null);
        stack.PushBuilt(screen);
        int selected = 0;
        _service.ChoiceSelected += (_, _) => selected++;
        _service.ShowLine(new DialogueLine("Which one?"));
        _service.ShowChoices(new[] { "Yes", "No" });
        screen.OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 1.0 };
        screen.Show();
        Step(stack, navigation);
        screen.ChoiceButtonsForTests[0].Focus(KeyboardFocusSource.Programmatic);
        Step(stack, navigation);
        Step(stack, navigation, new KeyboardState(Keys.Z));
        Step(stack, navigation);

        Assert.True(screen.IsOpening);
        Assert.Equal(0, selected);

        for (int i = 0; i < 70 && screen.IsOpening; i++)
        {
            Step(stack, navigation);
        }

        Assert.False(screen.IsOpening);
        Step(stack, navigation);
        screen.ChoiceButtonsForTests[0].Focus(KeyboardFocusSource.Programmatic);
        Step(stack, navigation, new KeyboardState(Keys.Z));
        Step(stack, navigation);

        Assert.Equal(1, selected);
    }

    [Fact]
    public void AnUnknownCurve_IsRefusedWhenItIsSet()
    {
        var animation = new DialogueWindowAnimation();

        Assert.Throws<ArgumentException>(() => animation.Easing = "NoSuchCurve");
        Assert.Equal("CubicOut", animation.Easing);
        Assert.Throws<ArgumentOutOfRangeException>(() => animation.DurationSeconds = -1d);
        Assert.Throws<ArgumentOutOfRangeException>(() => animation.Opacity = 2f);
    }

    [Fact]
    public void AnimatingTheBox_AllocatesNothing()
    {
        var screen = Build();
        screen.OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 100.0, Scale = 0.5f };
        _service.ShowLine(new DialogueLine("Hello."));
        screen.Show();
        var frame = new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16));
        screen.Update(frame);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            screen.Update(frame);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private DialogueScreen Build()
    {
        var screen = new DialogueScreen(_service, () => _closeRequests++);
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        return screen;
    }

    private static void Update(DialogueScreen screen, double seconds)
        => screen.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(seconds)));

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
    private void Step(ScreenStack stack, UINavigationInput navigation, KeyboardState keyboard = default)
    {
        _frame++;
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(16 * _frame),
            TimeSpan.FromMilliseconds(16),
            new MouseState(-100, -100, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            keyboard));
        UIRoot.RunFrame(_desktop, navigation, stack, new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));
    }
}
