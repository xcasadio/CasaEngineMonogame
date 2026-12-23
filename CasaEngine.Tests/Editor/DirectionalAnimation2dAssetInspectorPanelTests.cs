using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Editor.Inspector;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The document of a <c>.directionalAnim2d</c> asset, without a GPU: its rows on the headless MGUI desktop, the errors it shows,
/// the editor history and the file it writes. The asset catalog and the project path are global state, hence the collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DirectionalAnimation2dAssetInspectorPanelTests : IDisposable
{
    private static readonly Guid Front = Guid.Parse("d1000000-0000-0000-0000-00000000000a");
    private static readonly Guid Side = Guid.Parse("d1000000-0000-0000-0000-00000000000b");
    private static readonly Guid TextureId = Guid.Parse("d2000000-0000-0000-0000-000000000001");

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly string _contextId = "panel_directional_" + Guid.NewGuid().ToString("N");

    public DirectionalAnimation2dAssetInspectorPanelTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-directional-inspector-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectDirectory);
        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectDirectory;

        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(Front) { Name = "walk_front", FileName = "Animations/walk_front.anim2d" });
        AssetCatalog.AddInternal(new AssetInfo(Side) { Name = "walk_side", FileName = "Animations/walk_side.anim2d" });
        AssetCatalog.AddInternal(new AssetInfo(TextureId) { Name = "sheet", FileName = "Textures/sheet.png" });
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();

        try
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is harmless.
        }
    }

    private EditorHistoryContext Context => new(EditorHistoryContextKind.DirectionalAnimation2d, _contextId);

    private string FullPath => Path.Combine(_projectDirectory, "walk.directionalAnim2d");

    private DirectionalAnimation2dAssetInspectorPanel Open(params DirectionalAnimation2dDirection[] directions)
    {
        var data = new DirectionalAnimation2dData { Name = "walk" };
        data.Directions.AddRange(directions);
        var harness = ContentBrowserViewTestHarness.Create(900, 900, surfaceHeight: 900);
        var panel = new DirectionalAnimation2dAssetInspectorPanel(harness.Window);
        panel.SetHistoryContextId(_contextId);
        panel.LoadAsset(data, FullPath);
        panel.CreateContent();
        panel.CreateInspectorContent();
        return panel;
    }

    private static DirectionalAnimation2dDirection Direction(float angle, Guid animation, bool flipX = false)
        => new() { AngleDegrees = angle, AnimationId = animation, FlipX = flipX };

    private static (float, Guid, bool)[] Rows(DirectionalAnimation2dAssetInspectorPanel panel)
    {
        var rows = new List<(float, Guid, bool)>();
        for (var index = 0; panel.Inspector.Tree.TryFind($"directions/direction{index}", out _); index++)
        {
            rows.Add((
                Prop<float>(panel, index, "angle").GetValue(),
                Prop<Guid>(panel, index, "animation").GetValue(),
                Prop<bool>(panel, index, "flipx").GetValue()));
        }

        return rows.ToArray();
    }

    private static IInspectorProperty<T> Prop<T>(DirectionalAnimation2dAssetInspectorPanel panel, int index, string name)
        => InspectorAdoptionAssert.Property<T>(panel.Inspector, $"directions/direction{index}/{name}");

    private EditorHistoryStack History()
    {
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        return stack;
    }

    private static string TextOf(MGElement content)
        => string.Join("\n", content.TraverseVisualTree().OfType<MGTextBlock>().Select(block => block.Text));

    [Fact]
    public void TheInspector_ListsTheDirectionsInOrder_AndIsNotModified()
    {
        var panel = Open(Direction(0f, Front), Direction(90f, Side, flipX: true));

        Assert.Equal(new[] { (0f, Front, false), (90f, Side, true) }, Rows(panel));
        Assert.Empty(panel.Errors);
        Assert.False(panel.IsModified);
    }

    [Fact]
    public void TheAnimationRow_ListsOnlyTheAnimations()
    {
        var panel = Open(Direction(0f, Front));

        var editor = InspectorAdoptionAssert.BindEditor<EditorAssetValueEditor>(panel.Inspector, "directions/direction0/animation");

        Assert.Equal(new[] { Front, Side }, editor.Selector.GetPickableAssets().Select(info => info.Id));
    }

    [Fact]
    public void EveryCommand_IsOneEntry_ThatUndoAndRedoFollow()
    {
        var panel = Open(Direction(0f, Front), Direction(90f, Side));
        var states = new List<(float, Guid, bool)[]> { Rows(panel) };

        void Record(string description)
        {
            Assert.Equal(description, History().UndoDescription);
            Assert.True(panel.IsModified);
            Assert.False(panel.IsDirty);
            states.Add(Rows(panel));
        }

        panel.AddDirection();
        Record("Add direction");
        Assert.True(Prop<Guid>(panel, 2, "animation").TrySetValue(Side));
        Record("Set Direction 3 animation");
        Assert.True(Prop<bool>(panel, 2, "flipx").TrySetValue(true));
        Record("Set Direction 3 mirror");
        Assert.True(Prop<float>(panel, 2, "angle").TrySetValue(270.0004f));
        Record("Set Direction 3 angle");
        panel.MoveDirection(2, -1);
        Record("Set Direction order");
        panel.RemoveDirection(0);
        Record("Remove direction");

        Assert.Equal(new[] { (270f, Side, true), (90f, Side, false) }, Rows(panel));

        for (var index = states.Count - 2; index >= 0; index--)
        {
            History().Undo();
            Assert.Equal(states[index], Rows(panel));
        }

        Assert.False(History().CanUndo);
        Assert.False(panel.IsModified);

        for (var index = 1; index < states.Count; index++)
        {
            History().Redo();
            Assert.Equal(states[index], Rows(panel));
        }
    }

    [Fact]
    public void AMoveOutOfTheList_AndTheSameValue_AddNoEntry()
    {
        var panel = Open(Direction(0f, Front), Direction(90f, Side));

        panel.MoveDirection(0, -1);
        panel.MoveDirection(1, 1);
        panel.RemoveDirection(2);
        Assert.True(Prop<float>(panel, 1, "angle").TrySetValue(90f));

        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));
        Assert.Equal(new[] { (0f, Front, false), (90f, Side, false) }, Rows(panel));
    }

    [Fact]
    public void TwoEqualAngles_AreAnErrorThatNamesBothDirections_InTheTabAndInTheInspector_UntilUndone()
    {
        var panel = Open(Direction(0f, Front), Direction(90f, Side));

        Assert.True(Prop<float>(panel, 1, "angle").TrySetValue(360f));

        var error = Assert.Single(panel.Errors);
        Assert.Contains("the directions 1 (0°) and 2 (360°) have the same angle", error, StringComparison.Ordinal);
        Assert.Contains(error, TextOf(panel.CreateContent()), StringComparison.Ordinal);
        Assert.Contains(error, TextOf(panel.CreateInspectorContent()), StringComparison.Ordinal);

        History().Undo();

        Assert.Empty(panel.Errors);
        Assert.DoesNotContain(error, TextOf(panel.CreateContent()), StringComparison.Ordinal);
        Assert.DoesNotContain(error, TextOf(panel.CreateInspectorContent()), StringComparison.Ordinal);
    }

    [Fact]
    public void AnAnimationThatLeavesTheCatalog_IsAnErrorOnceTheErrorsAreRefreshed()
    {
        var panel = Open(Direction(0f, Front), Direction(90f, TextureId));
        Assert.Contains("direction 2", Assert.Single(panel.Errors), StringComparison.Ordinal);

        AssetCatalog.ClearInternal();
        panel.RefreshReferences();

        Assert.Equal(2, panel.Errors.Count);
    }

    [Fact]
    public void TheAngleSlider_NamesTheDirectionThatIsShown()
    {
        var panel = Open(Direction(0f, Front), Direction(90f, Side), Direction(270f, Side, flipX: true));
        var content = panel.CreateContent().TraverseVisualTree().ToList();
        var slider = content.OfType<MGSlider>().Single(element => Equals(element.Tag, DirectionalAnimation2dAssetInspectorPanel.AngleSliderTag));
        var text = content.OfType<MGTextBlock>().Single(element => Equals(element.Tag, DirectionalAnimation2dAssetInspectorPanel.DirectionTextTag));
        Assert.Equal("Direction 1 (0°)", text.Text);

        slider.SetValue(260f);
        Assert.Equal("Direction 3 (270°), mirrored", text.Text);

        // Moving the slider is not an edit of the asset; an edit names the direction again.
        Assert.False(panel.IsModified);
        Assert.True(Prop<bool>(panel, 2, "flipx").TrySetValue(false));
        Assert.Equal("Direction 3 (270°)", text.Text);
    }

    [Theory]
    [InlineData(new float[0], 0f)]
    [InlineData(new[] { 0f }, 180f)]
    [InlineData(new[] { 0f, 180f }, 90f)]
    [InlineData(new[] { 0f, 90f, 180f }, 270f)]
    [InlineData(new[] { 350f, 10f }, 180f)]
    [InlineData(new[] { -90f, 90f, 0f }, 180f)]
    public void ANewDirection_TakesTheMiddleOfTheWidestGap(float[] angles, float expected)
    {
        var directions = angles.Select(angle => Direction(angle, Front)).ToList();

        Assert.Equal(expected, DirectionalAnimation2dAssetInspectorPanel.FindFreeAngle(directions));
    }

    [Fact]
    public void Save_WritesTheDirections_AndTheFileOpensAgainTheSame()
    {
        var panel = Open(Direction(0f, Front));
        panel.AddDirection();
        Prop<Guid>(panel, 1, "animation").TrySetValue(Side);
        Prop<bool>(panel, 1, "flipx").TrySetValue(true);

        Assert.True(panel.TrySaveLoadedAsset(out var error), error);

        Assert.False(panel.IsModified);
        var directions = (JArray)JObject.Parse(File.ReadAllText(FullPath))["directions"];
        Assert.Equal(new[] { 0f, 180f }, directions.Select(direction => (float)direction["angle_degrees"]));
        Assert.True(DirectionalAnimation2dAssetInspectorPanel.TryLoadAsset(FullPath, out var loaded));
        Assert.Equal(
            new[] { (0f, Front, false), (180f, Side, true) },
            loaded.Directions.Select(direction => (direction.AngleDegrees, direction.AnimationId, direction.FlipX)));
        Assert.Equal(panel.LoadedData.Id, loaded.Id);

        // Undoing past the save differs from the file again.
        History().Undo();
        Assert.True(panel.IsModified);
    }

    [Fact]
    public void ASetWithErrors_SavesAndOpensAgain()
    {
        var panel = Open();
        panel.AddDirection();
        Assert.NotEmpty(panel.Errors);

        Assert.True(panel.TrySaveLoadedAsset(out var error), error);

        Assert.True(DirectionalAnimation2dAssetInspectorPanel.TryLoadAsset(FullPath, out var loaded));
        Assert.Equal(Guid.Empty, Assert.Single(loaded.Directions).AnimationId);
        Assert.Contains("cannot play it yet", TextOf(panel.CreateInspectorContent()), StringComparison.Ordinal);
    }

    [Fact]
    public void Reload_TakesTheFileBack_AndForgetsTheHistory()
    {
        var panel = Open(Direction(0f, Front));
        Assert.True(panel.TrySaveLoadedAsset(out _));
        panel.AddDirection();

        Assert.True(panel.ReloadFromDisk());

        Assert.Equal(new[] { (0f, Front, false) }, Rows(panel));
        Assert.False(panel.IsModified);
        Assert.False(History().CanUndo);
    }

    [Fact]
    public void ANewAsset_IsWrittenAndCatalogued_WithAFreeName()
    {
        Assert.True(GameEditor.TryCreateDirectionalAnimation2dAssetInFolder(_projectDirectory, out var first, out var error), error);
        Assert.True(GameEditor.TryCreateDirectionalAnimation2dAssetInFolder(_projectDirectory, out var second, out error), error);

        Assert.Equal("NewDirectionalAnimation.directionalAnim2d", Path.GetFileName(first));
        Assert.Equal("NewDirectionalAnimation_2.directionalAnim2d", Path.GetFileName(second));
        Assert.True(DirectionalAnimation2dAssetInspectorPanel.TryLoadAsset(second, out var data));
        Assert.Equal("NewDirectionalAnimation_2", data.Name);
        Assert.Empty(data.Directions);
        Assert.Equal(data.Id, AssetCatalog.GetByFileName(Path.GetFileName(second)).Id);
    }

    [Fact]
    public void TheDocument_HasItsOwnHistoryContext()
    {
        var context = EditorHistoryContext.FromDocument(
            new EditorDocumentContext(EditorDocumentKind.DirectionalAnimation2d, "panel_x", "Walk", null));

        Assert.Equal(new EditorHistoryContext(EditorHistoryContextKind.DirectionalAnimation2d, "panel_x"), context);
    }
}
