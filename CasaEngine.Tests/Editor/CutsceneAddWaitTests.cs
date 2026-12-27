using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Cutscenes;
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
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// A Wait is added only where it holds an end (ADR-0542): the addition is refused, and the context menu does not offer it,
/// where the Wait would come before an action.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneAddWaitTests : IDisposable
{
    private const string RelativeFile = "AddWait.cutscene";
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "add-wait";
    private const string Refusal = "A Wait only holds an end. To delay the next action, select it and use Wrap in > At.";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly List<CutsceneAssetInspectorPanel> _panels = [];

    public CutsceneAddWaitTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-add-wait-" + Guid.NewGuid().ToString("N"));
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

    [Theory]
    [InlineData("Sequence")]
    [InlineData("Repeat")]
    [InlineData("At")]
    public void AWaitBeforeAnAction_IsRefused_AndChangesNothing(string container)
    {
        var rig = Open(Sequence(Container(container, Event("a"), Event("b"))));
        var list = CutsceneActionCatalog.GetChildren(Root(rig).Actions[0]);
        rig.Panel.SelectAction(list[0]);

        Assert.Equal(Refusal, rig.Panel.GetAddRefusal(CutsceneActionTypes.Wait));
        Assert.Equal(Refusal, rig.Panel.AddAction(CutsceneActionTypes.Wait));
        Assert.Equal(2, CutsceneActionCatalog.GetChildren(Root(rig).Actions[0]).Count);
        Assert.Equal("Validation OK. Not modified.", rig.Status);
        Assert.DoesNotContain(CutsceneActionTypes.Wait, OfferedTypes(rig));
    }

    [Theory]
    [InlineData("Sequence")]
    [InlineData("Repeat")]
    [InlineData("At")]
    public void AWaitAtTheEndOfAList_IsAdded(string container)
    {
        var rig = Open(Sequence(Container(container, Event("a"), Event("b"))));
        rig.Panel.SelectAction(CutsceneActionCatalog.GetChildren(Root(rig).Actions[0])[1]);

        Assert.Contains(CutsceneActionTypes.Wait, OfferedTypes(rig));
        Assert.Null(rig.Panel.GetAddRefusal(CutsceneActionTypes.Wait));
        Assert.Null(rig.Panel.AddAction(CutsceneActionTypes.Wait));
        Assert.IsType<WaitCutsceneActionData>(CutsceneActionCatalog.GetChildren(Root(rig).Actions[0])[2]);
    }

    [Fact]
    public void AWaitFollowedOnlyByWaits_IsAdded()
    {
        var rig = Open(Sequence(Event("a"), Wait(1)));
        rig.Panel.SelectAction(Root(rig).Actions[0]);

        Assert.Null(rig.Panel.AddAction(CutsceneActionTypes.Wait));
        Assert.Equal(3, Root(rig).Actions.Count);
    }

    [Fact]
    public void AWaitInAParallel_IsAdded()
    {
        var rig = Open(Sequence(Container("Parallel", Event("a"), Event("b")), Event("c")));
        rig.Panel.SelectAction(CutsceneActionCatalog.GetChildren(Root(rig).Actions[0])[0]);

        Assert.Contains(CutsceneActionTypes.Wait, OfferedTypes(rig));
        Assert.Null(rig.Panel.AddAction(CutsceneActionTypes.Wait));
        Assert.Equal(3, CutsceneActionCatalog.GetChildren(Root(rig).Actions[0]).Count);
    }

    [Fact]
    public void AddHere_PutsAWaitInItsOwnAt_WhereItIsAnEnd()
    {
        var rig = Open(Container("Parallel", Event("a"), Event("b")));
        rig.Panel.SelectAction(CutsceneActionCatalog.GetChildren(rig.Session.Asset.RootAction!)[0]);

        Assert.Null(rig.Panel.GetAddActionAtRefusal(CutsceneActionTypes.Wait, 1));
        Assert.Null(rig.Panel.AddActionAt(CutsceneActionTypes.Wait, 1));
        Assert.Equal("Validation OK. Modified.  |  Add Wait at 1 s", rig.Status);
    }

    [Fact]
    public void TheOtherTypes_AreAddedBeforeAnAction()
    {
        var rig = Open(Sequence(Event("a"), Event("b")));
        rig.Panel.SelectAction(Root(rig).Actions[0]);

        var offered = OfferedTypes(rig);
        Assert.Equal(CutsceneActionCatalog.Kinds.Count - 1, offered.Count);
        Assert.Null(rig.Panel.GetAddRefusal(CutsceneActionTypes.Event));
        Assert.Null(rig.Panel.AddAction(CutsceneActionTypes.Event));
        Assert.Equal(3, Root(rig).Actions.Count);
    }

    [Fact]
    public void AnActionAddedAfterAnEndingWait_IsAccepted_AndTheWaitIsCounted()
    {
        var rig = Open(Sequence(Event("a"), Wait(1)));
        rig.Panel.SelectAction(Root(rig).Actions[1]);

        Assert.Null(rig.Panel.AddAction(CutsceneActionTypes.FadeScreen));
        Assert.Contains("1 wait delays an action", rig.Status);
    }

    private static SequenceCutsceneActionData Root(Rig rig) => (SequenceCutsceneActionData)rig.Session.Asset.RootAction!;

    private static JObject Container(string type, params JObject[] actions)
    {
        var container = new JObject { ["type"] = type, ["actions"] = new JArray(actions.Cast<object>().ToArray()) };
        if (type == "Repeat")
        {
            container["count"] = 2;
        }

        if (type == "At")
        {
            container["seconds"] = 1;
        }

        return container;
    }

    // The types the Add entry of the context menu offers for the selection.
    private static List<string> OfferedTypes(Rig rig)
    {
        var menu = CutsceneActionMenu.Create(rig.Window, rig.Panel, null)!;
        var add = CutsceneMenuProbe.Button(menu, "Add");
        var types = new List<string>();
        foreach (var category in CutsceneMenuProbe.Labels(add.Submenu!))
        {
            types.AddRange(CutsceneMenuProbe.Labels(CutsceneMenuProbe.Button(add.Submenu!, category).Submenu!));
        }

        return types;
    }

    private static JObject Wait(double seconds) => new() { ["type"] = "Wait", ["seconds"] = seconds };

    private static JObject Event(string name) => new() { ["type"] = "Event", ["name"] = name };

    private static JObject Sequence(params JObject[] actions) => new() { ["type"] = "Sequence", ["actions"] = new JArray(actions.Cast<object>().ToArray()) };

    private sealed class Rig
    {
        public required CutsceneAssetInspectorPanel Panel { get; init; }

        public required MGWindow Window { get; init; }

        public required CutsceneEditSession Session { get; init; }

        public required MGElement Content { get; init; }

        public string Status => Content.TraverseVisualTree().OfType<MGTextBlock>().Select(text => text.Text ?? string.Empty)
            .First(text => text.StartsWith("Validation OK.", StringComparison.Ordinal) || text.Contains("validation issue(s).", StringComparison.Ordinal));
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

        return new Rig { Panel = panel, Window = harness.Window, Session = session!, Content = content };
    }
}
