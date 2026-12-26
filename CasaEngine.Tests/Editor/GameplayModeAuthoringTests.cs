using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Tests.Editor.Inspector;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>A gameplay mode class that the creation and the class row find in the registered test assembly.</summary>
public sealed class AuthoringTestGameplayMode : GameplayMode
{
}

/// <summary>Creating a <c>.gameplayMode</c> asset and choosing its class from the world inspector (8.2).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameplayModeAuthoringTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "gameplay-mode-authoring-tests");
    private static readonly string ModeClass = typeof(AuthoringTestGameplayMode).FullName!;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;

    public GameplayModeAuthoringTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
        EditorAssetCatalogService.Clear();
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    private (string FullPath, Guid Id) Create()
    {
        Assert.True(GameEditor.TryCreateGameplayModeAssetInFolder(_directory, out string fullPath, out string relativePath, out _));
        return (fullPath, AssetCatalog.GetByFileName(relativePath).Id);
    }

    private static GameplayModeAsset Read(string fullPath)
    {
        var mode = new GameplayModeAsset();
        mode.Load(JObject.Parse(File.ReadAllText(fullPath)));
        return mode;
    }

    [Fact]
    public void ACreatedMode_LoadsBackWithItsIdAndNameAndNoClass()
    {
        var (fullPath, id) = Create();

        var mode = Read(fullPath);
        Assert.Equal(id, mode.Id);
        Assert.Equal("NewGameplayMode", mode.Name);
        Assert.Equal(string.Empty, mode.ModeClassName);
    }

    [Fact]
    public void ANameTheCatalogAlreadyHas_InAnyFolder_IsNotTakenAgain()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "Other"));
        Assert.True(GameEditor.TryCreateGameplayModeAssetInFolder(Path.Combine(_directory, "Other"), out _, out _, out _));

        var (fullPath, _) = Create();

        Assert.Equal("NewGameplayMode_2", Path.GetFileNameWithoutExtension(fullPath));
    }

    [Fact]
    public void UndoOfACreation_TakesTheFileAndTheEntryBack_AndRedoGivesThemAgain()
    {
        var (fullPath, id) = Create();
        var service = new FileOperationService();
        service.SetRoot(FileSystemScanner.ScanDirectory(_directory));
        var operation = service.CreateAssetOperation(fullPath, id);

        Assert.True(operation.Undo(service));
        Assert.False(File.Exists(fullPath));
        Assert.Null(AssetCatalog.Get(id));

        Assert.True(operation.Redo(service));
        Assert.True(File.Exists(fullPath));
        Assert.NotNull(AssetCatalog.Get(id));
    }

    // ---- the class row of the world inspector ----

    private World NewWorld(Guid modeId)
    {
        var manager = new AssetContentManager
        {
            RuntimeContext = new CasaEngine.Framework.Application.EngineRuntimeContext(null, _directory, AssetCatalog.Get),
        };
        manager.RegisterAssetLoader(typeof(GameplayModeAsset), new AssetLoader<GameplayModeAsset>());

        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), manager);
        var world = new World { GameplayModeAssetId = modeId };
        SetBackingField(world, nameof(World.Game), game);
        return world;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
        => instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

    private static EntityDetailsPanel OpenPanel(World world, PendingGameModeEdits edits)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = Context, GameModeEdits = edits };
        panel.CreateContent();
        panel.SetSelectedWorld(world);
        return panel;
    }

    private static ScriptValueEditor ClassRow(EntityDetailsPanel panel)
        => InspectorAdoptionAssert.BindEditor<ScriptValueEditor>(panel.ComponentInspector, "modes/modeClass");

    private static void Undo()
    {
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void PickingAClass_IsUndoable_AndTheProjectSaveWritesIt()
    {
        var (fullPath, id) = Create();
        var edits = new PendingGameModeEdits();
        var panel = OpenPanel(NewWorld(id), edits);
        Assert.Contains(ModeClass, EntityDetailsPanel.GetScriptChoices(typeof(GameplayMode), string.Empty));

        ClassRow(panel).Combo.SelectedItem = ModeClass;

        Assert.Equal(ModeClass, ClassRow(panel).Combo.SelectedItem);
        Assert.Equal(string.Empty, Read(fullPath).ModeClassName);
        Undo();
        Assert.Null(ClassRow(panel).Combo.SelectedItem);
        ClassRow(panel).Combo.SelectedItem = ModeClass;

        Assert.True(edits.TrySaveAll(out string error), error);
        Assert.Equal(ModeClass, Read(fullPath).ModeClassName);
        Assert.Equal(0, edits.Count);
        Assert.Equal(ModeClass, ClassRow(panel).Combo.SelectedItem);
    }

    [Fact]
    public void UndoOfTheCreation_WithAnUnsavedClass_LetsTheSaveThrough_AndRedoBringsTheClassBack()
    {
        var (fullPath, id) = Create();
        var service = new FileOperationService();
        service.SetRoot(FileSystemScanner.ScanDirectory(_directory));
        var creation = service.CreateAssetOperation(fullPath, id);
        var edits = new PendingGameModeEdits();
        ClassRow(OpenPanel(NewWorld(id), edits)).Combo.SelectedItem = ModeClass;

        Assert.True(creation.Undo(service));
        Assert.True(edits.TrySaveAll(out string error), error);
        Assert.False(File.Exists(fullPath));

        Assert.True(creation.Redo(service));
        Assert.True(edits.TrySaveAll(out error), error);
        Assert.Equal(ModeClass, Read(fullPath).ModeClassName);
        Assert.Equal(0, edits.Count);
    }

    [Fact]
    public void AbandoningTheChanges_PutsTheClassBack()
    {
        var (_, id) = Create();
        var edits = new PendingGameModeEdits();
        var world = NewWorld(id);
        var panel = OpenPanel(world, edits);
        ClassRow(panel).Combo.SelectedItem = ModeClass;
        var mode = PendingGameModeEdits.ReadGameplayMode(world.Game.AssetContentManager, id);

        edits.DiscardAll();

        Assert.Equal(string.Empty, mode.ModeClassName);
    }

    [Fact]
    public void AClassThatNoLongerExists_IsKeptAndFlagged()
    {
        var (fullPath, id) = Create();
        var document = JObject.Parse(File.ReadAllText(fullPath));
        document["mode_class_name"] = "Gone.GameplayMode";
        File.WriteAllText(fullPath, document.ToString());
        var edits = new PendingGameModeEdits();

        var row = ClassRow(OpenPanel(NewWorld(id), edits));

        Assert.Equal("Gone.GameplayMode", row.Combo.SelectedItem);
        Assert.NotNull(row.WarningElement);
        Assert.Equal(0, edits.Count);
        Assert.Equal("Gone.GameplayMode", Read(fullPath).ModeClassName);
    }
}
