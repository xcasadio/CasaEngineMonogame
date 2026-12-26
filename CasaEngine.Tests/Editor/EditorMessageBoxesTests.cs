#nullable enable

using CasaEngine.Editor.Controls;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A message with many lines, such as the report of a reimport, scrolls; the buttons stay on screen.</summary>
public sealed class EditorMessageBoxesTests
{
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 720;

    [Theory]
    [InlineData(50)]
    [InlineData(300)]
    public void ALongMessageScrolls_AndTheButtonsKeepTheirPlaceAndSize(int lineCount)
    {
        var (shortButtons, _) = Open("One line.");
        string message = string.Join("\n\n", Enumerable.Range(1, lineCount).Select(line => $"Note {line}: a note of the report."));

        var (buttons, box) = Open(message);

        var screen = new Microsoft.Xna.Framework.Rectangle(0, 0, ScreenWidth, ScreenHeight);
        Assert.Equal(shortButtons.Count, buttons.Count);
        for (int index = 0; index < buttons.Count; index++)
        {
            Assert.True(screen.Contains(buttons[index].ActualLayoutBounds), $"Button {index} is at {buttons[index].ActualLayoutBounds}.");
            Assert.Equal(shortButtons[index].ActualLayoutBounds.Size, buttons[index].ActualLayoutBounds.Size);
        }

        MGScrollViewer scroll = Assert.Single(box.TraverseVisualTree<MGScrollViewer>());
        Assert.True(scroll.MaxVerticalOffset > 0);
        Assert.Contains(scroll.TraverseVisualTree<MGTextBlock>(), block => block.Text == message);
    }

    [Fact]
    public void TheMouseWheelScrollsALongMessage()
    {
        var harness = ContentBrowserViewTestHarness.Create(ScreenWidth, ScreenHeight, ScreenHeight);
        new EditorMessageBoxes(harness.Desktop).ShowMessage("Reimport", string.Join("\n\n", Enumerable.Repeat("A note.", 100)));
        int clock = 16;
        for (; clock <= 48; clock += 16)
        {
            harness.AdvanceFrame(clock);
        }

        MGScrollViewer scroll = Assert.Single(harness.Desktop.OverlayHost.ActiveOverlay.TraverseVisualTree<MGScrollViewer>());

        harness.AdvanceFrame(clock += 16, scroll.ActualLayoutBounds.Center);
        harness.AdvanceFrame(clock += 16, scroll.ActualLayoutBounds.Center, scrollWheelValue: -360);
        harness.AdvanceFrame(clock + 16, scroll.ActualLayoutBounds.Center, scrollWheelValue: -360);

        Assert.True(scroll.VerticalOffset > 0);
    }

    private static (IReadOnlyList<MGButton> Buttons, MGElement Box) Open(string message)
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(ScreenWidth, ScreenHeight);
        var boxes = new EditorMessageBoxes(desktop);
        boxes.AskSave("Reimport", message, _ => { });
        for (int frame = 1; frame <= 3; frame++)
        {
            HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, frame * 16);
        }

        MGElement box = desktop.OverlayHost.ActiveOverlay;
        return (box.TraverseVisualTree<MGButton>().Where(button => button.TraverseVisualTree<MGTextBlock>().Any(block => block.Text is "Save" or "Don't Save" or "Cancel")).ToList(), box);
    }
}
