#nullable enable

using CasaEngine.Editor.ProjectLauncher;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Enter in the project launcher does what its main button of the moment does, under the dark theme of the editor.</summary>
public sealed class ProjectLauncherKeyboardTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "casa-launcher-" + Guid.NewGuid().ToString("N"));
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly List<string> _projects = new();
    private int _clock;
    private string? _openedProject;
    private (string Name, string Path)? _created;
    private int _closedWithoutProject;

    public ProjectLauncherKeyboardTests()
    {
        Directory.CreateDirectory(_root);
        _harness.Desktop.Resources.DefaultTheme = new MGTheme(MGTheme.BuiltInTheme.Dark, _harness.Desktop.DefaultFontFamily);
    }

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void Enter_InTheNewProjectForm_CreatesTheProject_AndOpensNoRecentOne()
    {
        var launcher = Show(3);
        List(launcher).SelectedValue = _projects[0];
        Click(Center(Button(launcher, "New Project")));
        Click(Center(Button(launcher, "New Project")));
        var boxes = launcher.TraverseVisualTree<MGTextBox>().ToList();
        Assert.Equal(2, boxes.Count);
        Assert.Same(boxes[0], _harness.Desktop.FocusedKeyboardHandler);
        boxes[0].SetText("Fresh");
        boxes[1].SetText(_root);
        Frames(2);

        Press(Keys.Enter);

        Assert.Null(_openedProject);
        Assert.Equal(("Fresh", _root), _created);
        Assert.Empty(_harness.Window.ModalWindows);
    }

    [Fact]
    public void Enter_AfterTheFormIsCancelled_OpensTheSelectedProjectAgain()
    {
        var launcher = Show(3);
        Click(Center(Button(launcher, "New Project")));
        Click(Center(Button(launcher, "Cancel")));
        List(launcher).SelectedValue = _projects[1];
        List(launcher).Focus();
        Frames(2);

        Press(Keys.Enter);

        Assert.Null(_created);
        Assert.Equal(_projects[1], _openedProject);
    }

    [Fact]
    public void AProjectToCreate_IsNotListedBeforeItExists()
    {
        var launcher = Show(1);
        Click(Center(Button(launcher, "New Project")));
        var boxes = launcher.TraverseVisualTree<MGTextBox>().ToList();
        boxes[0].SetText("Fresh");
        boxes[1].SetText(_root);
        Frames(2);

        Press(Keys.Enter);

        Assert.Equal(("Fresh", _root), _created);
        Assert.Equal(_projects, new RecentProjectsStore(Path.Combine(_root, RecentProjectsStore.FileName)).Load());
    }

    [Fact]
    public void ClosingItWithoutAChoice_IsTold_AndChoosingIsNot()
    {
        Show(2);
        Press(Keys.Escape);
        Assert.Equal(1, _closedWithoutProject);

        Show(0);
        Press(Keys.Down);
        Press(Keys.Enter);

        Assert.NotNull(_openedProject);
        Assert.Equal(1, _closedWithoutProject);
    }

    [Fact]
    public void AskedForANewProject_ItOpensOnTheForm()
    {
        new ProjectLauncherWindow(_harness.Window, _ => { }, (_, _) => { }, null, _root).Show(newProject: true);
        Frames(4);

        var launcher = Assert.IsType<MGWindow>(_harness.Window.ModalWindow);
        Assert.Equal(2, launcher.TraverseVisualTree<MGTextBox>().Count());
        var create = Button(launcher, "Create");
        var bounds = create.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, create.LayoutBounds);
        // Squeezed by the window, the button was a few pixels high.
        Assert.True(bounds.Height == Button(launcher, "Open Selected").LayoutBounds.Height && bounds.Bottom <= launcher.Top + launcher.WindowHeight, $"Create at {bounds}");
    }

    [Fact]
    public void ARememberedProject_ComesFirstOnce()
    {
        var store = new RecentProjectsStore(Path.Combine(_root, RecentProjectsStore.FileName));
        store.Save(["a", "b"]);

        store.Remember("b");

        Assert.Equal(["b", "a"], store.Load());
    }

    [Theory]
    [InlineData(30)]
    [InlineData(150)]
    public void ArrowsThenEnter_OpenTheChosenProject(int count)
    {
        var launcher = Show(count);

        Press(Keys.Down);
        Press(Keys.Down);
        var chosen = Assert.Single(List(launcher).SelectedDataItems);
        Press(Keys.Enter);

        Assert.Equal(chosen, _openedProject);
        Assert.Empty(_harness.Window.ModalWindows);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ADoubleClickOnARecentProject_OpensIt(int index)
    {
        var launcher = Show(3);
        var row = List(launcher).TraverseVisualTree<MGTextBlock>().Single(text => text.Text.Contains($"p{index:000}.json\n"));
        var center = Center(row);

        Click(center);
        Click(center);

        Assert.Equal(_projects[index], _openedProject);
        Assert.Empty(_harness.Window.ModalWindows);
    }

    private MGWindow Show(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var file = Path.Combine(_root, $"p{i:000}.json");
            File.WriteAllText(file, "{}");
            _projects.Add(file);
        }

        new RecentProjectsStore(Path.Combine(_root, RecentProjectsStore.FileName)).Save(_projects);
        new ProjectLauncherWindow(_harness.Window, file => _openedProject = file, (name, path) => _created = (name, path), null, _root,
            () => _closedWithoutProject++).Show();
        Frames(4);
        return Assert.IsType<MGWindow>(_harness.Window.ModalWindow);
    }

    private static MGListBox<string> List(MGWindow window) => window.TraverseVisualTree<MGListBox<string>>().Single();

    private static MGButton Button(MGWindow window, string label) => window.TraverseVisualTree<MGButton>()
        .Single(button => button.TraverseVisualTree<MGTextBlock>().Any(text => text.Text == label));

    private static Point Center(MGElement element)
        => element.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, element.LayoutBounds).Center;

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
        Frames(3);
    }
}
