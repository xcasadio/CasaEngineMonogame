using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls.ContextualPanels;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.Editor.PlayMode;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.World;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Docking.DockLayout;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor;

/// <summary>The plugins of the open project in the editor (ADR-0406, ADR-0407): their life, their panels and their menus.</summary>
public partial class GameEditor
{
    private readonly EditorExtensionRegistries _pluginRegistries = EditorExtensionRegistries.Current;
    private EditorPluginModuleLoader _pluginLoader;
    private EditorPluginHost _pluginHost;
    private EditorPluginReloadCoordinator _pluginReload;
    private SharedAssetReloadGuard _sharedAssetReloadGuard;
    private PluginPanelViews _pluginPanelViews;
    private const string WorldWaitingProblem = "The world could not be opened: repair the code, or repair or restore the world file.";

    private readonly ReloadedWorldKeeper _reloadedWorld = new();

    // Set until the frame that loads it.
    private string _firstWorldToOpen;

    // The world still shown when the last project was closed: never a world of the project opened since.
    private WeakReference<World> _worldLeftByProject;

    private bool ShowsWorldLeftByProject => _worldLeftByProject != null && _worldLeftByProject.TryGetTarget(out var world)
        && ReferenceEquals(world, _editorRuntime?.GameManager.CurrentWorld);

    /// <summary>True while the first world of the open project is still to come: saving would write another world over it.</summary>
    private bool IsProjectWorldNotLoaded => _firstWorldToOpen != null
        || (ShowsWorldLeftByProject && !string.IsNullOrWhiteSpace(GameSettings.ProjectSettings.FirstWorldLoaded));

    private void RememberWorldLeftByProject()
        => _worldLeftByProject = _editorRuntime?.GameManager.CurrentWorld is { } world ? new WeakReference<World>(world) : null;

    // The assets opened by a plugin, by id of their panel.
    private readonly Dictionary<string, PluginAssetDocumentPanel> _pluginDocuments = new(StringComparer.Ordinal);
    private PluginAssetDocumentPanel _activePluginDocument;
    private MGContentPresenter _pluginInspectorView;

    // The panels a plugin opens while it is activated, before the layout is there; null once they can be opened at once.
    private List<string> _pluginPanelsToOpen;

    private IEnumerable<(string Title, string FullPath)> PluginDocumentFiles()
        => _pluginDocuments.Values.Where(document => document.IsModified).Select(document => (document.Title, document.FilePath));

