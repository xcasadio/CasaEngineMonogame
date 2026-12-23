using CasaEngine.Engine.Input;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.XAML;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using XnaButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The gamepads that drive the UI (<see cref="ProjectSettings.UIGamePads"/>, ADR-0404), on a headless desktop. The state of
/// each gamepad is injected; the keyboard is the desktop's.
/// </summary>
[Collection(CasaEngine.Tests.Input.KeyboardLayoutCollection.Name)]
public sealed class UINavigationInputGamePadTests
{
    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
                Left="0" Top="0" Width="320" Height="400">
          <StackPanel Name="panel" Orientation="Vertical" Spacing="8" Padding="16">
            <Button Name="btnA" CommandName="Go" Content="A" />
            <Button Name="btnB" Content="B" />
            <Button Name="btnC" Content="C" />
            <Button Name="btnD" Content="D" />
            <Button Name="btnE" Content="E" />
          </StackPanel>
        </Window>
        """;

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGWindow _window;
    private readonly HashSet<Keys> _keys = new();
    private readonly GamePadState[] _pads = new GamePadState[4];
    private readonly int[] _reads = new int[4];
    private readonly Func<PlayerIndex, GamePadState> _readGamePad;
    private int _nowMs;
    private int _commandCount;

    public UINavigationInputGamePadTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        _window = UIScreenLoader.Load(_desktop, XamlDocumentSource.FromString(Markup, "gamepads.xaml"));
        _window.GetResources().AddCommand("Go", _ => _commandCount++);
        _desktop.Windows.Add(_window);
        _readGamePad = ReadGamePad;
    }

    [Fact]
    public void WithoutASelection_OnlyTheFirstGamepadIsRead()
    {
        var navigation = Ready(Mapping(), null);

        Hold(PlayerIndex.Two, Buttons.DPadDown);
        Step(navigation);
        Assert.Equal("btnA", Focused());
        Assert.Equal(new[] { true, false, false, false }, _reads.Select(count => count > 0));

        Hold(PlayerIndex.One, Buttons.DPadDown);
        Step(navigation);
        Assert.Equal("btnB", Focused());
    }

    [Theory]
    [InlineData(PlayerIndex.One)]
    [InlineData(PlayerIndex.Two)]
    [InlineData(PlayerIndex.Three)]
    [InlineData(PlayerIndex.Four)]
    public void WithAll_EveryGamepadMovesTheFocus(PlayerIndex gamePad)
    {
        var navigation = Ready(Mapping(), UIGamePadSelection.All);

        Hold(gamePad, Buttons.DPadDown);
        Step(navigation);

        Assert.Equal("btnB", Focused());
    }

    [Theory]
    [InlineData(PlayerIndex.One, "btnA")]
    [InlineData(PlayerIndex.Two, "btnB")]
    [InlineData(PlayerIndex.Three, "btnA")]
    [InlineData(PlayerIndex.Four, "btnB")]
    public void WithAList_OnlyItsGamepadsMoveTheFocus(PlayerIndex gamePad, string expected)
    {
        var navigation = Ready(Mapping(), UIGamePadSelection.Of(PlayerIndex.Four, PlayerIndex.Two));

        Hold(gamePad, Buttons.DPadDown);
        Step(navigation);

        Assert.Equal(expected, Focused());
    }

    /// <summary>MGUI gives the focus on the activity of its own gamepad, so a gamepad that is not chosen must not be that one.</summary>
    [Theory]
    [InlineData(new[] { PlayerIndex.Four, PlayerIndex.Two }, PlayerIndex.Four)]
    [InlineData(new[] { PlayerIndex.Two, PlayerIndex.One }, PlayerIndex.One)]
    [InlineData(null, PlayerIndex.One)]
    public void TheGamepadMGUIReads_IsAChosenOne(PlayerIndex[]? gamePads, PlayerIndex expected)
    {
        _ = new UINavigationInput(_desktop, Mapping(), gamePads == null ? null : UIGamePadSelection.Of(gamePads));

        Assert.Equal(expected, _desktop.InputTracker.GamePad.PlayerIndex);
    }

    [Fact]
    public void WithNothingFocused_ACancelOfAnotherGamepad_IsReported()
    {
        int cancels = 0;
        var navigation = new UINavigationInput(_desktop, Mapping(), UIGamePadSelection.All) { CancelNotHandled = () => cancels++ };
        Settle(navigation);
        Assert.Null(Focused());

        Hold(PlayerIndex.Two, Buttons.B);
        Step(navigation);

        Assert.Equal(1, cancels);
    }

    [Fact]
    public void EachGamepadIsReadOncePerUpdate()
    {
        var navigation = Ready(Mapping(), UIGamePadSelection.All);
        Array.Clear(_reads);

        Step(navigation);

        Assert.Equal(new[] { 1, 1, 1, 1 }, _reads);
    }

    [Theory]
    [InlineData(PlayerIndex.One)]
    [InlineData(PlayerIndex.Three)]
    public void TheGamepadAnActionNames_DoesNotCount(PlayerIndex gamePad)
    {
        var mapping = Mapping();
        mapping.Buttons[3].AddBinding(InputBinding.ForHalfAxis(AnalogAxis.LeftStickY, invert: true));
        mapping.Buttons[3].GamePadNumber = PlayerIndex.Two;
        var navigation = Ready(mapping, UIGamePadSelection.Of(PlayerIndex.One, PlayerIndex.Three));

        Hold(gamePad, Buttons.DPadDown);
        Step(navigation);
        Assert.Equal("btnB", Focused());

        Release(gamePad);
        Step(navigation);
        Tilt(gamePad, -1f);
        Step(navigation);
        Assert.Equal("btnC", Focused());
    }

    [Fact]
    public void AnActionHeldByOneGamepad_IsNotFiredAgainByAnother_UntilBothReleaseIt()
    {
        var navigation = Ready(Mapping(), UIGamePadSelection.All);

        Hold(PlayerIndex.One, Buttons.A);
        Step(navigation);
        Assert.Equal(1, _commandCount);

        Hold(PlayerIndex.Two, Buttons.A);
        Step(navigation);
        Release(PlayerIndex.One);
        Step(navigation);
        Hold(PlayerIndex.One, Buttons.A);
        Step(navigation);
        Assert.Equal(1, _commandCount);

        Release(PlayerIndex.One);
        Release(PlayerIndex.Two);
        Step(navigation);
        Hold(PlayerIndex.Two, Buttons.A);
        Step(navigation);
        Assert.Equal(2, _commandCount);
    }

    [Fact]
    public void ADirectionHeldByTwoGamepads_RepeatsAtOneRate()
    {
        var navigation = Ready(Mapping(), UIGamePadSelection.All);

        Hold(PlayerIndex.Two, Buttons.DPadDown);
        Hold(PlayerIndex.Three, Buttons.DPadDown);
        Step(navigation);
        Assert.Equal("btnB", Focused());

        Step(navigation, 99);
        Assert.Equal("btnB", Focused());
        Step(navigation, 1);
        Assert.Equal("btnC", Focused());
        Step(navigation, 49);
        Assert.Equal("btnC", Focused());
        Step(navigation, 1);
        Assert.Equal("btnD", Focused());
    }

    [Fact]
    public void TheReleasePointOfAHalfAxis_IsThatOfEachGamepad()
    {
        var mapping = Mapping();
        mapping.Buttons[3].AddBinding(InputBinding.ForHalfAxis(AnalogAxis.LeftStickY, invert: true, deadZone: 0.8f, releaseThreshold: 0.5f));
        var navigation = Ready(mapping, UIGamePadSelection.All);

        Tilt(PlayerIndex.One, -0.9f);
        Step(navigation);
        Assert.Equal("btnB", Focused());

        // The second stick is between the two points and was never held: once the first one is released, nothing is.
        Tilt(PlayerIndex.Two, -0.6f);
        Release(PlayerIndex.One);
        Step(navigation);
        Step(navigation, 200);
        Assert.Equal("btnB", Focused());

        Tilt(PlayerIndex.Two, -0.9f);
        Step(navigation);
        Assert.Equal("btnC", Focused());

        Tilt(PlayerIndex.Two, -0.6f);
        Step(navigation, 100);
        Assert.Equal("btnD", Focused());
    }

    [Fact]
    public void AButtonHeldWhenTheInputIsBuilt_IsIgnoredOnItsGamepadOnly()
    {
        var mapping = Mapping();
        mapping.Buttons.Add(Entry("start", new KeyButton(Keys.S), new KeyButton(Buttons.Start)));
        Hold(PlayerIndex.One, Buttons.A, Buttons.Start);
        var navigation = Ready(mapping, UIGamePadSelection.All);
        Assert.Equal(0, _commandCount);

        Hold(PlayerIndex.Two, Buttons.A, Buttons.Start);
        Step(navigation);

        Assert.Equal(1, _commandCount);
        Assert.True(navigation.WasEntryPressed("start"));
    }

    [Fact]
    public void ANamedEntry_IsPressedOnceByAnyChosenGamepad_AndNotByAnotherOne()
    {
        var mapping = Mapping();
        mapping.Buttons.Add(Entry("start", new KeyButton(Keys.S), new KeyButton(Buttons.Start)));
        mapping.Buttons[^1].GamePadNumber = PlayerIndex.Four;
        var navigation = Ready(mapping, UIGamePadSelection.Of(PlayerIndex.One, PlayerIndex.Two));

        Hold(PlayerIndex.Four, Buttons.Start);
        Step(navigation);
        Assert.False(navigation.WasEntryPressed("start"));

        Hold(PlayerIndex.Two, Buttons.Start);
        Step(navigation);
        Assert.True(navigation.WasEntryPressed("start"));

        Hold(PlayerIndex.One, Buttons.Start);
        Step(navigation);
        Assert.False(navigation.WasEntryPressed("start"));
    }

    [Fact]
    public void Suspended_NoGamepadReachesTheDesktop_AndAHeldButtonCountsOnceReleased()
    {
        var navigation = Ready(Mapping(), UIGamePadSelection.All);

        navigation.IsSuspended = true;
        Hold(PlayerIndex.Three, Buttons.DPadDown);
        Step(navigation);
        navigation.IsSuspended = false;
        Step(navigation, 500);
        Assert.Equal("btnA", Focused());

        Release(PlayerIndex.Three);
        Step(navigation);
        Hold(PlayerIndex.Three, Buttons.DPadDown);
        Step(navigation);
        Assert.Equal("btnB", Focused());
    }

    [Fact]
    public void AGamepadUnpluggedWhileItHoldsADirection_StopsTheRepeat_AndWorksOncePluggedAgain()
    {
        var navigation = Ready(Mapping(), UIGamePadSelection.All);
        Hold(PlayerIndex.Two, Buttons.DPadDown);
        Step(navigation);
        Step(navigation, 100);
        Assert.Equal("btnC", Focused());

        _pads[(int)PlayerIndex.Two] = GamePadState.Default;
        Assert.False(_pads[(int)PlayerIndex.Two].IsConnected);
        Step(navigation, 50);
        Step(navigation, 500);
        Assert.Equal("btnC", Focused());

        Release(PlayerIndex.Two);
        Step(navigation);
        Hold(PlayerIndex.Two, Buttons.DPadDown);
        Step(navigation);
        Assert.Equal("btnD", Focused());
    }

    /// <summary>
    /// MGUI gives the focus on any key, or any button of the one gamepad it reads, before the action is sent: the action
    /// then acts on that focus. Another gamepad only sends the action: a direction or a confirm then gives the focus and does
    /// nothing else, at once for a direction, on the next frame for a confirm.
    /// </summary>
    [Theory]
    [InlineData(Keys.Down, null, "btnB", "btnB", 0)]
    [InlineData(null, Buttons.DPadDown, "btnA", "btnA", 0)]
    [InlineData(Keys.Z, null, "btnA", "btnA", 1)]
    [InlineData(null, Buttons.A, null, "btnA", 0)]
    public void WithNothingFocused_TheFirstPressOfAnotherGamepad_OnlyGivesTheFocus(Keys? key, Buttons? button, string? expectedFocus, string expectedNextFocus, int expectedCommands)
    {
        var navigation = new UINavigationInput(_desktop, Mapping(), UIGamePadSelection.All);
        Settle(navigation);
        Assert.Null(Focused());

        if (key is { } pressedKey)
        {
            _keys.Add(pressedKey);
        }

        if (button is { } pressedButton)
        {
            Hold(PlayerIndex.Two, pressedButton);
        }

        Step(navigation);
        string? onTheFrameOfThePress = Focused();
        Step(navigation);

        Assert.Equal((expectedFocus, expectedNextFocus, expectedCommands), (onTheFrameOfThePress, Focused(), _commandCount));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFrameWithNothingNew_AllocatesNothing_WithEveryGamepad(bool throughDevices)
    {
        var mapping = Mapping();
        mapping.Buttons[3].AddBinding(InputBinding.ForHalfAxis(AnalogAxis.LeftStickY, invert: true));
        mapping.Buttons.Add(Entry("start", new KeyButton(Keys.S), new KeyButton(Buttons.Start)));
        var navigation = Ready(mapping, UIGamePadSelection.All);
        var now = TimeSpan.FromMilliseconds(_nowMs);
        for (int i = 0; i < 10; i++)
        {
            navigation.Update(now);
            navigation.Update(now, _readGamePad);
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            if (throughDevices)
            {
                navigation.Update(now);
            }
            else
            {
                navigation.Update(now, _readGamePad);
            }
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private GamePadState ReadGamePad(PlayerIndex playerIndex)
    {
        _reads[(int)playerIndex]++;
        return _pads[(int)playerIndex];
    }

    private void Hold(PlayerIndex gamePad, params Buttons[] buttons)
        => _pads[(int)gamePad] = new GamePadState(Vector2.Zero, Vector2.Zero, 0f, 0f, buttons);

    private void Tilt(PlayerIndex gamePad, float leftStickY)
        => _pads[(int)gamePad] = new GamePadState(new Vector2(0f, leftStickY), Vector2.Zero, 0f, 0f, Array.Empty<Buttons>());

    private void Release(PlayerIndex gamePad) => Hold(gamePad);

    private UINavigationInput Ready(ButtonsMapping mapping, UIGamePadSelection? gamePads)
    {
        var navigation = new UINavigationInput(_desktop, mapping, gamePads);
        Settle(navigation);
        Assert.True(_window.TryGetElementByName("btnA", out MGButton first));
        first.Focus();
        Settle(navigation);
        Assert.Equal("btnA", Focused());
        return navigation;
    }

    private void Settle(UINavigationInput navigation)
    {
        for (int i = 0; i < 4; i++)
        {
            Step(navigation);
        }
    }

    /// <summary>One frame, <paramref name="elapsedMs"/> after the previous one.</summary>
    private void Step(UINavigationInput navigation, int elapsedMs = 16)
    {
        _nowMs += elapsedMs;
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(_nowMs),
            TimeSpan.FromMilliseconds(elapsedMs),
            new MouseState(-100, -100, 0, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released),
            new KeyboardState(_keys.ToArray())));
        _desktop.Update();
        navigation.Update(TimeSpan.FromMilliseconds(_nowMs), _readGamePad);
    }

    private string? Focused() => _desktop.FocusedKeyboardHandler?.Name;

    private static ButtonsMapping Mapping()
    {
        var mapping = new ButtonsMapping { Name = "ui-mapping", RepeatInitialDelayMs = 100, RepeatIntervalMs = 50 };
        mapping.Buttons.Add(Entry("Submit", new KeyButton(Keys.Z), new KeyButton(Buttons.A)));
        mapping.Buttons.Add(Entry("Cancel", new KeyButton(Keys.X), new KeyButton(Buttons.B)));
        mapping.Buttons.Add(Entry("NavigateUp", new KeyButton(Keys.Up), new KeyButton(Buttons.DPadUp)));
        mapping.Buttons.Add(Entry("NavigateDown", new KeyButton(Keys.Down), new KeyButton(Buttons.DPadDown)));
        mapping.Buttons.Add(Entry("NavigateLeft", new KeyButton(Keys.Left), new KeyButton(Buttons.DPadLeft)));
        mapping.Buttons.Add(Entry("NavigateRight", new KeyButton(Keys.Right), new KeyButton(Buttons.DPadRight)));
        return mapping;
    }

    private static InputMapping Entry(string name, KeyButton first, KeyButton second)
        => new() { Name = name, KeyButton = first, AlternativeKeyButton = second };
}
