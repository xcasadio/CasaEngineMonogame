using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Editor.Inspector;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The reference fields of the Inspector view of a cutscene document (ADR-0136): an entity of the preview world or an asset of
/// the catalogue chosen in a list, the value written in the form the runtime reads, and the stored value kept and marked
/// "(missing)" when it is not in the list.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneReferenceRowsTests : IDisposable
{
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "references";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);
    private static readonly Guid ThemeId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly List<CutsceneAssetInspectorPanel> _panels = [];

    public CutsceneReferenceRowsTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-references-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectDirectory);

        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(ThemeId) { Name = "theme", FileName = "Sounds/theme.sound", AssetType = "sound" });
        AssetCatalog.AddInternal(new AssetInfo(Guid.NewGuid()) { Name = "alarm", FileName = "Sounds/alarm.sound", AssetType = "sound" });
        AssetCatalog.AddInternal(new AssetInfo(Guid.NewGuid()) { Name = "orb-left", FileName = "Sprites/orb-left.sprite", AssetType = "sprite" });
        AssetCatalog.AddInternal(new AssetInfo(Guid.NewGuid()) { Name = "Cave", FileName = "Worlds/cave.world", AssetType = "world" });
        AssetCatalog.AddInternal(new AssetInfo(Guid.NewGuid()) { Name = "Title", FileName = "Screens/title.uiscreen", AssetType = "uiscreen" });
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

    private sealed class Rig
    {
        public required CutsceneAssetInspectorPanel Document { get; init; }

        public required CutsceneDetailsPanel Details { get; init; }

        public required CutsceneEditSession Session { get; init; }

        public SequenceCutsceneActionData Root => (SequenceCutsceneActionData)Session.Asset.RootAction!;

        public T Add<T>(string type) where T : CutsceneActionData
        {
            Assert.Null(Document.AddAction(type));
            return (T)Document.SelectedAction!;
        }

        public required ContentBrowserViewTestHarness Harness { get; init; }

        private InspectorRow RowOf(string key)
        {
            Assert.True(Details.Inspector!.Tree.TryFind("properties/" + key, out InspectorNode node), $"No property '{key}'.");
            Assert.True(Details.Inspector.TryGetRow(node, out InspectorRow row), $"The row of '{key}' is not built.");
            return row;
        }

        public IInspectorProperty<CutsceneChoice> ChoiceProperty(string key)
            => InspectorAdoptionAssert.Property<CutsceneChoice>(Details.Inspector!, "properties/" + key);

        public CutsceneChoiceValueEditor Choice(string key)
            => Assert.IsType<CutsceneChoiceValueEditor>(RowOf(key).Editor);

        public IInspectorValueEditor EditorOf(string key) => RowOf(key).Editor!;

        /// <summary>An editor over the list of entity names for the property, as the details panel builds it when the preview world has entities.</summary>
        public CutsceneChoiceValueEditor EntityChoice(CutsceneActionData action, params string[] names)
        {
            var property = Details.CreateEntityChoiceProperty(action, names);
            var editor = new CutsceneChoiceValueEditor(Harness.Window);
            editor.Bind(property);
            editor.Refresh(true);
            return editor;
        }
    }

    private Rig Open()
    {
        var document = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "References",
            ["type"] = "CutsceneAsset",
            ["version"] = 2,
            ["schema_version"] = 2,
            ["root_action"] = new JObject { ["type"] = "Sequence", ["actions"] = new JArray() },
        };
        string fullPath = Path.Combine(_projectDirectory, "References.cutscene");
        File.WriteAllText(fullPath, document.ToString());

        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(fullPath, out var session));
        Assert.NotNull(session);

        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        var panel = new CutsceneAssetInspectorPanel(harness.Window);
        _panels.Add(panel);
        panel.SetHistoryContextId(ContextId);
        panel.LoadAsset(session, fullPath);

        var details = new CutsceneDetailsPanel(harness.Window);
        harness.Window.SetContent(details.CreateContent());
        details.SetEditorPanel(panel);
        return new Rig { Document = panel, Details = details, Session = session, Harness = harness };
    }

    private static List<string> Labels(CutsceneChoiceValueEditor editor) => editor.ShownChoices.Select(choice => choice.Label).ToList();

    private static void Pick(CutsceneChoiceValueEditor editor, string label)
        => editor.Combo.SelectedItem = editor.ShownChoices.Single(choice => choice.Label == label);

    [Fact]
    public void ASoundIsChosenInAListAndWrittenAsItsGuid()
    {
        var rig = Open();
        var action = rig.Add<PlayMusicCutsceneActionData>(CutsceneActionTypes.PlayMusic);

        var row = rig.Choice("sound_asset_id");
        Assert.Equal(["(none)", "alarm", "theme"], Labels(row));
        Assert.Equal("(none)", row.Combo.SelectedItem.Label);

        Pick(row, "theme");

        Assert.Equal(ThemeId, action.SoundAssetId);
        Assert.Equal("theme", row.Combo.SelectedItem.Label);
        Assert.True(rig.Document.IsDirty);
    }

    [Fact]
    public void AWorldIsWrittenAsItsFileName_AndASpriteAsItsCatalogueName()
    {
        var rig = Open();
        var world = rig.Add<ChangeWorldCutsceneActionData>(CutsceneActionTypes.ChangeWorld);
        Pick(rig.Choice("target"), "Cave");
        Assert.Equal("Worlds/cave.world", world.Target);

        var sprite = rig.Add<ShowSpriteCutsceneActionData>(CutsceneActionTypes.ShowSprite);
        Pick(rig.Choice("sprite"), "orb-left");
        Assert.Equal("orb-left", sprite.Sprite);
    }

    [Fact]
    public void AScreenStoredAsAGuid_IsShownAsItsCatalogueEntry()
    {
        var rig = Open();
        var screenId = AssetCatalog.AssetInfos.Single(info => info.AssetType == "uiscreen").Id;
        var action = rig.Add<OpenScreenCutsceneActionData>(CutsceneActionTypes.OpenScreen);
        action.Target = screenId.ToString();
        rig.Document.SelectAction(null);
        rig.Document.SelectAction(action);

        Assert.Equal("Title", rig.Choice("target").Combo.SelectedItem.Label);
        Assert.DoesNotContain(Labels(rig.Choice("target")), label => label.EndsWith("(missing)", StringComparison.Ordinal));
    }

    [Fact]
    public void TheParametersOfTheScreen_AreChosenInLists_AndUndone()
    {
        WriteTitleScreen();
        var rig = Open();
        var action = rig.Add<OpenScreenCutsceneActionData>(CutsceneActionTypes.OpenScreen);
        Assert.False(HasRow(rig, "parameters.arrival"));

        Pick(rig.Choice("target"), "Title");
        rig.Harness.AdvanceFrame(16);
        Assert.Equal(["(default: back)", "back", "first"], Labels(rig.Choice("parameters.arrival")));
        Assert.Equal("(default: back)", rig.Choice("parameters.arrival").Combo.SelectedItem.Label);
        Assert.False(HasRow(rig, "parameters"));

        Pick(rig.Choice("parameters.arrival"), "first");
        Pick(rig.Choice("parameters.side"), "left");
        Assert.Equal("arrival=first side=left", Given(action));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal("arrival=first", Given(action));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal("", Given(action));
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal("arrival=first", Given(action));

        // The default is the absence of the value.
        Pick(rig.Choice("parameters.arrival"), "(default: back)");
        Assert.Equal("", Given(action));
    }

    [Fact]
    public void WhatTheScreenDoesNotTake_IsKeptAndShown()
    {
        WriteTitleScreen();
        var rig = Open();
        var action = rig.Add<OpenScreenCutsceneActionData>(CutsceneActionTypes.OpenScreen);
        action.Target = "Title";
        action.Parameters.Add("arrival", "later");
        action.Parameters.Add("gone", "one");
        rig.Document.SelectAction(null);
        rig.Document.SelectAction(action);

        Assert.Equal("later (missing)", rig.Choice("parameters.arrival").Combo.SelectedItem.Label);
        Assert.Equal("arrival=later, gone=one", InspectorAdoptionAssert.TextBoxOf(rig.EditorOf("parameters")).Text);
        Assert.Equal("arrival=later gone=one", Given(action));
    }

    [Fact]
    public void AScreenThatCannotBeRead_LeavesATextField()
    {
        var rig = Open();
        var action = rig.Add<OpenScreenCutsceneActionData>(CutsceneActionTypes.OpenScreen);
        action.Target = "Title";
        rig.Document.SelectAction(null);
        rig.Document.SelectAction(action);

        Assert.True(HasRow(rig, "parameters"));
        Assert.False(HasRow(rig, "parameters.arrival"));
    }

    [Theory]
    [InlineData("""{ "name": "Title", "parameters": [] }""")]
    [InlineData("""{ "id": "not a guid", "name": "Title" }""")]
    [InlineData("""{ "id": "0b6d7c3e-54c5-4c52-9d0e-6a3f4f9a1b20" }""")]
    [InlineData("""{ "id": "0b6d7c3e-54c5-4c52-9d0e-6a3f4f9a1b20", "name": {} }""")]
    [InlineData("{")]
    public void AMalformedScreenFile_LeavesATextField(string content)
    {
        WriteTitleScreen();
        File.WriteAllText(Path.Combine(_projectDirectory, "Screens", "title.uiscreen"), content);
        var rig = Open();
        var action = rig.Add<OpenScreenCutsceneActionData>(CutsceneActionTypes.OpenScreen);
        action.Target = "Title";
        rig.Document.SelectAction(null);
        rig.Document.SelectAction(action);

        Assert.Null(CutsceneScreenParameters.ReadDeclared("Title"));
        Assert.True(HasRow(rig, "parameters"));
        Assert.False(HasRow(rig, "parameters.arrival"));
    }

    private void WriteTitleScreen()
    {
        Directory.CreateDirectory(Path.Combine(_projectDirectory, "Screens"));
        File.WriteAllText(Path.Combine(_projectDirectory, "Screens", "title.uiscreen"), """
            { "id": "0b6d7c3e-54c5-4c52-9d0e-6a3f4f9a1b20", "name": "Title", "source_xaml_file": "title.xaml",
              "parameters": [ { "name": "arrival", "default": "back", "options": [ { "value": "back" }, { "value": "first" } ] },
                              { "name": "side", "default": "right", "options": [ { "value": "left" }, { "value": "right" } ] } ] }
            """);
    }

    private static bool HasRow(Rig rig, string key) => rig.Details.Inspector!.Tree.TryFind("properties/" + key, out _);

    private static string Given(OpenScreenCutsceneActionData action) => string.Join(" ", action.Parameters.Select(pair => $"{pair.Key}={pair.Value}"));

    [Fact]
    public void AValueOfTheCatalogueThatIsNotInTheList_IsKeptAndMarkedMissing()
    {
        var rig = Open();
        var action = rig.Add<ShowSpriteCutsceneActionData>(CutsceneActionTypes.ShowSprite);
        action.Sprite = "deleted-sprite";
        rig.Document.SelectAction(null);
        rig.Document.SelectAction(action);

        var row = rig.Choice("sprite");

        Assert.Equal("deleted-sprite (missing)", row.Combo.SelectedItem.Label);
        Assert.Equal("deleted-sprite", action.Sprite);

        // Choosing the missing entry again, or leaving the field alone, writes nothing.
        rig.Document.SelectAction(null);
        rig.Document.SelectAction(action);
        Assert.Equal("deleted-sprite", action.Sprite);
    }

    [Fact]
    public void ANoneChoice_ClearsAReference()
    {
        var rig = Open();
        var action = rig.Add<ShowSpriteCutsceneActionData>(CutsceneActionTypes.ShowSprite);
        action.Sprite = "orb-left";
        rig.Document.SelectAction(null);
        rig.Document.SelectAction(action);

        Pick(rig.Choice("sprite"), "(none)");

        Assert.Equal(string.Empty, action.Sprite);
    }

    [Fact]
    public void WithoutAnAssetOfTheType_TheReferenceStaysATextField()
    {
        AssetCatalog.ClearInternal();
        var rig = Open();

        rig.Add<ShowSpriteCutsceneActionData>(CutsceneActionTypes.ShowSprite);

        InspectorAdoptionAssert.TextBoxOf(rig.EditorOf("sprite"));
    }

    [Fact]
    public void AnEntityIsChosenInTheListOfTheNamesOfTheWorld_AndAMissingNameIsKept()
    {
        var rig = Open();
        var action = rig.Add<MoveSpriteCutsceneActionData>(CutsceneActionTypes.MoveSprite);
        action.EntityName = "ghost";

        var row = rig.EntityChoice(action, "orb-left", "orb-right");

        Assert.Equal(["(none)", "orb-left", "orb-right", "ghost (missing)"], Labels(row));
        Assert.Equal("ghost (missing)", row.Combo.SelectedItem.Label);

        Pick(row, "orb-right");

        Assert.Equal("orb-right", action.EntityName);
        Assert.Equal("orb-right", row.Combo.SelectedItem.Label);
    }

    [Fact]
    public void AnEntityListStaysATextFieldWithoutAPreviewWorld()
    {
        var rig = Open();

        rig.Add<MoveSpriteCutsceneActionData>(CutsceneActionTypes.MoveSprite);

        Assert.Empty(rig.Document.GetPreviewEntityNames());
        InspectorAdoptionAssert.TextBoxOf(rig.EditorOf("entity"));
    }
}
