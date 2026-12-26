#nullable enable

using CasaEngine.Editor.Controls;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The list with a filter that the asset picker and Add Component share, under the dark theme of the editor.</summary>
public sealed class EditorListDialogTests
{
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private int _clock;
    private string? _chosen;
    private MGWindow _opened = null!;

    public EditorListDialogTests()
    {
        _harness.Desktop.Resources.DefaultTheme = new MGTheme(MGTheme.BuiltInTheme.Dark, _harness.Desktop.DefaultFontFamily);
    }

    [Theory]
    [InlineData("mesh sk", "Skinned Mesh Component")]
    [InlineData("  MESH   SK ", "Skinned Mesh Component")]
    [InlineData("light", "Light Component")]
    public void OnlyTheNamesWithEveryWord_AreListed_InTheirOrder(string filter, string expected)
    {
        Open(["Light Component", "Skinned Mesh Component", "Static Mesh Component"]);

        Type(filter);

        Assert.Equal([expected], List().ItemsSource);
        Assert.Equal(expected, Selected());
    }

    [Fact]
    public void WithoutAnyMatch_TheWindowSaysSo_AndTheMainButtonAndEnterDoNothing()
    {
        Open(["alpha", "beta"]);

        Type("zzz");

        Assert.Equal(Visibility.Visible, NoResult().Visibility);
        Assert.False(Button("Select").IsEnabled);
        Press(Keys.Enter);
        Assert.Same(_opened, _harness.Window.ModalWindow);
        Assert.Null(_chosen);

        Type("be");

        Assert.Equal(Visibility.Collapsed, NoResult().Visibility);
        Assert.True(Button("Select").IsEnabled);
        Press(Keys.Enter);
        Assert.Equal("beta", _chosen);
    }

    [Fact]
    public void TheFilterHasTheFocus_AndDownUpAndEnterChooseFromIt()
    {
        Open(["a", "b", "c"]);

        Assert.Same(Filter(), _harness.Desktop.FocusedKeyboardHandler);
        Assert.Equal("a", Selected());
        Press(Keys.Down);
        Press(Keys.Down);
        Press(Keys.Up);
        Assert.Equal("b", Selected());
        Assert.Same(Filter(), _harness.Desktop.FocusedKeyboardHandler);

        Press(Keys.Enter);

        Assert.Equal("b", _chosen);
        Assert.Empty(_harness.Window.ModalWindows);
    }

    [Fact]
    public void AfterAClick_TheFilterKeepsTheFocus_AndEnterChoosesThatItem()
    {
        Open(["alpha", "beta", "gamma"]);

        Click(CenterOf("gamma"));

        Assert.Same(Filter(), _harness.Desktop.FocusedKeyboardHandler);
        Assert.Equal("gamma", Selected());
        Press(Keys.Enter);
        Assert.Equal("gamma", _chosen);
    }

    [Fact]
    public void ADoubleClick_ChoosesTheItem()
    {
        Open(["alpha", "beta", "gamma"]);
        var center = CenterOf("beta");

        Click(center);
        Click(center);

        Assert.Equal("beta", _chosen);
        Assert.Empty(_harness.Window.ModalWindows);
    }

    // The first click of a double-click selects: the second must not undo it.
    [Fact]
    public void ADoubleClickOnTheSelectedItem_ChoosesIt()
    {
        Open(["alpha", "beta"]);
        var center = CenterOf("alpha");

        Click(center);
        Click(center);

        Assert.Equal("alpha", _chosen);
        Assert.Empty(_harness.Window.ModalWindows);
    }

    [Fact]
    public void TheCurrentItem_IsSelectedAndVisible_AtTheOpening()
    {
        var items = Enumerable.Range(1, 300).Select(i => $"item {i:000}").ToList();

        Open(items, items[249]);

        Assert.Equal("item 250", Selected());
        var viewport = List().ScrollViewer.LayoutBounds;
        var row = List().TraverseVisualTree<MGTextBlock>().Single(text => text.Text == "item 250");
        Assert.InRange(CenterOnScreen(row).Y, viewport.Top, viewport.Bottom);

        Press(Keys.Enter);
        Assert.Equal("item 250", _chosen);
    }

    [Fact]
    public void TheSelectionMovedOutOfView_IsScrolledTo()
    {
        var items = Enumerable.Range(1, 300).Select(i => $"item {i:000}").ToList();
        Open(items);

        for (int i = 0; i < 40; i++)
        {
            Press(Keys.Down);
        }

        Assert.Equal("item 041", Selected());
        Assert.True(List().ScrollViewer.VerticalOffset > 0);
    }

    private void Open(List<string> items, string? current = null)
    {
        _ = new EditorListDialog<string>(_harness.Window, 420, 500, "Pick", null!, "Select", items, item => item, current!, item =>
        {
            _chosen = item;
            return true;
        });
        Frames(4);
        _opened = Assert.IsType<MGWindow>(_harness.Window.ModalWindow);
    }

    private MGTextBox Filter() => _opened.TraverseVisualTree<MGTextBox>().Single();

    private MGListBox<string> List() => _opened.TraverseVisualTree<MGListBox<string>>().Single();

    private string? Selected() => List().SelectedDataItems.SingleOrDefault();

    private MGTextBlock NoResult() => _opened.TraverseVisualTree<MGTextBlock>().Single(text => text.Text == "No result");

    private MGButton Button(string label) => _opened.TraverseVisualTree<MGButton>()
        .Single(button => button.TraverseVisualTree<MGTextBlock>().Any(text => text.Text == label));

    private Point CenterOf(string name) => CenterOnScreen(List().TraverseVisualTree<MGTextBlock>().Single(text => text.Text == name));

    private static Point CenterOnScreen(MGElement element)
        => element.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, element.LayoutBounds).Center;

    private void Type(string text)
    {
        Filter().SetText(text);
        Frames(3);
    }

    private void Frames(int count)
    {
        for (int frame = 0; frame < count; frame++)
        {
            _harness.AdvanceFrame(_clock += 16);
        }
    }

    private void Press(Keys key)
    {
        _harness.AdvanceFrame(_clock += 16, pressedKeys: [key]);
        Frames(2);
    }

    private void Click(Point position)
    {
        _harness.AdvanceFrame(_clock += 16, position);
        _clock = _harness.Click(_clock + 16, position);
        _harness.AdvanceFrame(_clock += 16, position);
    }
}
