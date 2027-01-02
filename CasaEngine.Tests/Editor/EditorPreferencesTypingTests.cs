using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A number typed in "Zoom steps per notch", read when the field is left, is not lost when the panel or the editor goes.</summary>
public sealed class EditorPreferencesTypingTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-editor-preferences-" + Guid.NewGuid().ToString("N"));
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(550, 400);
    private readonly EditorPreferencesStore _store;
    private readonly DockTabGroupNode _group = new();
    private readonly DockPanelNode _preferences = new("preferences") { Title = "Preferences" };
    private readonly DockLayoutModel _layout;
    private readonly MGTextBox _textBox;
    private int _time;

    public EditorPreferencesTypingTests()
    {
        _store = new EditorPreferencesStore(Path.Combine(_directory, "editor.preferences.json"));
        var content = new EditorPreferencesPanel(_harness.Window, _store).CreateContent();
        _preferences.ContentFactory = () => content;
        _group.AddPanel(_preferences, -1);
        _group.AddPanel(new DockPanelNode("other") { Title = "Other", ContentFactory = () => new MGTextBlock(_harness.Window, "other") }, -1);
        _group.SetActivePanel(_preferences.Id);
        _layout = new DockLayoutModel(_group);
        _harness.Window.SetContent(new MGDockHost(_harness.Window) { LayoutModel = _layout });
        Frames();

        var field = content.TraverseVisualTree().OfType<NumericField>().Single(x => x.Label == "Zoom steps per notch");
        _textBox = field.TextBox;
        _harness.Desktop.QueueFocusedKeyboardHandler(_textBox, KeyboardFocusSource.Programmatic);
        Frames();
        _textBox.SetText("4");
        Assert.Equal(1, Steps);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private int Steps => _store.Current.Camera2d.ZoomStepsPerNotch;

    private void Frames()
    {
        for (int frame = 0; frame < 3; frame++)
        {
            _harness.AdvanceFrame(_time += 16);
        }
    }

    [Fact]
    public void Enter_TakesTheTypedNumber()
    {
        _harness.AdvanceFrame(_time += 16, pressedKeys: [Keys.Enter]);
        Frames();

        Assert.Equal(4, Steps);
        Assert.Same(_textBox, _harness.Desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void Escape_PutsTheValueOfBeforeBack()
    {
        _harness.AdvanceFrame(_time += 16, pressedKeys: [Keys.Escape]);
        Frames();

        Assert.Equal("1", _textBox.Text);
        _group.SetActivePanel("other");
        Frames();
        Assert.Equal(1, Steps);
    }

    [Fact]
    public void AnotherTab_TakesTheTypedNumber()
    {
        _group.SetActivePanel("other");
        Frames();

        Assert.Equal(4, Steps);
    }

    [Fact]
    public void ClosingThePanel_TakesTheTypedNumber()
    {
        DockOperation.RemovePanel(_layout, _preferences);
        Frames();

        Assert.Equal(4, Steps);
    }

    /// <summary>What <c>GameEditor.OnExiting</c> does before it ends: leave the text box, then write the file.</summary>
    [Fact]
    public void LeavingTheEditor_WritesTheTypedNumber()
    {
        GameEditor.CommitFocusedTextBox(_harness.Desktop);
        _store.Flush();

        var written = new EditorPreferencesStore(_store.FilePath);
        written.Load();
        Assert.Equal(4, written.Current.Camera2d.ZoomStepsPerNotch);
    }
}
