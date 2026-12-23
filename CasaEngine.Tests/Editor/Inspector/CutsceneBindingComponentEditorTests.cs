using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The play parameters of a Cutscene Binding in the Inspector (ADR-0313): a parameter the binding does not give yet can be set
/// to 0, and undoing its first value removes it. The editor history is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneBindingComponentEditorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "cutscene-binding-editor-tests");

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-binding-" + Guid.NewGuid().ToString("N"));

    public CutsceneBindingComponentEditorTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    /// <summary>A cutscene "Intro" (or <paramref name="name"/>) in the catalog, declaring the role "hero".</summary>
    private Guid AddCutscene(string name = "Intro")
    {
        var id = Guid.NewGuid();
        var document = new JObject
        {
            ["id"] = id.ToString(),
            ["name"] = name,
            ["type"] = "CutsceneAsset",
            ["version"] = 1,
            ["schema_version"] = 1,
            ["roles"] = new JArray("hero"),
            ["root_action"] = new JObject { ["type"] = "Sequence", ["actions"] = new JArray() },
        };
        File.WriteAllText(Path.Combine(_projectDirectory, name + ".cutscene"), document.ToString());
        AssetCatalog.AddInternal(new AssetInfo(id) { Name = name, FileName = name + ".cutscene", AssetType = "cutscene" });
        return id;
    }

    private static IInspectorProperty<CutsceneChoice> ChoiceProperty(InspectorTree tree, string id)
    {
        Assert.True(tree.TryFind(id, out InspectorNode node), id);
        Assert.Equal(CutsceneChoiceValueEditor.EditorKey, node.Property.EditorKey);
        return Assert.IsAssignableFrom<IInspectorProperty<CutsceneChoice>>(node.Property);
    }

    [Fact]
    public void TheCutscene_IsAPropertyOfTheInspector_WrittenAndUndone()
    {
        Guid intro = AddCutscene();
        var binding = new CutsceneBindingComponent { CutsceneAssetId = intro };
        var cutscene = ChoiceProperty(Editor(binding).BuildTree(), "Cutscene Binding/Cutscene");

        Assert.Equal("Intro", cutscene.GetValue().Label);
        var choices = ((ICutsceneChoiceSource)cutscene).Choices;
        Assert.Equal(new[] { "(none)", "Intro" }, choices.Select(choice => choice.Label));

        Assert.True(cutscene.TrySetValue(choices[0]));
        Assert.Equal(Guid.Empty, binding.CutsceneAssetId);
        Stack.Undo();
        Assert.Equal(intro, binding.CutsceneAssetId);
    }

    [Fact]
    public void ARoleOnAMissingEntity_IsShownMarkedAndKept_AndNoneRemovesIt()
    {
        var binding = new CutsceneBindingComponent { CutsceneAssetId = AddCutscene() };
        binding.SetRole("hero", "Ghost");
        var hero = ChoiceProperty(Editor(binding).BuildTree(), "Roles/role:hero");

        CutsceneChoice missing = hero.GetValue();
        Assert.Equal("Ghost (missing)", missing.Label);
        Assert.Same(missing.Label, hero.GetValue().Label);

        // Picking the missing entry again writes nothing.
        Assert.True(hero.TrySetValue(missing));
        Assert.False(Stack.CanUndo);
        Assert.Equal("Ghost", binding.Roles["hero"]);

        Assert.True(hero.TrySetValue(((ICutsceneChoiceSource)hero).Choices[0]));
        Assert.False(binding.Roles.ContainsKey("hero"));
        Assert.Equal("(none)", hero.GetValue().Label);
        Stack.Undo();
        Assert.Equal("Ghost", binding.Roles["hero"]);
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    private static CutsceneBindingComponentEditor Editor(CutsceneBindingComponent binding)
        => new(null, binding) { HistoryContext = Context };

    [Fact]
    public void AnUnsetParameter_CanBeSetToZero_AndUndoingItRemovesIt()
    {
        var binding = new CutsceneBindingComponent();
        var reach = Editor(binding).CreateParameterProperty("reach");

        Assert.True(reach.TrySetValue(0f));
        Assert.Equal(0f, binding.Parameters["reach"]);
        Assert.True(Stack.CanUndo);

        Stack.Undo();
        Assert.False(binding.Parameters.ContainsKey("reach"));

        Stack.Redo();
        Assert.Equal(0f, binding.Parameters["reach"]);
    }

    [Fact]
    public void ASetParameter_TakesANewValue_AndTheSameValueAddsNoEntry()
    {
        var binding = new CutsceneBindingComponent();
        binding.SetParameter("reach", 0.5f);
        var reach = Editor(binding).CreateParameterProperty("reach");

        Assert.True(reach.TrySetValue(0.5f));
        Assert.False(Stack.CanUndo);

        Assert.True(reach.TrySetValue(2f));
        Stack.Undo();
        Assert.Equal(0.5f, binding.Parameters["reach"]);
    }

    [Fact]
    public void ANonFiniteValue_OrASuspendedHistory_WritesNothing()
    {
        var binding = new CutsceneBindingComponent();
        var reach = Editor(binding).CreateParameterProperty("reach");

        Assert.False(reach.TrySetValue(float.NaN));
        EditorHistoryService.Current.IsSuspended = true;
        Assert.False(reach.TrySetValue(1f));
        Assert.Empty(binding.Parameters);
    }

    [Fact]
    public void AddCompanion_TakesTheFirstOtherCutsceneOfTheCatalog_AsOneUndoableEntry()
    {
        Guid intro = AddCutscene();
        Guid actors = AddCutscene("Actors");
        Guid camera = AddCutscene("Camera");
        var binding = new CutsceneBindingComponent { CutsceneAssetId = intro };
        var editor = Editor(binding);

        Assert.True(editor.AddCompanionEntry());
        Assert.True(editor.AddCompanionEntry());

        Assert.Equal(new[] { actors, camera }, binding.Companions.Select(companion => companion.CutsceneAssetId));
        Assert.All(binding.Companions, companion => Assert.Equal(0f, companion.StartSeconds));
        Assert.False(editor.AddCompanionEntry());

        Stack.Undo();
        Assert.Equal(new[] { actors }, binding.Companions.Select(companion => companion.CutsceneAssetId));
        Stack.Redo();
        Assert.Equal(2, binding.Companions.Count);
    }

    [Fact]
    public void TheCutsceneOfACompanion_IsChosenInTheCatalog_AndRefusesTheBoundOneOrAnotherCompanion()
    {
        Guid intro = AddCutscene();
        Guid actors = AddCutscene("Actors");
        Guid camera = AddCutscene("Camera");
        Guid extra = AddCutscene("Extra");
        var binding = new CutsceneBindingComponent { CutsceneAssetId = intro };
        binding.AddCompanion(actors);
        binding.AddCompanion(camera, 1.5f);
        var property = Editor(binding).CreateCompanionCutsceneProperty(0);
        var choices = ((ICutsceneChoiceSource)property).Choices;

        Assert.Equal(new[] { "Actors", "Camera", "Extra", "Intro" }, choices.Select(choice => choice.Label));
        Assert.Equal("Actors", property.GetValue().Label);
        Assert.False(property.TrySetValue(choices.Single(choice => choice.Label == "Intro")));
        Assert.False(property.TrySetValue(choices.Single(choice => choice.Label == "Camera")));
        Assert.False(Stack.CanUndo);

        Assert.True(property.TrySetValue(choices.Single(choice => choice.Label == "Extra")));
        Assert.Equal(new[] { new CutscenePreviewCompanion(extra, 0f), new CutscenePreviewCompanion(camera, 1.5f) }, binding.Companions);
        Stack.Undo();
        Assert.Equal(actors, binding.Companions[0].CutsceneAssetId);
    }

    [Fact]
    public void TheStartOfACompanion_IsWrittenAndUndone_AndANonFiniteValueOrTheSameValueWritesNothing()
    {
        Guid intro = AddCutscene();
        var binding = new CutsceneBindingComponent { CutsceneAssetId = intro };
        binding.AddCompanion(AddCutscene("Actors"));
        var start = Editor(binding).CreateCompanionStartProperty(0);

        Assert.True(start.TrySetValue(0f));
        Assert.False(Stack.CanUndo);
        Assert.False(start.TrySetValue(float.NaN));

        Assert.True(start.TrySetValue(-0.5f));
        Assert.Equal(-0.5f, binding.Companions[0].StartSeconds);
        Stack.Undo();
        Assert.Equal(0f, binding.Companions[0].StartSeconds);
    }

    [Fact]
    public void RemoveAndMove_AreOneUndoableEntryEach()
    {
        Guid intro = AddCutscene();
        Guid actors = AddCutscene("Actors");
        Guid camera = AddCutscene("Camera");
        Guid extra = AddCutscene("Extra");
        var binding = new CutsceneBindingComponent { CutsceneAssetId = intro };
        binding.AddCompanion(actors);
        binding.AddCompanion(camera, 1f);
        binding.AddCompanion(extra, 2f);
        var editor = Editor(binding);

        Assert.True(editor.MoveCompanionEntry(2, 0));
        Assert.Equal(new[] { extra, actors, camera }, binding.Companions.Select(companion => companion.CutsceneAssetId));
        Assert.False(editor.MoveCompanionEntry(0, 3));
        Assert.False(editor.MoveCompanionEntry(-1, 0));
        Assert.False(editor.MoveCompanionEntry(1, 1));

        Assert.True(editor.RemoveCompanionEntry(1));
        Assert.Equal(new[] { extra, camera }, binding.Companions.Select(companion => companion.CutsceneAssetId));
        Assert.False(editor.RemoveCompanionEntry(2));

        Stack.Undo();
        Assert.Equal(new[] { extra, actors, camera }, binding.Companions.Select(companion => companion.CutsceneAssetId));
        Stack.Undo();
        Assert.Equal(new[] { new CutscenePreviewCompanion(actors, 0f), new CutscenePreviewCompanion(camera, 1f), new CutscenePreviewCompanion(extra, 2f) }, binding.Companions);
    }

    [Fact]
    public void ASuspendedHistory_RefusesEveryCompanionGesture()
    {
        Guid intro = AddCutscene();
        Guid actors = AddCutscene("Actors");
        AddCutscene("Camera");
        var binding = new CutsceneBindingComponent { CutsceneAssetId = intro };
        binding.AddCompanion(actors);
        binding.AddCompanion(AddCutscene("Extra"));
        var editor = Editor(binding);
        var cutscene = editor.CreateCompanionCutsceneProperty(0);
        var start = editor.CreateCompanionStartProperty(0);

        EditorHistoryService.Current.IsSuspended = true;

        Assert.False(editor.AddCompanionEntry());
        Assert.False(editor.RemoveCompanionEntry(0));
        Assert.False(editor.MoveCompanionEntry(0, 1));
        Assert.False(start.TrySetValue(1f));
        Assert.False(cutscene.TrySetValue(((ICutsceneChoiceSource)cutscene).Choices.Single(choice => choice.Label == "Camera")));
        Assert.Equal(2, binding.Companions.Count);
        Assert.Equal(actors, binding.Companions[0].CutsceneAssetId);
        Assert.Equal(0f, binding.Companions[0].StartSeconds);
    }

    [Fact]
    public void TheInspectorTree_ListsEachCompanion_WithItsCutsceneAndItsStart()
    {
        Guid intro = AddCutscene();
        var binding = new CutsceneBindingComponent { CutsceneAssetId = intro };
        binding.AddCompanion(AddCutscene("Actors"), 0.25f);
        InspectorTree tree = Editor(binding).BuildTree();

        Assert.Equal("Actors", ChoiceProperty(tree, "Companions/companion0/cutscene").GetValue().Label);
        Assert.True(tree.TryFind("Companions/companion0/start", out InspectorNode start));
        Assert.Equal(0.25f, Assert.IsAssignableFrom<IInspectorProperty<float>>(start.Property).GetValue());
    }
}
