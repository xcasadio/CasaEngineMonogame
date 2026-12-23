using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Editor.Controls.ContextualPanels;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.Editor.PlayMode;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.World;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor;

/// <summary>The plugins of the open project in the editor (ADR-0393, ADR-0394): their life, their panels and their menus.</summary>
public partial class GameEditor
{
    private readonly EditorExtensionRegistries _pluginRegistries = EditorExtensionRegistries.Current;
    private EditorPluginModuleLoader _pluginLoader;
    private EditorPluginHost _pluginHost;
    private PluginPanelViews _pluginPanelViews;

    // The panels a plugin opens while it is activated, before the layout is there; null once they can be opened at once.
    private List<string> _pluginPanelsToOpen;

    private void InitializePluginSupport()
    {
        // A plugin that fails is reported and the project still opens, so that its author can repair it.
        GameSettings.PluginManager.FailurePolicy = PluginFailurePolicy.Continue;
        _pluginLoader = new EditorPluginModuleLoader(GameSettings.PluginManager);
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
        PluginPanelViews.Refresh();
    }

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

    private void StopEditorPlugins()
    {
        _pluginHost.Deactivate();
        PluginPanelViews.Refresh();
    }

    /// <summary>
    /// The plugins are unloaded once this returns: nothing of the project may still be shown or held. A project without plugin is
    /// closed as before, when the next world replaces its own.
    /// </summary>
    private void OnProjectClosedStopPlugins(object sender, EventArgs e)
    {
        if (GameSettings.PluginManager.Plugins.Count == 0)
        {
            return;
        }

        _editorHistory.ClearAll();
        _editorDirtyState.ClearAll();
        CloseEditWorld();
        StopEditorPlugins();
    }

    /// <summary>Clears the edited world and shows an empty one, so that no view, tree or selection keeps an object of the old one.</summary>
    private void CloseEditWorld()
    {
        _editorSelection.Clear();
        _editorContext.ClearSelection();
        var gameManager = _editorRuntime?.GameManager;
        if (gameManager?.CurrentWorld == null)
        {
            return;
        }

        gameManager.CurrentWorld.Clear();
        gameManager.SetWorldToLoad((string)null);
        gameManager.SetWorldToLoad(new World { Name = "Empty" });
        gameManager.UpdateWorld(new GameTime());
    }

    /// <summary>The editor exits, once its worlds are closed: the plugins are stopped, and their code goes with the process.</summary>
    private void StopPluginsForExit()
    {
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
                submenu.AddButton(entry.Command.Label, _ => EditorPluginHost.Execute(entry)).IsEnabled = EditorPluginHost.IsEnabled(entry);
            }

            menu.AddButton(commands.First().PluginDisplayName, null).Submenu = submenu;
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

    private bool IsPluginPanelOpen(string panelId) => FindDocumentPanelNode(panelId) != null;

    private EditorPanelDescriptor FindPluginPanelDescriptor(string panelId)
        => _pluginRegistries.Panels.Find(panelId) is not { } entry
            ? null
            : new EditorPanelDescriptor
            {
                Id = panelId,
                Title = entry.Contribution.Title,
                Kind = EditorPanelKind.Tool,
                ContentFactory = () => PluginPanelViews.GetOrCreate(panelId),
            };

    private void ReleaseAbsentPluginPanels() => _pluginPanelViews?.ReleaseAbsent(IsPluginPanelOpen);

    /// <summary>True when the closed panel belongs to a plugin.</summary>
    private bool TryReleasePluginPanel(string panelId)
    {
        if (!PluginPanels.IsPluginPanelId(panelId))
        {
            return false;
        }

        _pluginPanelViews?.Release(panelId);
        return true;
    }

    // Documents of the asset types of the plugins: none yet.
    private bool TryOpenPluginAsset(string fullPath) => false;

    private bool TryActivatePluginDocument(string panelId) => false;

    private void CollectPluginDocumentPanelIds(List<string> panelIds)
    {
    }

    private EditorSavableDocument FindPluginSavableDocument(string panelId) => null;

    private void CollectPluginSavableDocuments(List<EditorSavableDocument> documents)
    {
    }

    private void SaveDirtyPluginDocuments()
    {
    }

    private void RefreshPluginDocumentTitle(EditorHistoryContext context)
    {
    }

    private void RegisterPluginInspector(ContextualDockPanelHost host)
    {
    }

    /// <summary>False when the project has no plugin: its gameplay assembly is then rebuilt alone.</summary>
    /// <param name="ready">True when the plugins are the ones of the current sources.</param>
    private bool TryRebuildPlugins(bool onlyWhenOutOfDate, out bool ready)
    {
        ready = false;
        return false;
    }
}