    private void InitializePluginSupport()
    {
        // A plugin that fails is reported and the project still opens, so that its author can repair it.
        GameSettings.PluginManager.FailurePolicy = PluginFailurePolicy.Continue;
        _pluginLoader = new EditorPluginModuleLoader(GameSettings.PluginManager);
        _pluginReload = new EditorPluginReloadCoordinator(GameSettings.PluginManager, _pluginLoader);
        _pluginReload.AddUnsavedCheck(FindUnsavedPluginDocuments);
        _sharedAssetReloadGuard = new SharedAssetReloadGuard(PendingSharedAssetEdits.Current, _pluginReload);
        _pluginHost = new EditorPluginHost(
            _pluginRegistries,
            () => new EditorSession(
                _editorSelection,
                () => EditorPlaySessionController.GetWorldsToClose(_playSessionController, _editorRuntime?.GameManager).EditWorld,
                () => _playModeService?.IsPlaySessionActive == true),
            new EditorHistoryAdapter(_editorHistory, new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport)),
            OpenPluginPanel);
    }

    private PluginPanelViews PluginPanelViews
        => _pluginPanelViews ??= new PluginPanelViews(
            _mainWindow,
            _pluginRegistries.Panels,
            panelId => CreateUnavailablePanelContent(panelId, "Its plugin is disabled, has failed, or no longer has this panel: see the log."));

    /// <summary>Before the layout and the world of the project are loaded, so that both find what the plugins add.</summary>
    private void StartEditorPlugins()
    {
        _pluginPanelsToOpen = new List<string>();
        _pluginHost.Activate(_pluginLoader.LoadEditorModules(), GetCurrentProjectDirectory());

        // The contents of the panels read the world when they are created: they wait for it.
        PluginPanelViews.Suspend();
        if (_editorRuntime != null)
        {
            _editorRuntime.GameManager.WorldLoaded -= OnWorldLoadedResumePluginPanels;
            _editorRuntime.GameManager.WorldLoaded += OnWorldLoadedResumePluginPanels;
        }
    }

    private void OnWorldLoadedResumePluginPanels(object sender, EventArgs e) => _pluginPanelViews?.Resume();

    /// <summary>Once the layout is there: opens what the plugins asked for, and gives the panels their current titles.</summary>
    private void ShowPluginPanels()
    {
        var panelsToOpen = _pluginPanelsToOpen;
        _pluginPanelsToOpen = null;
        foreach (var entry in _pluginRegistries.Panels.Entries)
        {
            UpdateDockPanelTitle(entry.PanelId, entry.Contribution.Title);
        }

        panelsToOpen?.ForEach(OpenPluginPanel);
    }

    /// <summary>Closes the documents of the plugins, whatever their state: the caller has asked before.</summary>
    private void StopEditorPlugins()
    {
        foreach (var panelId in _pluginDocuments.Keys.ToList())
        {
            CloseDocumentPanel(panelId);
        }

        _pluginHost.Deactivate();
        PluginPanelViews.Refresh();
    }

    /// <summary>
    /// The code of the project, plugins and gameplay scripts, is unloaded after this returns: nothing of the project may still be
    /// shown or held. A project without any has its world closed too: left in place, it could be saved into the next project.
    /// </summary>
    private void OnProjectClosedStopPlugins(object sender, EventArgs e)
    {
        _reloadedWorld.Forget();

        // What the left project could still undo or save goes now: a next project that fails to open would not empty it.
        _handleEditing.DiscardAssets();
        _pendingGameModeEdits.DiscardAll();
        _editorHistory.ClearAll();
        _contentBrowserPanel?.ForgetHistoryState();
        _editorDirtyState.ClearAll();

        if (GameSettings.PluginManager.Plugins.Count == 0 && EditorScriptAssemblyService.LoadedSourcePath == null)
        {
            CloseEditWorld();
            RememberWorldLeftByProject();
            return;
        }

        var world = _editorRuntime?.GameManager.CurrentWorld;
        CloseEditWorld();
        // Panels and renderers may hold that world until their next update, and the scripts are unloaded before it.
        EditorScriptAssemblyService.ReleaseWorldScript(world);
        StopEditorPlugins();
        RememberWorldLeftByProject();
    }

    /// <summary>Clears the edited world and shows an empty one, so that no view, tree or selection keeps an object of the old one.</summary>
    private void CloseEditWorld()
    {
        if (_editorRuntime?.GameManager.CurrentWorld != null)
        {
            ShowEmptyWorld();
        }
    }

    /// <summary>Shows an empty world in place of the current one, or of the one that could not be loaded.</summary>
    /// <returns>The empty world.</returns>
    private World ShowEmptyWorld()
    {
        _editorSelection.Clear();
        _editorContext.ClearSelection();
        var gameManager = _editorRuntime.GameManager;
        ClearWorld(gameManager.CurrentWorld);

        var empty = new World { Name = "Empty" };
        gameManager.SetWorldToLoad((string)null);
        gameManager.SetWorldToLoad(empty);
        gameManager.UpdateWorld(new GameTime());
        return empty;
    }

    private static void ClearWorld(World world)
    {
        try
        {
            world?.Clear();
        }
        catch (Exception exception)
        {
            // From the code of an entity that leaves: the world is replaced all the same.
            Logs.WriteError($"The world could not be closed cleanly: {exception}");
        }
    }

    /// <summary>Shows a loaded world again after another one failed to replace it: its history and its selection are still good.</summary>
    /// <returns>The same world.</returns>
    private World ShowWorldAgain(World world)
    {
        var gameManager = _editorRuntime.GameManager;
        if (!ReferenceEquals(gameManager.CurrentWorld, world))
        {
            ClearWorld(gameManager.CurrentWorld);
        }

        gameManager.RestoreWorld(world);
        return world;
    }

    /// <summary>Drops the undo entries and the selection, which hold entities of a world that is replaced, then clears that world.</summary>
    private void CloseReplacedWorld(World world)
    {
        _editorHistory.Clear(new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport));
        _editorSelection.Clear();
        _editorContext.ClearSelection();
        ClearWorld(world);
    }

    /// <summary>The editor exits, once its worlds are closed: the plugins are stopped, and their code goes with the process.</summary>
    private void StopPluginsForExit()
    {
        foreach (var document in _pluginDocuments.Values)
        {
            document.Dispose();
        }

        _pluginDocuments.Clear();
        _pluginHost.Deactivate();
        _pluginLoader.StopPlugins();
    }

    private void AddPluginPanelItems(MGContextMenu menu)
    {
        if (_pluginRegistries.Panels.Entries.Count > 0)
        {
            menu.AddSeparator();
        }

        foreach (var entry in _pluginRegistries.Panels.Entries)
        {
            var panelId = entry.PanelId;
            menu.AddButton(entry.Contribution.Title, _ => OpenPluginPanel(panelId));
        }
    }

    /// <summary>One submenu for each plugin that has commands, under its display name.</summary>
    private void AddPluginCommandItems(MGContextMenu menu)
    {
        if (_pluginRegistries.Menus.Entries.Count > 0)
        {
            menu.AddSeparator();
        }

        foreach (var commands in _pluginRegistries.Menus.Entries.GroupBy(entry => entry.PluginId))
        {
            var submenu = new MGContextMenu(menu);
            foreach (var entry in commands)
            {
                // The menu outlives the plugin until it opens again: it keeps the names, not the entry.
                var (pluginId, label) = (entry.PluginId, entry.Command.Label);
                submenu.AddButton(label, _ => ExecutePluginCommand(pluginId, label)).IsEnabled = EditorPluginHost.IsEnabled(entry);
            }

            menu.AddButton(commands.First().PluginDisplayName, null).Submenu = submenu;
        }
    }

    private void ExecutePluginCommand(string pluginId, string label)
    {
        if (_pluginRegistries.Menus.Entries.FirstOrDefault(entry => entry.PluginId == pluginId && entry.Command.Label == label) is { } entry)
        {
            EditorPluginHost.Execute(entry);
        }
    }

    private void OpenPluginPanel(string panelId)
    {
        if (_pluginPanelsToOpen != null)
        {
            _pluginPanelsToOpen.Add(panelId);
            return;
        }

        if (_dockHost?.LayoutModel == null)
        {
            return;
        }

        if (!IsPluginPanelOpen(panelId))
        {
            EnsureContextualToolPanelPresent(panelId);
        }

        ActivateDockPanel(panelId);
    }

    private void CloseDocumentPanel(string panelId)
    {
        var node = FindDocumentPanelNode(panelId);
        if (node == null || _dockHost?.ClosePanel(node) != true)
        {
            ReleaseDocumentPanel(panelId);
        }
    }

    private bool IsPluginPanelOpen(string panelId) => FindDocumentPanelNode(panelId) != null;

    /// <summary>The tool panels and the open documents of the plugins, for the paths that dock a panel by its id.</summary>
    private EditorPanelDescriptor FindPluginPanelDescriptor(string panelId)
    {
        if (_pluginDocuments.TryGetValue(panelId, out var document))
        {
            return new EditorPanelDescriptor
            {
                Id = panelId,
                Title = GetPluginDocumentTitle(document),
                Kind = EditorPanelKind.Document,
                ContentFactory = () => CreatePluginDocumentContent(panelId),
            };
        }

        return _pluginRegistries.Panels.Find(panelId) is not { } entry
            ? null
            : new EditorPanelDescriptor
            {
                Id = panelId,
                Title = entry.Contribution.Title,
                Kind = EditorPanelKind.Tool,
                ContentFactory = () => PluginPanelViews.GetOrCreate(panelId),
            };
    }

    private void ReleaseAbsentPluginPanels() => _pluginPanelViews?.ReleaseAbsent(IsPluginPanelOpen);

    /// <summary>True when the closed panel belongs to a plugin.</summary>
    private bool TryReleasePluginPanel(string panelId)
    {
        if (panelId.StartsWith(PluginAssetDocumentPanel.PanelIdPrefix, StringComparison.Ordinal))
        {
            ReleasePluginDocument(panelId);
            return true;
        }

        if (!PluginPanels.IsPluginPanelId(panelId))
        {
            return false;
        }

        _pluginPanelViews?.Release(panelId);
        return true;
    }

    /// <summary>Opens a file whose type a plugin added; false when no plugin opens it, or when its editor failed.</summary>
    private bool TryOpenPluginAsset(string fullPath)
    {
        var assetType = _pluginRegistries.AssetTypes.Find(Path.GetExtension(fullPath));
        if (assetType?.Contribution.OpenEditor == null)
        {
            return false;
        }

        EnsureDockHostInitialized();
        var panelId = PluginAssetDocumentPanel.GetPanelId(Path.GetRelativePath(GetCurrentProjectDirectory(), fullPath));
        if (!_pluginDocuments.ContainsKey(panelId))
        {
            var document = PluginAssetDocumentPanel.TryOpen(assetType, fullPath, panelId, _editorHistory);
            if (document == null)
            {
                return false;
            }

            document.ModifiedChanged += modified => RefreshPluginDocumentTitle(modified.HistoryContext);
            _pluginDocuments.Add(panelId, document);
        }

        // An open document keeps its unsaved changes; its tab is docked again when the layout no longer has it.
        if (FindDocumentPanelNode(panelId) == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                ReleaseDocumentPanel(panelId);
                return false;
            }

            DockOperation.DockAsTab(_dockHost.LayoutModel, CreateDocumentPanelNode(panelId), targetGroup);
        }

        ActivateDockPanel(panelId);
        TryActivatePluginDocument(panelId);
        return true;
    }

    private MGElement CreatePluginDocumentContent(string panelId)
        => (_pluginDocuments.TryGetValue(panelId, out var document) ? document.GetContent(_mainWindow) : null)
            ?? CreateUnavailablePanelContent(panelId, "The plugin could not show this file: see the log.");

    private bool TryActivatePluginDocument(string panelId)
    {
        if (panelId == null || !_pluginDocuments.TryGetValue(panelId, out var document))
        {
            return false;
        }

        _activePluginDocument = document;
        _editorContext.SetActiveDocument(new EditorDocumentContext(EditorDocumentKind.PluginAsset, panelId, document.Title, document));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshPluginInspector();
        return true;
    }

    private void CollectPluginDocumentPanelIds(List<string> panelIds) => panelIds.AddRange(_pluginDocuments.Keys);

    private EditorSavableDocument FindPluginSavableDocument(string panelId)
        => _pluginDocuments.TryGetValue(panelId, out var document) ? CreatePluginSavableDocument(panelId, document) : null;

    private void CollectPluginSavableDocuments(List<EditorSavableDocument> documents)
        => documents.AddRange(_pluginDocuments.Select(pair => CreatePluginSavableDocument(pair.Key, pair.Value)));

    private static EditorSavableDocument CreatePluginSavableDocument(string panelId, PluginAssetDocumentPanel document)
        => new(panelId, document.Kind, document.Title, () => document.IsModified, document.TrySave);

    private void SaveDirtyPluginDocuments()
    {
        foreach (var document in _pluginDocuments.Values)
        {
            document.TrySave();
        }
    }

    private void RefreshPluginDocumentTitle(EditorHistoryContext context)
    {
        if (context.Kind == EditorHistoryContextKind.PluginAsset && _pluginDocuments.TryGetValue(context.Id, out var document))
        {
            UpdateDockPanelTitle(context.Id, GetPluginDocumentTitle(document));
        }
    }

    private static string GetPluginDocumentTitle(PluginAssetDocumentPanel document) => document.IsModified ? document.Title + " *" : document.Title;

    private void ReleasePluginDocument(string panelId)
    {
        if (!_pluginDocuments.Remove(panelId, out var document))
        {
            return;
        }

        var wasActive = ReferenceEquals(_activePluginDocument, document);
        if (wasActive)
        {
            _activePluginDocument = null;
            RefreshPluginInspector();
        }

        _editorHistory.Remove(document.HistoryContext);
        _editorDirtyState.Remove(document.HistoryContext);
        document.Dispose();
        if (ReferenceEquals(_editorContext.ActiveDocument?.Payload, document))
        {
            SyncActiveEditorDocumentFromDockState();
        }
    }

    private void RegisterPluginInspector(ContextualDockPanelHost host)
        => host.Register(new ContextualPanelDefinition
        {
            Role = EditorPanelRole.Inspector,
            DocumentKind = EditorDocumentKind.PluginAsset,
            Title = "Inspector",
            ContentFactory = GetOrCreatePluginInspectorContent,
            Refresh = _ => RefreshPluginInspector(),
        });

    private MGElement GetOrCreatePluginInspectorContent()
    {
        _pluginInspectorView ??= new MGContentPresenter(_mainWindow);
        RefreshPluginInspector();
        return _pluginInspectorView;
    }

    private void RefreshPluginInspector()
        => _pluginInspectorView?.SetContent(_activePluginDocument?.GetInspectorContent(_mainWindow) ?? new MGSpacer(_mainWindow, 0, 0));

    private static bool HasEnabledPlugin => PluginManager.HasEnabledPlugin(GameSettings.ProjectSettings);

    /// <summary>The reload of the plugins to run in the background; null when it is refused.</summary>
    private PluginReloadWork PreparePluginReload()
    {
        var settings = GameSettings.ProjectSettings;
        var projectPath = GetCurrentProjectDirectory();
        var modules = _pluginReload.PrepareReload(settings, projectPath, ReportReloadRefusal);
        if (modules == null)
        {
            return null;
        }

        string worldError = null;
        return new PluginReloadWork(
            _pluginReload,
            modules,
            settings,
            projectPath,
            ReleasePluginObjects,
            () => worldError = RestorePluginObjects(),
            () =>
            {
                if (worldError == null)
                {
                    return true;
                }

                ShowReloadedWorldError(worldError);
                return false;
            },
            ReportReloadRefusal);
    }

    private void ReportReloadRefusal(string message) => _messageBoxes.ShowMessage("Build Scripts", message);

    /// <summary>False, with a message, when the game would run without a plugin or without the world of the author.</summary>
    private bool CanPlayWithPlugins()
    {
        var problems = _pluginReload.FindNotRunning().Select(failure => failure.ToString()).ToList();
        if (IsWorldWaiting)
        {
            problems.Add(WorldWaitingProblem);
        }

        return CanPlay(problems);
    }

    private bool CanPlay(List<string> problems)
    {
        if (problems.Count == 0)
        {
            return true;
        }

        // The log gives the reason to a remote client too.
        Logs.WriteError($"Play refused: {string.Join(" ", problems)}");
        _messageBoxes.ShowMessage("Play", $"Repair what is listed here, then use File > Build Scripts.\n\n{string.Join("\n", problems)}");
        return false;
    }

    private IReadOnlyList<string> FindUnsavedPluginDocuments()
    {
        var documents = new List<EditorSavableDocument>();
        CollectPluginSavableDocuments(documents);
        return ModifiedDocuments.GetModifiedTitles(documents);
    }

    /// <summary>Keeps the content of the world, then lets go of every object that may be of a plugin.</summary>
    private void ReleasePluginObjects()
    {
        // First, and alone allowed to throw: the reload is then refused with nothing released.
        _reloadedWorld.Capture(_editorRuntime?.GameManager.CurrentWorld);
        _editorHistory.ClearCommands();
        _debugToolsPanel?.ReleaseSelection();
        _sharedAssetReloadGuard.Release();
        CloseEditWorld();
        StopEditorPlugins();
    }

    /// <summary>Starts the editor modules and shows the kept world again. Returns null, or why the world could not be opened.</summary>
    private string RestorePluginObjects()
    {
        StartEditorPlugins();

        // Loaded at once, so that a play session started by the same action copies a complete world.
        var worldError = _reloadedWorld.TryRestore(OpenWorldNow, ShowEmptyWorld);

        // Without a world to restore, no load has done it.
        PluginPanelViews.Resume();
        CloseMissingPluginPanels();
        ShowPluginPanels();
        _entityDetailsPanel?.RefreshScriptRow();
        _entityAssetInspectorPanel?.RefreshScriptRow();
        return worldError;
    }

    /// <summary>True while an empty world stands for the one of the author, which the current code cannot open.</summary>
    private bool IsWorldWaiting => _reloadedWorld.IsWaiting(_editorRuntime?.GameManager.CurrentWorld);

    private void OpenWorldNow(World world)
    {
        _editorRuntime.GameManager.SetWorldToLoad(world);
        _editorRuntime.GameManager.UpdateWorld(new GameTime());
    }

    private void ShowReloadedWorldError(string worldError)
        => _messageBoxes.ShowMessage(
            "Build Scripts",
            $"The world could not be opened: {worldError}\n\n"
            + (_reloadedWorld.KeepsContent(_editorRuntime?.GameManager.CurrentWorld)
                ? "Its content is kept, with the changes that are not saved. "
                : "Its file is not changed. ")
            + "Repair the cause, in the code or in the world file, then use File > Build Scripts again. "
            + "Nothing is kept of what is added to the empty world shown meanwhile.");

    private void ShowOpenedWorldError(string fileName, string worldError)
        => _messageBoxes.ShowMessage(
            "Open World",
            $"The world '{fileName}' could not be opened: {worldError}\n\nAn empty world is shown, and the file is not changed. Repair the cause: "
            + "the code, or the world file if it is missing or invalid. Then use File > Build Scripts."
            + (_reloadedWorld.KeepsContent(_editorRuntime?.GameManager.CurrentWorld)
                ? " The world edited before is still kept, with the changes that are not saved: it is the one that opens then."
                : string.Empty));

    /// <summary>Closes the panels an active plugin no longer has. Those of a plugin that failed wait for it to be repaired.</summary>
    private void CloseMissingPluginPanels()
    {
        foreach (var panelId in PluginPanelViews.PanelIds)
        {
            if (_pluginRegistries.Panels.Find(panelId) == null
                && _pluginHost.ActivePluginIds.Any(pluginId => panelId.StartsWith(PluginPanels.GetPanelId(pluginId, string.Empty), StringComparison.Ordinal)))
            {
                CloseDocumentPanel(panelId);
            }
        }
    }
}
