using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Dialogue;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Editor.Inspector;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// A <c>ShowDialogue</c> in the cutscene document (ADR-0569): added, filled, undone and redone, and changed from a direct text to a
/// line of a dialogue asset, chosen in the list of the lines of that asset.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneDialogueRowsTests : IDisposable
{
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "dialogue";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);

    private readonly string _projectDirectory = Directory.CreateTempSubdirectory("cutscene-dialogue-").FullName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly CutsceneAssetInspectorPanel _document;
    private readonly CutsceneDetailsPanel _details;
    private readonly string _path;

    public CutsceneDialogueRowsTests()
    {
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
        AddDialogue("bridge", ("line:wait", "Wait for me"), ("line:hurry", "Hurry up, we have so little time left before it all falls"));
        AddDialogue("tunnel", ("line:dark", "Dark"));

        _path = Path.Combine(_projectDirectory, "Talk.cutscene");
        File.WriteAllText(_path, new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Talk",
            ["type"] = "CutsceneAsset",
            ["version"] = 2,
            ["schema_version"] = 2,
            ["root_action"] = new JObject { ["type"] = "Sequence", ["actions"] = new JArray() },
        }.ToString());
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(_path, out CutsceneEditSession? session));

        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        _document = new CutsceneAssetInspectorPanel(harness.Window);
        _document.SetHistoryContextId(ContextId);
        _document.LoadAsset(session!, _path);
        _details = new CutsceneDetailsPanel(harness.Window);
        harness.Window.SetContent(_details.CreateContent());
        _details.SetEditorPanel(_document);
        EditorHistoryService.Current.SetActiveContext(Context);
    }

    public void Dispose()
    {
        _document.Dispose();
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EditorDirtyStateService.Current.Remove(Context);
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();
        Directory.Delete(_projectDirectory, recursive: true);
    }

    [Fact]
    public void AddedThenFilled_IsOneEntryPerStep_UndoneAndRedone()
    {
        ShowDialogueCutsceneActionData show = Add();
        Assert.Equal(2, ErrorCount);

        Set(show, "box", "left");
        Set(show, "text", "Hello");
        Assert.Equal(0, ErrorCount);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(show.Text);
        Assert.Equal(1, ErrorCount);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal("Hello", show.Text);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Empty(((SequenceCutsceneActionData)_document.Session!.Asset.RootAction!).Actions);
    }

    [Fact]
    public void ADirectText_BecomesALineOfAnAsset_ChosenInItsList()
    {
        ShowDialogueCutsceneActionData show = Add();
        Set(show, "box", "left");
        Set(show, "text", "Hello");
        Assert.IsNotType<CutsceneChoiceValueEditor>(RowOf("line").Editor);

        Set(show, "text", string.Empty);
        Pick("dialogue", "bridge");
        Assert.Equal(["(none)", "line:hurry  Hurry up, we have so little time left be...", "line:wait  Wait for me"], Labels("line"));
        Pick("line", "line:wait  Wait for me");

        Assert.Equal(("bridge", "line:wait"), (show.Dialogue, show.Line));
        Assert.Equal(0, ErrorCount);
        Assert.True(_document.TrySaveLoadedAsset(out string? error), error);
        Assert.Equal(
            """{"type":"ShowDialogue","box":"left","dialogue":"bridge","line":"line:wait"}""",
            JObject.Parse(File.ReadAllText(_path))["root_action"]!["actions"]![0]!.ToString(Newtonsoft.Json.Formatting.None));
    }

    [Fact]
    public void AnotherAsset_GivesItsOwnLines_AndTheOldLineIsKeptMarkedMissing()
    {
        ShowDialogueCutsceneActionData show = Add();
        Set(show, "box", "left");
        Pick("dialogue", "bridge");
        Pick("line", "line:wait  Wait for me");

        Pick("dialogue", "tunnel");

        Assert.Equal(["(none)", "line:dark  Dark"], Labels("line").Take(2));
        Assert.Equal("line:wait (missing)", ((CutsceneChoiceValueEditor)RowOf("line").Editor).Combo.SelectedItem.Label);
        Assert.Equal("line:wait", show.Line);
        Assert.Contains(_document.ReadOnlyDocument!.ValidationMessages, message => message.Message == "ShowDialogue: dialogue 'tunnel' has no line 'line:wait'.");
    }

    [Fact]
    public void TheTimelineOfTheDocument_KnowsTheLinesOfTheAssets()
    {
        ShowDialogueCutsceneActionData show = Add();
        Pick("dialogue", "tunnel");
        Pick("line", "line:dark  Dark");
        Set(show, "characters_per_second", 8f);

        CutsceneTimelineItem bar = _document.BuildTimelineLayout(_document.Session!.Asset.RootAction).Items.Single();

        Assert.Equal((1.5d, false), (bar.DurationSeconds, bar.IsEstimated));
    }

    private int ErrorCount => _document.ReadOnlyDocument!.ValidationMessages.Count(message => message.Severity == CutsceneValidationSeverity.Error);

    private ShowDialogueCutsceneActionData Add()
    {
        _document.SelectAction(_document.Session!.Asset.RootAction);
        Assert.Null(_document.AddAction(CutsceneActionTypes.ShowDialogue));
        return Assert.IsType<ShowDialogueCutsceneActionData>(_document.SelectedAction);
    }

    private void Set(CutsceneActionData action, string key, object value)
        => Assert.Null(_document.SetProperty(action, CutsceneActionPropertyEditor.FindProperty(action, key)!, value));

    private InspectorRow RowOf(string key)
    {
        Assert.True(_details.Inspector!.Tree.TryFind("properties/" + key, out InspectorNode node), $"No property '{key}'.");
        Assert.True(_details.Inspector.TryGetRow(node, out InspectorRow row), $"The row of '{key}' is not built.");
        return row;
    }

    private List<string> Labels(string key) => ((CutsceneChoiceValueEditor)RowOf(key).Editor).ShownChoices.Select(choice => choice.Label).ToList();

    private void Pick(string key, string label)
    {
        var editor = Assert.IsType<CutsceneChoiceValueEditor>(RowOf(key).Editor);
        editor.Combo.SelectedItem = editor.ShownChoices.Single(choice => choice.Label == label);
    }

    private void AddDialogue(string name, params (string Id, string Text)[] lines)
    {
        DialogueAsset asset = DialogueAsset.FromCompiledProgram(name, "Start", [], lines.ToDictionary(line => line.Id, line => line.Text));
        var node = new JObject();
        DialogueAssetJsonWriter.Save(asset, node);
        File.WriteAllText(Path.Combine(_projectDirectory, name + ".dialogue"), node.ToString());
        AssetCatalog.AddInternal(new AssetInfo(Guid.NewGuid()) { Name = name, FileName = name + ".dialogue" });
    }
}
