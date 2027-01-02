using CasaEngine.Editor.Controls;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The number fields of the editor read "1,5" as 1.5, and an integer field refuses it (MGUI ADR-0053).</summary>
public sealed class EditorDecimalFieldTests
{
    [Theory]
    [InlineData("1,5", 1.5f)]
    [InlineData("1.5", 1.5f)]
    [InlineData("-0,25", -0.25f)]
    [InlineData("1,000", 1f)]
    public void ANumericField_ReadsADecimalComma(string typed, float expected)
    {
        var field = CreateField();

        field.TextBox.SetText(typed);

        Assert.Equal(expected, field.Value);
    }

    [Theory]
    [InlineData("1,5")]
    [InlineData("1.5")]
    public void AnIntegerNumericField_RefusesWhatIsNotAnInteger(string typed)
    {
        var field = CreateField();
        field.IsInteger = true;
        field.Value = 3f;

        field.TextBox.SetText(typed);

        Assert.Equal(3f, field.Value);
    }

    [Theory]
    [InlineData("1,5", 3f)]
    [InlineData("1,500", 3f)]
    [InlineData("4", 4f)]
    public void AnIntegerNumericField_TakesWhatIsTyped_OnlyWhenItIsLeft(string typed, float expected)
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 400, 200);
        desktop.Windows.Add(window);
        var field = new NumericField(window, min: 1f, max: 5f) { IsInteger = true };
        window.SetContent(field);
        field.Value = 3f;
        int time = 0;
        void Frames()
        {
            for (int frame = 0; frame < 3; frame++)
            {
                HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, time += 16);
            }
        }

        Frames();
        desktop.QueueFocusedKeyboardHandler(field.TextBox, KeyboardFocusSource.Programmatic);
        Frames();

        // One character at a time, as the keyboard writes it.
        for (int length = 1; length <= typed.Length; length++)
        {
            field.TextBox.SetText(typed[..length]);
            Assert.Equal(3f, field.Value);
        }

        desktop.ClearFocusedKeyboardHandler();
        Frames();

        Assert.Equal(expected, field.Value);
        Assert.Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), field.TextBox.Text);
    }

    [Fact]
    public void ALeftNumericField_ShowsAPointAgain()
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 400, 200);
        desktop.Windows.Add(window);
        var field = new NumericField(window);
        window.SetContent(field);
        int time = 0;
        void Frames()
        {
            for (int frame = 0; frame < 3; frame++)
            {
                HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, time += 16);
            }
        }

        Frames();
        desktop.QueueFocusedKeyboardHandler(field.TextBox, KeyboardFocusSource.Programmatic);
        Frames();
        field.TextBox.SetText("1,5");
        desktop.ClearFocusedKeyboardHandler();
        Frames();

        Assert.Equal("1.5", field.TextBox.Text);
    }

    [Fact]
    public void ThePreviewPatcher_ReadsADecimalCommaOpacity()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var text = new MGTextBlock(new MGWindow(desktop, 0, 0, 200, 100), "a");

        Assert.True(MGElementPropertyApplier.TryApply(text, "Opacity", "0,5"));

        Assert.Equal(0.5f, text.Opacity);
    }

    private static NumericField CreateField()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        return new NumericField(new MGWindow(desktop, 0, 0, 400, 200));
    }
}
