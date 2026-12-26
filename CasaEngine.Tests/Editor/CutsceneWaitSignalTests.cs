using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scripting.Coroutines;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Editor.Inspector;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The count of the Wait actions that delay an action, in the status line of the cutscene document, and the sentence of the
/// Inspector of such a Wait (ADR-0542).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneWaitSignalTests : IDisposable
{
    private const string RelativeFile = "Waits.cutscene";
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "waits";
    private const string Sentence = "This Wait delays an action.";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly List<CutsceneAssetInspectorPanel> _panels = [];

    public CutsceneWaitSignalTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-wait-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectDirectory);

        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
    }

    public void Dispose()
    {
        foreach (var panel in _panels)
        {
            panel.Dispose();
        }

        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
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

    [Fact]
    public void AnEndingWait_IsNotCounted()
    {
        var rig = Open(Sequence(Event("a"), Wait(1.5)));

        Assert.Equal("Validation OK. Not modified.", rig.Status);
    }

    [Theory]
    [InlineData(1, "1 wait delays an action: use Wrap in > At on that action instead.")]
    [InlineData(300, "300 waits delay an action: use Wrap in > At on that action instead.")]
    public void TheStatusLine_GivesTheCountOfTheWaitsBeforeAnAction(int count, string expected)
    {
        var actions = new List<JObject>();
        for (var index = 0; index < count; index++)
        {
            actions.Add(Wait(0.1));
            actions.Add(Event("e"));
        }

        var rig = Open(Sequence(actions.ToArray()));

        Assert.Equal("Validation OK. Not modified. " + expected, rig.Status);
        Assert.Empty(rig.Panel.ReadOnlyDocument!.ValidationMessages);
    }

    [Fact]
    public void ReplacingAWaitByHand_LowersTheCount_AndUndoAndRedoFollow()
    {
        var rig = Open(Sequence(Wait(2), Event("a"), Wait(3), Event("b")));
        var root = (SequenceCutsceneActionData)rig.Session.Asset.RootAction!;
        Assert.Contains("2 waits delay an action", rig.Status);

        var first = (WaitCutsceneActionData)root.Actions[0];
        rig.Panel.SelectAction(root.Actions[1]);
        Assert.Null(rig.Panel.WrapSelectedAction(CutsceneActionTypes.At));
        var at = root.Actions[1];
        Assert.Null(rig.Panel.SetProperty(at, CutsceneActionPropertyEditor.GetProperties(at).Single(property => property.Key == "seconds"), first.Seconds));
        rig.Panel.SelectAction(first);
        Assert.Null(rig.Panel.RemoveSelectedAction());

        Assert.Contains("1 wait delays an action", rig.Status);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Contains("2 waits delay an action", rig.Status);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Contains("1 wait delays an action", rig.Status);
    }

    [Fact]
    public void TheSentenceOfTheInspector_FollowsTheNeighbours()
    {
        var rig = Open(Sequence(Event("a"), Wait(1)));
        var wait = ((SequenceCutsceneActionData)rig.Session.Asset.RootAction!).Actions[1];

        rig.Panel.SelectAction(wait);
        Assert.DoesNotContain(rig.DetailsTexts, text => text.StartsWith(Sentence, StringComparison.Ordinal));

        Assert.Null(rig.Panel.AddAction(CutsceneActionTypes.Event));
        rig.Panel.SelectAction(wait);
        Assert.Contains(rig.DetailsTexts, text => text.StartsWith(Sentence, StringComparison.Ordinal));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Same(wait, rig.Panel.SelectedAction);
        Assert.DoesNotContain(rig.DetailsTexts, text => text.StartsWith(Sentence, StringComparison.Ordinal));

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Same(wait, rig.Panel.SelectedAction);
        Assert.Contains(rig.DetailsTexts, text => text.StartsWith(Sentence, StringComparison.Ordinal));
    }

    [Fact]
    public void AVersion1File_CountsItsWaitFrames()
    {
        var rig = Open(Sequence(new JObject { ["type"] = "WaitFrames", ["frames"] = 60 }, Event("a")), version: 1);
        var wait = Assert.IsType<WaitCutsceneActionData>(((SequenceCutsceneActionData)rig.Session.Asset.RootAction!).Actions[0]);

        Assert.Equal(1f, wait.Seconds);
        Assert.Contains("1 wait delays an action", rig.Status);
        Assert.Empty(rig.Panel.ReadOnlyDocument!.ValidationMessages);
    }

    private static JObject Wait(double seconds) => new() { ["type"] = "Wait", ["seconds"] = seconds };

    private static JObject Event(string name) => new() { ["type"] = "Event", ["name"] = name };

    private static JObject Sequence(params JObject[] actions) => new() { ["type"] = "Sequence", ["actions"] = new JArray(actions.Cast<object>().ToArray()) };

    private sealed class Rig
    {
        public required CutsceneAssetInspectorPanel Panel { get; init; }

        public required CutsceneDetailsPanel Details { get; init; }

        public required CutsceneEditSession Session { get; init; }

        public required MGElement Content { get; init; }

        public string Status => Content.TraverseVisualTree().OfType<MGTextBlock>().Select(text => text.Text ?? string.Empty)
            .First(text => text.StartsWith("Validation OK.", StringComparison.Ordinal) || text.Contains("validation issue(s).", StringComparison.Ordinal));

        public IEnumerable<string> DetailsTexts => Details.Content.TraverseVisualTree().OfType<MGTextBlock>().Select(text => text.Text ?? string.Empty);
    }

    private Rig Open(JObject rootAction, int version = CutsceneAsset.CurrentVersion)
    {
        var document = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Waits",
            ["type"] = "CutsceneAsset",
            ["version"] = version,
            ["schema_version"] = version,
            ["root_action"] = rootAction,
        };
        var fullPath = Path.Combine(_projectDirectory, RelativeFile);
        File.WriteAllText(fullPath, document.ToString());
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(fullPath, out var session));

        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        var panel = new CutsceneAssetInspectorPanel(harness.Window);
        _panels.Add(panel);
        panel.SetHistoryContextId(ContextId);
        panel.LoadAsset(session!, fullPath);
        var content = panel.CreateContent();

        var details = new CutsceneDetailsPanel(harness.Window);
        harness.Window.SetContent(details.CreateContent());
        details.SetEditorPanel(panel);

        return new Rig { Panel = panel, Details = details, Session = session!, Content = content };
    }
}
