using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scripting;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using MGUI.Shared.Helpers;
using MonoGame.Extended;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Controls;

public sealed class EntityDetailsPanel
{
    private static readonly EditorHistoryContext DefaultHistoryContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    /// <summary>Key of the component inspector in <see cref="EditorInspectorSettings"/>: its label column width.</summary>
    internal const string InspectorSettingsKey = "entity";

    /// <summary>Key of the expanded categories of the world rows in <see cref="EditorInspectorSettings"/>.</summary>
    internal const string WorldInspectorSettingsKey = "entity:world";

    /// <summary>Key of the expanded categories of the entity rows in <see cref="EditorInspectorSettings"/>.</summary>
    internal const string EntityInspectorSettingsKey = "entity:entity";

    private const string ShadowResolutionEditorKey = "shadow-resolution";
    private const string ShadowFilterTapsEditorKey = "shadow-filter-taps";
    private static readonly int[] ShadowResolutions = [256, 512, 1024, 2048, 4096];
    private static readonly int[] ShadowFilterTaps = [12, 32, 64];

    // The asset pickers narrowed to one asset type: the world rows, and the material overrides of the static model component.
    private static readonly string[] FilteredAssetTypes = ["gamemode", "gameplaymode", "entity", "environment", "dds", "material", "model", "staticmodel", "textureFlipbooks"];

    // The settings are written this long after their last change, so dragging the splitter writes the file once.
    private const long InspectorSettingsSaveDelayMilliseconds = 1000;

    private readonly MGWindow _window;
    private readonly bool _includeComponentTree;
    private readonly Dictionary<MGTreeViewItem, EntityComponent> _itemToComponent = new();
    private readonly Dictionary<EntityComponent, MGTreeViewItem> _componentToItem = new();
    // The models of the tree, with the instance of the model each had when the tree was built.
    private readonly List<(StaticModelComponent Component, StaticModel Model)> _shownModels = new();
    private ComponentSelectionMemo _selectionMemo;

    private MGDockPanel _root;
    private MGTextBox _entityNameTextBox;
    private MGButton _addComponentButton;
    private MGTreeView _componentTree;
    private MGGrid _detailsArea;
    private MGDockPanel _componentDetails;
    private MGTextBlock _componentHeaderText;
    private MGInspector _componentInspector;
    private PluginContentGuard _componentInspectorGuard;
    // Shared by every panel (the world details and the entity asset inspector) so that neither overwrites the other's saved state.
    private static EditorInspectorSettings s_inspectorSettings;
    private static string s_inspectorSettingsDirectory;
    private static long s_inspectorSettingsSaveDueAt;
    private static long s_inspectorSettingsSeenRevision;
    private EditorInspectorSettings _appliedInspectorSettings;
    private World _selectedWorld;
    private Entity _selectedEntity;
    private EntityComponent _selectedComponent;
    private SceneComponent _observedSceneComponent;
    private ComponentEditorBase _activeComponentEditor;
    private bool _suppressComponentSelectionChanged;
    private bool _selectedComponentRefreshPending;
    private EditorHistoryContext _historyContext = DefaultHistoryContext;

    public EntityDetailsPanel(MGWindow window, bool includeComponentTree = true)
    {
        _window = window;
        _includeComponentTree = includeComponentTree;
    }

    public event Action<EntityComponent> SelectedComponentChanged;

    /// <summary>
    /// Raised after the "Visible in game" or "Enabled" row changed an entity, and after its undo and redo, so the hierarchy
    /// and the viewport picking can follow.
    /// </summary>
    public event Action<Entity> EntityVisibilityChanged;

    public EditorHistoryContext HistoryContext
    {
        get => _historyContext;
        set => _historyContext = value.IsEmpty ? DefaultHistoryContext : value;
    }

    /// <summary>
    /// The game modes edited since the last project save (ADR-0077). The Default Pawn row edits the shared game mode, so it is
    /// disabled while the panel has none; the editor gives it to the world inspector only.
    /// </summary>
    public PendingGameModeEdits GameModeEdits { get; set; }

    /// <summary>Where the panel asks its questions; without it a refused add is only logged.</summary>
    internal EditorMessageBoxes MessageBoxes { get; set; }

    /// <summary>The inspector of the panel (ADR-0308): the categories of the selected component, or the ones of the selected entity or world when no component is selected; its tree is empty when nothing is selected.</summary>
    internal MGInspector ComponentInspector => _componentInspector;

    /// <summary>True while the details show the selected component in <see cref="ComponentInspector"/>.</summary>
    internal bool IsShowingComponentInspector => _activeComponentEditor != null;

    /// <summary>
    /// Rebuilds the details so the Script row is recomputed from the registered script assemblies (after a script reload).
    /// </summary>
    public void RefreshScriptRow()
    {
        if (_selectedComponent == null && (_selectedEntity != null || _selectedWorld != null))
        {
            RebuildPropertyEditors();
        }
    }

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        var toolbar = BuildToolbar();

        if (_includeComponentTree)
        {
            _componentTree = new MGTreeView(_window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                PreferredHeight = 220,
                MinHeight = 140,
            };
            _componentTree.SelectionChanged += OnComponentTreeSelectionChanged;
        }

        // The selected component: one inspector, kept for the panel's lifetime, with its own scrolling, search and label column.
        _componentHeaderText = new MGTextBlock(_window, string.Empty)
        {
            WrapText = true,
            Margin = new Thickness(6, 6, 6, 4),
        };
        _componentInspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = CreateInspectorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        _componentInspector.LabelColumnWidthChanged += OnComponentInspectorLabelColumnWidthChanged;
        _componentDetails = new MGDockPanel(_window);
        _componentDetails.TryAddChild(_componentHeaderText, Dock.Top);
        _componentInspectorGuard = new PluginContentGuard(
            _window, "The component editor of a plugin", _ => ShowGenericEditor(), () => _activeComponentEditor is PluginComponentEditor);
        _componentInspectorGuard.SetContent(_componentInspector);
        _componentDetails.TryAddChild(_componentInspectorGuard, Dock.Top);

        _detailsArea = new MGGrid(_window);
        _detailsArea.AddRow(GridLength.CreateWeightedLength(1));
        _detailsArea.AddColumn(GridLength.CreateWeightedLength(1));
        _detailsArea.TryAddChild(0, 0, _componentDetails);

        _root = new MGDockPanel(_window);
        _root.TryAddChild(toolbar, Dock.Top);
        if (_componentTree != null)
        {
            _root.TryAddChild(_componentTree, Dock.Top);
        }

        _root.TryAddChild(_detailsArea, Dock.Top);

        RefreshEntityHeader();
        RebuildComponentTree();
        RebuildPropertyEditors();
        return _root;
    }

    public void SetSelectedEntity(Entity entity)
    {
        SyncSelection(entity?.World, entity, ReferenceEquals(_selectedEntity, entity) ? _selectedComponent : null);
    }

    public void SetSelectedWorld(World world)
    {
        SyncSelection(world, null, null);
    }

    public void SetSelectedComponent(EntityComponent component)
    {
        ApplyComponentSelection(component, rebuildPropertyEditors: true);
    }

    public void SyncSelection(World world, Entity entity, EntityComponent component)
    {
        bool worldChanged = !ReferenceEquals(_selectedWorld, world);
        bool entityChanged = !ReferenceEquals(_selectedEntity, entity);
        bool componentChanged = !ReferenceEquals(_selectedComponent, component);

        if (!worldChanged && !entityChanged && !componentChanged)
        {
            return;
        }

        // A value typed but not validated belongs to the current world, entity or component: commit it before the target changes.
        CommitPendingName();
        _componentInspector?.CommitPendingEdit();

        Trace($"SyncSelection world={DescribeWorld(world)} entity={DescribeEntity(entity)} component={DescribeComponent(component)} worldChanged={worldChanged} entityChanged={entityChanged} componentChanged={componentChanged}");

        if (entityChanged)
        {
            DetachEntity();
        }

        _selectedWorld = world;

        if (entityChanged)
        {
            _selectedEntity = entity;
            AttachEntity();
        }

        if (worldChanged || entityChanged)
        {
            RefreshEntityHeader();
        }

        // A child component added to the same entity raises no entity event: the tree does not have it yet.
        if (worldChanged || entityChanged || (component != null && !_componentToItem.ContainsKey(component)))
        {
            RebuildComponentTree();
        }

        ApplyComponentSelection(component, rebuildPropertyEditors: true);
    }

    public void SyncSelection(Entity entity, EntityComponent component)
    {
        SyncSelection(entity?.World, entity, component);
    }

    /// <summary>
    /// Rebuilds the tree and the Inspector when a model of the shown entity was read again, which rebuilds its sub meshes
    /// (ADR-0515). The selection goes to the sub mesh of the same name, else to the Static Model. Nothing when no shown model changed.
    /// </summary>
    public void RefreshAfterModelReload()
    {
        if (!HasShownModelChanged())
        {
            return;
        }

        _componentInspector?.CommitPendingEdit();
        var previous = _selectedComponent;
        SetSelectedComponentInternal(_selectionMemo.Resolve(previous));
        RebuildComponentTree();
        RebuildPropertyEditors();

        if (!ReferenceEquals(previous, _selectedComponent))
        {
            SelectedComponentChanged?.Invoke(_selectedComponent);
        }
    }

    private bool HasShownModelChanged()
    {
        for (int i = 0; i < _shownModels.Count; i++)
        {
            if (!ReferenceEquals(_shownModels[i].Component.StaticModel, _shownModels[i].Model))
            {
                return true;
            }
        }

        return false;
    }

    public void Update()
    {
        if (_componentInspector != null && !ReferenceEquals(_componentInspector.Tree, InspectorTree.Empty))
        {
            // The inspector reads the values of its visible rows: a gizmo, an undo or a redo shows at once (no allocation when nothing changed).
            _selectedComponentRefreshPending = false;
            if (_activeComponentEditor is { NeedsRebuild: true })
            {
                RebuildPropertyEditors();
            }

            try
            {
                _componentInspector.RefreshValues();
            }
            catch (Exception exception) when (_activeComponentEditor is PluginComponentEditor)
            {
                ReplacePluginEditor(exception);
            }

            return;
        }

        if (!_selectedComponentRefreshPending)
        {
            return;
        }

        _selectedComponentRefreshPending = false;
        if (_selectedComponent != null)
        {
            RebuildPropertyEditors();
        }
    }

    private void ApplyComponentSelection(EntityComponent component, bool rebuildPropertyEditors)
    {
        EntityComponent resolvedComponent = component;

        if (_componentTree == null)
        {
            SetSelectedComponentInternal(resolvedComponent);
            if (rebuildPropertyEditors)
            {
                RebuildPropertyEditors();
            }

            return;
        }

        _suppressComponentSelectionChanged = true;
        try
        {
            if (resolvedComponent == null)
            {
                _componentTree.ClearSelection();
            }
            else if (!_componentToItem.TryGetValue(resolvedComponent, out var item))
            {
                Trace($"ApplyComponentSelection missing tree item for component={DescribeComponent(resolvedComponent)} on entity={DescribeEntity(_selectedEntity)}");
                resolvedComponent = null;
                _componentTree.ClearSelection();
            }
            else
            {
                _componentTree.SelectItem(item);
                _componentTree.ScrollIntoView(item);
            }
        }
        finally
        {
            _suppressComponentSelectionChanged = false;
        }

        SetSelectedComponentInternal(resolvedComponent);

        if (rebuildPropertyEditors)
        {
            RebuildPropertyEditors();
        }
    }

    private MGElement BuildToolbar()
    {
        var toolbar = new MGGrid(_window)
        {
            Margin = new Thickness(4, 4, 4, 2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            ColumnSpacing = 6,
        };
        toolbar.AddRow(GridLength.Auto);
        // The label takes the width of its text, so the font of the editor never cuts it.
        toolbar.AddColumn(GridLength.Auto);
        toolbar.AddColumn(GridLength.CreateWeightedLength(1));
        toolbar.AddColumn(GridLength.CreatePixelLength(34));

        toolbar.TryAddChild(0, 0, new MGTextBlock(_window, "Entity")
        {
            VerticalAlignment = VerticalAlignment.Center,
        });

        _entityNameTextBox = new MGTextBox(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HasStableTextFootprint = true,
            AcceptsReturn = false,
            AcceptsTab = false,
            PreferredWidth = 180,
        };
        // The typed name is applied as one step of the history: on Enter, or when the field loses the keyboard focus.
        _entityNameTextBox.KeyboardHandler.Pressed += (_, e) =>
        {
            if (e.Key == Keys.Enter)
            {
                CommitPendingName();
                e.SetHandledBy(_entityNameTextBox, false);
            }
        };
        _window.GetDesktop().FocusedKeyboardHandlerChanged += (_, e) =>
        {
            if (ReferenceEquals(e.PreviousValue, _entityNameTextBox) && !ReferenceEquals(e.NewValue, _entityNameTextBox))
            {
                CommitPendingName();
            }
        };

        _addComponentButton = new MGButton(_window, _ => ShowAddComponentDialog())
        {
            PreferredWidth = 34,
            PreferredHeight = 28,
        };
        if (EditorIcons.FilePlus != null)
        {
            _addComponentButton.SetContent(new MGImage(_window, EditorIcons.AsImage(EditorIcons.FilePlus)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 16,
                PreferredHeight = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        else
        {
            _addComponentButton.SetContent(new MGTextBlock(_window, "+")
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        toolbar.TryAddChild(0, 1, _entityNameTextBox);
        toolbar.TryAddChild(0, 2, _addComponentButton);
        return toolbar;
    }

    private void AttachEntity()
    {
        if (_selectedEntity == null)
        {
            return;
        }

        _selectedEntity.NameChanged += OnSelectedEntityNameChanged;
        _selectedEntity.ComponentAdded += OnEntityComponentChanged;
        _selectedEntity.ComponentRemoved += OnEntityComponentChanged;
    }

    private void DetachEntity()
    {
        if (_selectedEntity == null)
        {
            return;
        }

        _selectedEntity.NameChanged -= OnSelectedEntityNameChanged;
        _selectedEntity.ComponentAdded -= OnEntityComponentChanged;
        _selectedEntity.ComponentRemoved -= OnEntityComponentChanged;
    }

    private void OnSelectedEntityNameChanged(object sender, EntityNameChangedEventArgs e)
    {
        RefreshEntityHeader();

        // With no component selected the title above the properties is the name: its text alone changes.
        if (_selectedComponent == null && _componentHeaderText != null)
        {
            _componentHeaderText.Text = GetEntityTitle();
        }
    }

    private string GetEntityTitle()
        => EditorMarkup.Bold(string.IsNullOrWhiteSpace(_selectedEntity.Name) ? "Entity" : _selectedEntity.Name);

    private void OnEntityComponentChanged(object sender, EntityComponent component)
    {
        Trace($"Entity component list changed entity={DescribeEntity(_selectedEntity)} changedComponent={DescribeComponent(component)}");
        RebuildComponentTree();
        RebuildPropertyEditors();
    }

    internal void CommitPendingName()
    {
        if (_selectedEntity == null || _entityNameTextBox == null)
        {
            return;
        }

        var newName = _entityNameTextBox.Text?.Trim() ?? string.Empty;
        if (newName == _selectedEntity.Name)
        {
            return;
        }

        if (newName.Length == 0)
        {
            RefreshEntityHeader();
            return;
        }

        var entity = _selectedEntity;
        var previousName = entity.Name;
        ExecuteHistoryCommand(
            "Rename Entity",
            () =>
            {
                entity.Name = newName;
                RefreshEntityHeader();
            },
            () =>
            {
                entity.Name = previousName;
                RefreshEntityHeader();
            });
    }

    private void RefreshEntityHeader()
    {
        if (_entityNameTextBox == null)
        {
            return;
        }

        _entityNameTextBox.SetText(_selectedEntity?.Name ?? _selectedWorld?.Name ?? string.Empty);
        _entityNameTextBox.IsEnabled = _selectedEntity != null;

        if (_addComponentButton != null)
        {
            _addComponentButton.IsEnabled = _selectedEntity != null;
        }
    }

    private void RebuildComponentTree()
    {
        if (_componentTree == null)
        {
            return;
        }

        _itemToComponent.Clear();
        _componentToItem.Clear();
        _shownModels.Clear();
        _componentTree.ClearItems();

        if (_selectedEntity == null)
        {
            ApplyComponentSelection(null, rebuildPropertyEditors: false);
            return;
        }

        if (_selectedEntity.RootComponent != null)
        {
            _componentTree.AddItem(BuildComponentTreeItem(_selectedEntity.RootComponent));
        }

        foreach (var component in _selectedEntity.Components.OrderBy(GetComponentLabel, StringComparer.OrdinalIgnoreCase))
        {
            _componentTree.AddItem(BuildComponentTreeItem(component));
        }

        ApplyComponentSelection(_selectedComponent, rebuildPropertyEditors: false);
    }

    private MGTreeViewItem BuildComponentTreeItem(EntityComponent component)
    {
        var item = new MGTreeViewItem(_window)
        {
            IsExpanded = true,
        };

        item.Header = BuildComponentHeader(component, item);
        _itemToComponent[item] = component;
        _componentToItem[component] = item;

        if (component is StaticModelComponent model)
        {
            _shownModels.Add((model, model.StaticModel));
        }

        if (component is SceneComponent sceneComponent)
        {
            foreach (var child in sceneComponent.Children.OrderBy(GetComponentLabel, StringComparer.OrdinalIgnoreCase))
            {
                item.AddItem(BuildComponentTreeItem(child));
            }
        }

        return item;
    }

    private MGElement BuildComponentHeader(EntityComponent component, MGTreeViewItem item)
    {
        var header = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };
        header.MouseHandler.LMBClickedInside += (_, e) => OnComponentHeaderClicked(item, e.ClickCount);

        var icon = EditorIcons.Box ?? EditorIcons.Layers ?? EditorIcons.ListTree;
        if (icon != null)
        {
            header.TryAddChild(new MGImage(_window, EditorIcons.AsImage(icon)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 16,
                PreferredHeight = 16,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            });
        }

        header.TryAddChild(new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(GetComponentLabel(component)))
        {
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        });

        return header;
    }

    private void OnComponentHeaderClicked(MGTreeViewItem item, int clickCount)
    {
        _componentTree?.SelectItem(item);
        _componentTree?.Focus();

        if (item.HasItems && clickCount == 1)
        {
            item.IsExpanded = !item.IsExpanded;
        }
    }

    private void OnComponentTreeSelectionChanged(object sender, MGTreeViewItem item)
    {
        if (_suppressComponentSelectionChanged)
        {
            return;
        }

        var component = item != null && _itemToComponent.TryGetValue(item, out var selectedComponent) ? selectedComponent : null;
        SetSelectedComponentInternal(component);
        Trace($"Tree selection changed entity={DescribeEntity(_selectedEntity)} component={DescribeComponent(_selectedComponent)}");
        RebuildPropertyEditors();

        SelectedComponentChanged?.Invoke(_selectedComponent);
    }

    private void RebuildPropertyEditors()
    {
        if (_componentInspector == null)
        {
            return;
        }

        Trace($"RebuildPropertyEditors entity={DescribeEntity(_selectedEntity)} component={DescribeComponent(_selectedComponent)}");

        if (_selectedEntity == null)
        {
            _activeComponentEditor = null;
            if (_selectedWorld != null)
            {
                ShowTree(
                    EditorMarkup.Bold(string.IsNullOrWhiteSpace(_selectedWorld.Name) ? "World" : _selectedWorld.Name),
                    WorldInspectorSettingsKey,
                    BuildWorldTree());
            }
            else
            {
                ShowTree("Select an entity or the world to inspect its properties.", null, InspectorTree.Empty);
            }

            return;
        }

        if (_selectedComponent == null)
        {
            _activeComponentEditor = null;
            ShowTree(
                GetEntityTitle(),
                EntityInspectorSettingsKey,
                BuildEntityTree());
            return;
        }

        // Each component type keeps its own expanded groups; the label column width is shared.
        _activeComponentEditor = ComponentEditorRegistry.Create(_window, _selectedComponent, RefreshSelectedComponentEditor, HistoryContext);
        _componentInspectorGuard.Reset();
        try
        {
            ShowComponentTree();
        }
        catch (Exception exception) when (_activeComponentEditor is PluginComponentEditor)
        {
            ReplacePluginEditor(exception);
        }
    }

    private void ShowComponentTree()
        => ShowTree(
            EditorMarkup.Bold(GetComponentLabel(_selectedComponent)),
            GetInspectorSettingsKey(_selectedComponent),
            _activeComponentEditor.BuildTree());

    private void ReplacePluginEditor(Exception exception)
    {
        Logs.WriteError($"{((PluginComponentEditor)_activeComponentEditor).Subject} failed, the generic one is shown: {exception}");
        ShowGenericEditor();
    }

    /// <summary>Shows the standard details in place of those of a plugin, until the component is selected again.</summary>
    private void ShowGenericEditor()
    {
        if (_activeComponentEditor is PluginComponentEditor failed)
        {
            _activeComponentEditor = failed.CreateGenericEditor();
            ShowComponentTree();
        }
    }

    /// <summary>Shows <paramref name="tree"/> in the inspector under <paramref name="header"/>, its expanded categories kept under <paramref name="settingsKey"/>.</summary>
    private void ShowTree(string header, string settingsKey, InspectorTree tree)
    {
        _componentHeaderText.Text = header;
        EditorInspectorSettings settings = GetInspectorSettings();
        _componentInspector.ExpansionStore = settingsKey == null ? null : settings.GetExpansionStore(settingsKey);
        _componentInspector.Tree = tree;
    }

    /// <summary>Key of the expanded groups of a component type in <see cref="EditorInspectorSettings"/>.</summary>
    internal static string GetInspectorSettingsKey(EntityComponent component)
        => $"{InspectorSettingsKey}:{component.GetType().FullName}";

    /// <summary>The inspector settings of the current project, read again when the project changes.</summary>
    private EditorInspectorSettings GetInspectorSettings()
    {
        GetSharedInspectorSettings();

        if (!ReferenceEquals(_appliedInspectorSettings, s_inspectorSettings))
        {
            _appliedInspectorSettings = s_inspectorSettings;
            if (s_inspectorSettings.TryGetLabelColumnWidth(InspectorSettingsKey, out int width))
            {
                _componentInspector.LabelColumnWidth = width;
            }
        }

        return s_inspectorSettings;
    }

    /// <summary>The inspector settings of the current project, shared by every inspector of the editor (the entity panels and the
    /// document inspectors, see <see cref="DocumentInspectorSettings"/>), read again when the project changes. The editor writes them
    /// (<see cref="SaveSharedInspectorSettingsWhenDue"/>, <see cref="SaveSharedInspectorSettings"/>), whether a panel is open or not.</summary>
    internal static EditorInspectorSettings GetSharedInspectorSettings()
    {
        string directory = EngineEnvironment.ProjectPath;
        if (s_inspectorSettings == null || !string.Equals(directory, s_inspectorSettingsDirectory, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(s_inspectorSettingsDirectory))
            {
                s_inspectorSettings?.SaveIfDirty(s_inspectorSettingsDirectory);
            }

            s_inspectorSettings = string.IsNullOrWhiteSpace(directory) ? new EditorInspectorSettings() : EditorInspectorSettings.Load(directory);
            s_inspectorSettingsDirectory = directory;
            s_inspectorSettingsSaveDueAt = 0;
        }

        return s_inspectorSettings;
    }

    private void OnComponentInspectorLabelColumnWidthChanged(object sender, EventArgs e)
    {
        if (_appliedInspectorSettings != null && _componentInspector.LabelColumnWidth > 0)
        {
            _appliedInspectorSettings.SetLabelColumnWidth(InspectorSettingsKey, _componentInspector.LabelColumnWidth);
        }
    }

    /// <summary>
    /// Writes the shared inspector settings once a change (a group folded, the splitter dragged) has not been followed by another
    /// for a moment, so dragging the splitter writes the file once. Called by the editor's <c>Update</c> with
    /// <see cref="System.Environment.TickCount64"/> (ADR-0318, D4); a few tests when nothing changed.
    /// </summary>
    internal static void SaveSharedInspectorSettingsWhenDue(long now)
    {
        EditorInspectorSettings settings = s_inspectorSettings;
        if (settings == null || !settings.IsDirty || string.IsNullOrWhiteSpace(s_inspectorSettingsDirectory))
        {
            s_inspectorSettingsSaveDueAt = 0;
            return;
        }

        if (s_inspectorSettingsSaveDueAt == 0 || settings.Revision != s_inspectorSettingsSeenRevision)
        {
            s_inspectorSettingsSeenRevision = settings.Revision;
            s_inspectorSettingsSaveDueAt = now + InspectorSettingsSaveDelayMilliseconds;
            return;
        }

        if (now >= s_inspectorSettingsSaveDueAt)
        {
            settings.SaveIfDirty(s_inspectorSettingsDirectory);
            s_inspectorSettingsSaveDueAt = 0;
        }
    }

    /// <summary>Writes the shared inspector settings now if they changed: the editor calls it when it closes, before the delay of
    /// <see cref="SaveSharedInspectorSettingsWhenDue"/> has run out.</summary>
    internal static void SaveSharedInspectorSettings()
    {
        if (s_inspectorSettings != null && !string.IsNullOrWhiteSpace(s_inspectorSettingsDirectory))
        {
            s_inspectorSettings.SaveIfDirty(s_inspectorSettingsDirectory);
        }

        s_inspectorSettingsSaveDueAt = 0;
    }

    private void RefreshSelectedComponentEditor()
    {
        RebuildComponentTree();
        RebuildPropertyEditors();
    }

    private void SetSelectedComponentInternal(EntityComponent component)
    {
        if (ReferenceEquals(_selectedComponent, component))
        {
            return;
        }

        _componentInspector?.CommitPendingEdit();
        DetachSelectedComponentObservers();
        _selectedComponent = component;
        _selectionMemo = ComponentSelectionMemo.Capture(component);
        _activeComponentEditor = null;
        AttachSelectedComponentObservers();
    }

    private void AttachSelectedComponentObservers()
    {
        if (_selectedComponent is not SceneComponent sceneComponent)
        {
            return;
        }

        _observedSceneComponent = sceneComponent;
        sceneComponent.LocalTransform.PositionChanged += OnSelectedSceneComponentTransformChanged;
        sceneComponent.LocalTransform.OrientationChanged += OnSelectedSceneComponentTransformChanged;
        sceneComponent.LocalTransform.ScaleChanged += OnSelectedSceneComponentTransformChanged;
    }

    private void DetachSelectedComponentObservers()
    {
        if (_observedSceneComponent == null)
        {
            return;
        }

        _observedSceneComponent.LocalTransform.PositionChanged -= OnSelectedSceneComponentTransformChanged;
        _observedSceneComponent.LocalTransform.OrientationChanged -= OnSelectedSceneComponentTransformChanged;
        _observedSceneComponent.LocalTransform.ScaleChanged -= OnSelectedSceneComponentTransformChanged;
        _observedSceneComponent = null;
    }

    private void OnSelectedSceneComponentTransformChanged(object sender, EventArgs e)
    {
        _selectedComponentRefreshPending = true;
    }

    // The world and entity rows are categories of the same inspector as the components (plan T2.1); a change keeps its former write
    // path (ApplyWorldEnvironmentChange, ApplyEntityPolicyChange, ApplyScriptChange...), so each stays one undoable entry. A value that
    // changes the shape of the tree (the script, which adds or removes its message row; the game mode, whose pawn row note follows
    // it) rebuilds it; the others only show the values again.

    private static readonly WorldEnvironmentSettings DefaultEnvironment = new();

    /// <summary>The editors of the inspector of the panel: the defaults, the editor's own, and the ones of the world and entity rows.</summary>
    internal static InspectorEditorRegistry CreateInspectorRegistry()
    {
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<string>(ScriptValueEditor.EditorKey, window => new ScriptValueEditor(window));
        registry.Register<string>(ScriptValueEditor.GameplayModeEditorKey,
            window => new ScriptValueEditor(window, typeof(GameplayMode), "mode_class_name"));
        registry.Register<CutsceneChoice>(CutsceneChoiceValueEditor.EditorKey, window => new CutsceneChoiceValueEditor(window));
        registry.Register<int>(ShadowResolutionEditorKey, window => new IntChoiceValueEditor(window, ShadowResolutions));
        registry.Register<int>(ShadowFilterTapsEditorKey, window => new IntChoiceValueEditor(window, ShadowFilterTaps));
        foreach (string assetType in FilteredAssetTypes)
        {
            registry.Register<Guid>(GetAssetEditorKey(assetType), window => CreateFilteredAssetEditor(window, assetType));
        }

        return registry;
    }

    /// <summary>Editor key of an asset picker narrowed to the assets of <paramref name="assetType"/>.</summary>
    internal static string GetAssetEditorKey(string assetType) => $"asset:{assetType}";

    private static IInspectorValueEditor CreateFilteredAssetEditor(MGWindow window, string assetType)
    {
        var editor = new EditorAssetValueEditor(window);
        editor.Selector.Filter = assetInfo => string.Equals(assetInfo.AssetType, assetType, StringComparison.OrdinalIgnoreCase);
        return editor;
    }

    private static MGTextBlock CreateNote(MGWindow window, string text)
    {
        return new MGTextBlock(window, text)
        {
            WrapText = true,
        };
    }

    private InspectorTree BuildWorldTree()
    {
        World world = _selectedWorld;
        var builder = new InspectorBuilder();

        AddScriptCategory(builder, "Change World Script", () => world.GameplayProxyClassName, value => world.GameplayProxyClassName = value);
        AddWorldModeCategory(builder, world);
        AddWorldEnvironmentCategory(builder, world);
        AddWorldFogCategory(builder, world);
        AddWorldDepthWarpCategory(builder, world);
        AddWorldShadowsCategory(builder, world);
        return builder.Build();
    }

    private InspectorTree BuildEntityTree()
    {
        Entity entity = _selectedEntity;
        var builder = new InspectorBuilder();

        AddScriptCategory(builder, "Change Entity Script", () => entity.GameplayProxyClassName, value => entity.GameplayProxyClassName = value);

        InspectorNodeBuilder category = builder.Category("entity", "Entity");
        category.CustomRow(
            "description",
            CreateNote(_window, "Edit entity-level policies. Engine defaults are derived from attached components until you switch the source to Explicit."));

        category.Property(
            "enabled",
            new InspectorProperty<bool>(
                () => entity.IsEnabled,
                value =>
                {
                    if (EditorHistoryService.Current.RefuseWhileSuspended("Set Enabled"))
                    {
                        return false;
                    }

                    SetEntityEnabled(entity, value);
                    return true;
                }),
            "Enabled");

        category.Property(
            "visibleInGame",
            new InspectorProperty<bool>(
                () => entity.IsVisible,
                value =>
                {
                    if (EditorHistoryService.Current.RefuseWhileSuspended("Set Visible In Game"))
                    {
                        return false;
                    }

                    EditorWorldOperations.SetEntityVisibleInGame(
                        HistoryContext.IsEmpty ? DefaultHistoryContext : HistoryContext,
                        entity,
                        value,
                        () =>
                        {
                            EntityVisibilityChanged?.Invoke(entity);
                            RefreshInspectorValues();
                        });
                    return true;
                }),
            "Visible in game");

        category.Property(
            "policySource",
            CreateEntityPolicyProperty("Change Entity Policy Source", static e => e.Policies.PolicySourceMode, static (e, value) => e.Policies.PolicySourceMode = value, requiresExplicit: false),
            "Policy Source");
        category.Property(
            "mobility",
            CreateEntityPolicyProperty("Change Entity Mobility", static e => e.Policies.Mobility, static (e, value) => e.Policies.Mobility = value, requiresExplicit: true),
            "Mobility");
        category.Property(
            "tickPolicy",
            CreateEntityPolicyProperty("Change Entity Tick Policy", static e => e.Policies.TickPolicy, static (e, value) => e.Policies.TickPolicy = value, requiresExplicit: true),
            "Tick Policy");
        category.Property(
            "renderPolicy",
            CreateEntityPolicyProperty("Change Entity Render Policy", static e => e.Policies.RenderDynamicPolicy, static (e, value) => e.Policies.RenderDynamicPolicy = value, requiresExplicit: true),
            "Render Policy");

        var effectivePolicy = new EffectivePolicyText(entity);
        category.Property("effectivePolicy", new InspectorProperty<string>(effectivePolicy.Get), "Effective runtime policy");

        return builder.Build();
    }

    // One undoable entry, none when the value does not change (ADR-0583 saves the disabled state).
    private void SetEntityEnabled(Entity entity, bool isEnabled)
    {
        bool previous = entity.IsEnabled;
        if (previous == isEnabled)
        {
            return;
        }

        void Apply(bool enabled)
        {
            entity.IsEnabled = enabled;
            EntityVisibilityChanged?.Invoke(entity);
            RefreshInspectorValues();
        }

        ExecuteHistoryCommand("Change Entity Enabled", () => Apply(isEnabled), () => Apply(previous));
    }

    /// <summary>The "Effective runtime policy" line of an entity, formatted again only when one of its policies changed (read at each refresh).</summary>
    private sealed class EffectivePolicyText
    {
        private readonly Entity _entity;
        private ResolvedEntityPolicies _shown;
        private string _text;

        public EffectivePolicyText(Entity entity)
        {
            _entity = entity;
        }

        public string Get()
        {
            ResolvedEntityPolicies resolved = EntityPolicyResolver.ResolveRuntimePolicies(_entity);
            if (_text == null
                || resolved.PolicySet != _shown.PolicySet
                || resolved.SourceMode != _shown.SourceMode)
            {
                _shown = resolved;
                _text = $"{resolved.PolicySet.Mobility} / {resolved.PolicySet.TickPolicy} / {resolved.PolicySet.RenderDynamicPolicy} ({resolved.SourceMode})";
            }

            return _text;
        }
    }

    private InspectorProperty<T> CreateEntityPolicyProperty<T>(string description, Func<Entity, T> getter, Action<Entity, T> setter, bool requiresExplicit)
    {
        Entity entity = _selectedEntity;
        InspectorProperty<T> property = new(
            () => getter(entity),
            value =>
            {
                if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                {
                    return false;
                }

                ApplyEntityPolicyChange(description, getter, setter, value);
                return true;
            });
        return requiresExplicit
            ? property.WithIsEnabled(() => entity.Policies.PolicySourceMode == EntityPolicySourceMode.Explicit)
            : property;
    }

    /// <summary>The Script category of a world or an entity: the list of script classes, and under it the resolution message when the name does not resolve.</summary>
    private void AddScriptCategory(InspectorBuilder builder, string description, Func<string> getName, Action<string> setName)
    {
        InspectorNodeBuilder category = builder.Category("script", "Script");
        category.Property(
            "script",
            new InspectorProperty<string>(
                    () => getName() ?? string.Empty,
                    value =>
                    {
                        if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                        {
                            return false;
                        }

                        ApplyScriptChange(description, getName, setName, value);
                        return true;
                    })
                .WithEditorKey(ScriptValueEditor.EditorKey),
            "Script");

        if (TryGetScriptProblem(getName() ?? string.Empty, out string message))
        {
            category.CustomRow("message", CreateNote(_window, FTTokenizer.EscapeMarkdown(message)));
        }
    }

    private void AddWorldModeCategory(InspectorBuilder builder, World world)
    {
        InspectorNodeBuilder category = builder.Category("modes", "Game Modes");

        category.Property(
            "gameMode",
            CreateWorldAssetProperty(
                "gamemode",
                () => world.PlayerStartupSettingsAssetId,
                "Change World Game Mode",
                value => world.PlayerStartupSettingsAssetId = value,
                () =>
                {
                    // A world not attached to a game loads its settings in LoadContent.
                    if (world.Game != null)
                    {
                        world.LoadPlayerStartupSettings();
                    }
                },
                rebuildsTree: true),
            "Game Mode");

        // The pawn belongs to the game mode asset, shared by every world that uses it: the command edits the shared instance
        // and records the mode first, on execute and on undo, so a save after an undo still writes the file (D4).
        var modeId = world.PlayerStartupSettingsAssetId;
        var settings = world.PlayerStartupSettings;
        var assetContentManager = world.Game?.AssetContentManager;
        var edits = GameModeEdits;
        category.Property(
            "defaultPawn",
            CreateWorldAssetProperty(
                    "entity",
                    () => settings.DefaultPawnAssetId,
                    "Change Game Mode Default Pawn",
                    value =>
                    {
                        edits.Record(assetContentManager, modeId);
                        settings.DefaultPawnAssetId = value;
                    },
                    null,
                    rebuildsTree: false,
                    isAvailable: () => edits != null)
                .WithIsEnabled(() => modeId != Guid.Empty && assetContentManager != null && edits != null),
            "Default Pawn");

        // Read at play start only: nothing to reload.
        category.Property(
            "gameplayMode",
            CreateWorldAssetProperty(
                "gameplaymode",
                () => world.GameplayModeAssetId,
                "Change World Gameplay Mode",
                value => world.GameplayModeAssetId = value,
                null,
                // The class row below belongs to the chosen mode.
                rebuildsTree: true),
            "Gameplay Mode");
        AddGameplayModeClassRow(category, world);

        if (modeId != Guid.Empty)
        {
            string modeName = AssetCatalog.Get(modeId)?.Name;
            string modeLabel = string.IsNullOrWhiteSpace(modeName) ? modeId.ToString() : modeName;
            category.CustomRow(
                "defaultPawnNote",
                CreateNote(_window, $"The default pawn belongs to the game mode '{FTTokenizer.EscapeMarkdown(modeLabel)}': it applies to every world that uses this game mode, and is saved with the project."));
        }
    }

    /// <summary>
    /// The class of the gameplay mode asset the world uses. Like the default pawn, it belongs to a shared asset: the command
    /// edits the shared instance and records it first, and its file is written with the project save.
    /// </summary>
    private void AddGameplayModeClassRow(InspectorNodeBuilder category, World world)
    {
        var modeId = world.GameplayModeAssetId;
        var assetContentManager = world.Game?.AssetContentManager;
        var edits = GameModeEdits;
        if (modeId == Guid.Empty || assetContentManager == null || edits == null)
        {
            return;
        }

        GameplayModeAsset mode;
        try
        {
            mode = PendingGameModeEdits.ReadGameplayMode(assetContentManager, modeId);
        }
        catch (Exception exception)
        {
            Logs.WriteWarning($"The gameplay mode {modeId} could not be loaded: {exception.Message}");
            category.CustomRow("modeClassNote", CreateNote(_window, $"The gameplay mode could not be loaded: {FTTokenizer.EscapeMarkdown(exception.Message)}"));
            return;
        }

        const string description = "Change Gameplay Mode Class";
        category.Property(
            "modeClass",
            new InspectorProperty<string>(
                    () => mode.ModeClassName ?? string.Empty,
                    value =>
                    {
                        if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                        {
                            return false;
                        }

                        ApplyScriptChange(description,
                            () => mode.ModeClassName,
                            name =>
                            {
                                mode = edits.RecordGameplayMode(assetContentManager, modeId);
                                mode.ModeClassName = name;
                            },
                            value);
                        return true;
                    })
                .WithEditorKey(ScriptValueEditor.GameplayModeEditorKey),
            "Mode Class");

        if (TryGetScriptProblem(typeof(GameplayMode), "mode_class_name", mode.ModeClassName, out string message))
        {
            category.CustomRow("modeClassMessage", CreateNote(_window, FTTokenizer.EscapeMarkdown(message)));
        }

        string assetName = AssetCatalog.Get(modeId)?.Name;
        string assetLabel = string.IsNullOrWhiteSpace(assetName) ? modeId.ToString() : assetName;
        category.CustomRow(
            "modeClassOwnerNote",
            CreateNote(_window, $"The class belongs to the gameplay mode '{FTTokenizer.EscapeMarkdown(assetLabel)}': it applies to every world that uses this gameplay mode, and is saved with the project."));
    }

    /// <summary>
    /// An asset id of a world asset: an asset picker narrowed to <paramref name="assetType"/>, applied through the history (set the
    /// id, then <paramref name="afterChange"/>, then show the values again or rebuild the tree) and recording nothing when the id is unchanged.
    /// </summary>
    private InspectorProperty<Guid> CreateWorldAssetProperty(
        string assetType,
        Func<Guid> getId,
        string description,
        Action<Guid> setId,
        Action afterChange,
        bool rebuildsTree,
        Func<bool> isAvailable = null)
    {
        return new InspectorProperty<Guid>(
                getId,
                value =>
                {
                    if (EditorHistoryService.Current.RefuseWhileSuspended(description) || (isAvailable != null && !isAvailable()))
                    {
                        return false;
                    }

                    Guid previous = getId();
                    if (value == previous)
                    {
                        return true;
                    }

                    ExecuteHistoryCommand(
                        description,
                        () =>
                        {
                            setId(value);
                            afterChange?.Invoke();
                            RefreshAfterWorldAssetChange(rebuildsTree);
                        },
                        () =>
                        {
                            setId(previous);
                            afterChange?.Invoke();
                            RefreshAfterWorldAssetChange(rebuildsTree);
                        });
                    return true;
                })
            .WithEditorKey(GetAssetEditorKey(assetType))
            .WithDefaultValue(Guid.Empty);
    }

    private void RefreshAfterWorldAssetChange(bool rebuildsTree)
    {
        if (rebuildsTree)
        {
            RebuildPropertyEditors();
        }
        else
        {
            RefreshInspectorValues();
        }
    }

    private InspectorProperty<T> CreateEnvironmentProperty<T>(
        World world,
        string description,
        Func<WorldEnvironmentSettings, T> getter,
        Action<WorldEnvironmentSettings, T> setter,
        InspectorPropertyMetadata metadata = null)
    {
        InspectorProperty<T> property = new InspectorProperty<T>(
                () => getter(world.EnvironmentSettings),
                value =>
                {
                    if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                    {
                        return false;
                    }

                    ApplyWorldEnvironmentChange(description, getter, setter, value);
                    return true;
                })
            .WithDefaultValue(getter(DefaultEnvironment));
        return metadata == null ? property : property.WithMetadata(metadata);
    }

    private static InspectorPropertyMetadata NonNegative(double step) => new() { Minimum = 0.0, Step = step };

    private void AddWorldEnvironmentCategory(InspectorBuilder builder, World world)
    {
        InspectorNodeBuilder category = builder.Category("environment", "Environment");
        category.CustomRow(
            "description",
            CreateNote(_window, "Edit world-level environment lighting and per-scene directional shadow-map settings. Ambient tint is linear RGB, intensities are non-negative multipliers, and the shadow controls drive the forward V1 shadow pass for this world."));

        category.Property(
            "backgroundMode",
            CreateEnvironmentProperty(world, "Change Environment Background Mode", static s => s.BackgroundMode, static (s, value) => s.BackgroundMode = value),
            "Background Mode");
        category.Property(
            "backgroundColor",
            CreateEnvironmentProperty(world, "Change Environment Background Color", static s => s.BackgroundColor, static (s, value) => s.BackgroundColor = value),
            "Background Color");
        category.Property(
            "environmentAsset",
            CreateEnvironmentProperty(world, "Change Environment Asset", static s => s.EnvironmentAssetId, static (s, value) => s.EnvironmentAssetId = value)
                .WithEditorKey(GetAssetEditorKey("environment")),
            "Environment Asset");
        category.Property(
            "backgroundCubemap",
            CreateEnvironmentProperty(world, "Change Environment Background Cubemap", static s => s.BackgroundCubemapAssetId, static (s, value) => s.BackgroundCubemapAssetId = value)
                .WithEditorKey(GetAssetEditorKey("dds")),
            "Background Cubemap");
        category.Property(
            "reflectionCubemap",
            CreateEnvironmentProperty(world, "Change Environment Reflection Cubemap", static s => s.SpecularEnvironmentCubemapAssetId, static (s, value) => s.SpecularEnvironmentCubemapAssetId = value)
                .WithEditorKey(GetAssetEditorKey("dds")),
            "Reflection Cubemap");
        category.Property(
            "ambientTint",
            CreateEnvironmentProperty(world, "Change Environment Ambient Tint", static s => s.AmbientColor, static (s, value) => s.AmbientColor = value)
                .WithEditorKey(InspectorEditorRegistry.ColorEditorKey),
            "Ambient Tint");
        category.Property(
            "ambientIntensity",
            CreateEnvironmentProperty(world, "Change Environment Ambient Intensity", static s => s.AmbientIntensity, static (s, value) => s.AmbientIntensity = value, NonNegative(0.05)),
            "Ambient Intensity");
        category.Property(
            "ambientSource",
            CreateEnvironmentProperty(world, "Change Environment Ambient Source", static s => s.AmbientSource, static (s, value) => s.AmbientSource = value),
            "Ambient Source");
        category.Property(
            "specularIntensity",
            CreateEnvironmentProperty(world, "Change Environment Specular Intensity", static s => s.SpecularIntensity, static (s, value) => s.SpecularIntensity = value, NonNegative(0.05)),
            "Specular Intensity");
        category.Property(
            "colorPipeline",
            CreateEnvironmentProperty(world, "Change Color Pipeline Mode", static s => s.ColorPipeline.Mode, static (s, value) => s.ColorPipeline.Mode = value),
            "Color Pipeline");
        category.Property(
            "tonemapper",
            CreateEnvironmentProperty(world, "Change Tonemapper", static s => s.ColorPipeline.Tonemapper, static (s, value) => s.ColorPipeline.Tonemapper = value),
            "Tonemapper");
        category.Property(
            "exposure",
            CreateEnvironmentProperty(world, "Change Exposure", static s => s.ColorPipeline.Exposure, static (s, value) => s.ColorPipeline.Exposure = value, NonNegative(0.1)),
            "Exposure");
        category.Property(
            "bloom",
            CreateEnvironmentProperty(world, "Toggle Bloom", static s => s.ColorPipeline.BloomEnabled, static (s, value) => s.ColorPipeline.BloomEnabled = value),
            "Bloom");
        category.Property(
            "bloomThreshold",
            CreateEnvironmentProperty(world, "Change Bloom Threshold", static s => s.ColorPipeline.BloomThreshold, static (s, value) => s.ColorPipeline.BloomThreshold = value, NonNegative(0.1)),
            "Bloom Threshold");
        category.Property(
            "bloomIntensity",
            CreateEnvironmentProperty(world, "Change Bloom Intensity", static s => s.ColorPipeline.BloomIntensity, static (s, value) => s.ColorPipeline.BloomIntensity = value, NonNegative(0.05)),
            "Bloom Intensity");
        category.Property(
            "bloomRadius",
            CreateEnvironmentProperty(world, "Change Bloom Radius", static s => s.ColorPipeline.BloomRadius, static (s, value) => s.ColorPipeline.BloomRadius = value, NonNegative(0.1)),
            "Bloom Radius");
        category.Property(
            "antiAliasing",
            CreateEnvironmentProperty(world, "Change Anti-Aliasing", static s => s.ColorPipeline.AntiAliasing, static (s, value) => s.ColorPipeline.AntiAliasing = value),
            "Anti-Aliasing");
        category.Property(
            "ssao",
            CreateEnvironmentProperty(world, "Toggle SSAO", static s => s.ColorPipeline.SsaoEnabled, static (s, value) => s.ColorPipeline.SsaoEnabled = value),
            "SSAO");
        category.Property(
            "ssaoRadius",
            CreateEnvironmentProperty(world, "Change SSAO Radius", static s => s.ColorPipeline.SsaoRadius, static (s, value) => s.ColorPipeline.SsaoRadius = value, NonNegative(0.1)),
            "SSAO Radius");
        category.Property(
            "ssaoIntensity",
            CreateEnvironmentProperty(world, "Change SSAO Intensity", static s => s.ColorPipeline.SsaoIntensity, static (s, value) => s.ColorPipeline.SsaoIntensity = value, NonNegative(0.1)),
            "SSAO Intensity");
        category.Property(
            "ssaoBias",
            CreateEnvironmentProperty(world, "Change SSAO Bias", static s => s.ColorPipeline.SsaoBias, static (s, value) => s.ColorPipeline.SsaoBias = value, NonNegative(0.01)),
            "SSAO Bias");

        WorldEnvironmentSettings settings = world.EnvironmentSettings;
        var rebuildButton = new MGButton(_window, _ =>
        {
            settings.MarkDirty();
            RebuildPropertyEditors();
        });
        rebuildButton.SetContent(new MGTextBlock(_window, "Rebuild Environment"));
        rebuildButton.PreferredWidth = 180;
        rebuildButton.HorizontalAlignment = HorizontalAlignment.Left;
        category.CustomRow("rebuild", rebuildButton);
    }

    private void AddWorldFogCategory(InspectorBuilder builder, World world)
    {
        InspectorNodeBuilder category = builder.Category("fog", "Fog");
        category.CustomRow(
            "description",
            CreateNote(_window, "Distance fog applied per pixel by the lit, PBR, skinned and unlit shaders. Colour is a display colour; start and end are in world units (Linear), density drives the exponential modes, and the height attenuation thins the fog above the given height. Max opacity bounds the fog amount."));

        category.Property(
            "mode",
            CreateEnvironmentProperty(world, "Change Fog Mode", static s => s.Fog.Mode, static (s, value) => s.Fog.Mode = value),
            "Mode");
        category.Property(
            "color",
            CreateEnvironmentProperty(world, "Change Fog Color", static s => s.Fog.Color, static (s, value) => s.Fog.Color = value)
                .WithEditorKey(InspectorEditorRegistry.ColorEditorKey),
            "Color");
        category.Property(
            "start",
            CreateEnvironmentProperty(world, "Change Fog Start", static s => s.Fog.Start, static (s, value) => s.Fog.Start = value, NonNegative(1.0)),
            "Start");
        category.Property(
            "end",
            CreateEnvironmentProperty(world, "Change Fog End", static s => s.Fog.End, static (s, value) => s.Fog.End = value, NonNegative(1.0)),
            "End");
        category.Property(
            "density",
            CreateEnvironmentProperty(world, "Change Fog Density", static s => s.Fog.Density, static (s, value) => s.Fog.Density = value, NonNegative(0.005)),
            "Density");
        category.Property(
            "heightAttenuation",
            CreateEnvironmentProperty(world, "Toggle Fog Height Attenuation", static s => s.Fog.HeightFalloffEnabled, static (s, value) => s.Fog.HeightFalloffEnabled = value),
            "Height Attenuation");
        category.Property(
            "height",
            CreateEnvironmentProperty(world, "Change Fog Height", static s => s.Fog.Height, static (s, value) => s.Fog.Height = value, new InspectorPropertyMetadata { Step = 0.5 }),
            "Height");
        category.Property(
            "heightFalloff",
            CreateEnvironmentProperty(world, "Change Fog Height Falloff", static s => s.Fog.HeightFalloff, static (s, value) => s.Fog.HeightFalloff = value, NonNegative(0.05)),
            "Height Falloff");
        category.Property(
            "maxOpacity",
            CreateEnvironmentProperty(world, "Change Fog Max Opacity", static s => s.Fog.MaxOpacity, static (s, value) => s.Fog.MaxOpacity = value, new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 1.0, Step = 0.05 }),
            "Max Opacity");
    }

    private void AddWorldDepthWarpCategory(InspectorBuilder builder, World world)
    {
        InspectorNodeBuilder category = builder.Category("depthWarp", "Depth Warp");
        category.CustomRow(
            "description",
            CreateNote(_window, "Render-only warp that flattens heights with the view depth: the height above the pivot is scaled by 1 - strength x depth, down to nothing at depth 1 / strength. Only the drawing changes, collisions and physics keep the real geometry. Particles, sprites, tilemaps, 3D lines and the sky are not warped."));

        category.Property(
            "enabled",
            CreateEnvironmentProperty(world, "Toggle Depth Warp", static s => s.DepthWarp.Enabled, static (s, value) => s.DepthWarp.Enabled = value),
            "Enabled");
        category.Property(
            "pivotHeight",
            CreateEnvironmentProperty(world, "Change Depth Warp Pivot Height", static s => s.DepthWarp.PivotHeight, static (s, value) => s.DepthWarp.PivotHeight = value, new InspectorPropertyMetadata { Step = 0.5 }),
            "Pivot Height");
        category.Property(
            "strength",
            CreateEnvironmentProperty(world, "Change Depth Warp Strength", static s => s.DepthWarp.Strength, static (s, value) => s.DepthWarp.Strength = value, NonNegative(0.001)),
            "Strength");
    }

    private void AddWorldShadowsCategory(InspectorBuilder builder, World world)
    {
        InspectorNodeBuilder category = builder.Category("shadows", "Directional Shadows (V1)");
        category.CustomRow(
            "description",
            CreateNote(_window, "These controls are serialized with the world and drive the shared forward directional shadow map for static and skinned receivers."));

        category.Property(
            "enabled",
            CreateEnvironmentProperty(world, "Toggle World Shadow Maps", static s => s.Shadows.Enabled, static (s, value) => s.Shadows.Enabled = value),
            "Enabled");
        category.Property(
            "resolution",
            CreateEnvironmentProperty(world, "Change Shadow Map Resolution", static s => s.Shadows.Resolution, static (s, value) => s.Shadows.Resolution = value)
                .WithEditorKey(ShadowResolutionEditorKey),
            "Resolution");
        category.Property(
            "depthBias",
            CreateEnvironmentProperty(world, "Change Shadow Depth Bias", static s => s.Shadows.DepthBias, static (s, value) => s.Shadows.DepthBias = value, NonNegative(0.0005)),
            "Depth Bias");
        category.Property(
            "normalBias",
            CreateEnvironmentProperty(world, "Change Shadow Normal Bias", static s => s.Shadows.NormalBias, static (s, value) => s.Shadows.NormalBias = value, NonNegative(0.001)),
            "Normal Bias");
        category.Property(
            "maxDistance",
            CreateEnvironmentProperty(world, "Change Shadow Max Distance", static s => s.Shadows.MaxDistance, static (s, value) => s.Shadows.MaxDistance = value, NonNegative(1.0)),
            "Max Distance");
        category.Property(
            "mode",
            CreateEnvironmentProperty(world, "Change Shadow Mode", static s => s.Shadows.Mode, static (s, value) => s.Shadows.Mode = value),
            "Mode");
        category.Property(
            "shadowColor",
            CreateEnvironmentProperty(world, "Change Shadow Color", static s => s.Shadows.ShadowColor, static (s, value) => s.Shadows.ShadowColor = value)
                .WithEditorKey(InspectorEditorRegistry.ColorEditorKey),
            "Shadow Color");
        category.Property(
            "filterRadius",
            CreateEnvironmentProperty(world, "Change Shadow Filter Radius", static s => s.Shadows.FilterRadius, static (s, value) => s.Shadows.FilterRadius = value, NonNegative(0.5)),
            "Filter Radius");
        category.Property(
            "filterTaps",
            CreateEnvironmentProperty(world, "Change Shadow Filter Taps", static s => s.Shadows.FilterTaps, static (s, value) => s.Shadows.FilterTaps = value)
                .WithEditorKey(ShadowFilterTapsEditorKey),
            "Filter Taps");
        category.Property(
            "fadeDistance",
            CreateEnvironmentProperty(world, "Change Shadow Fade Distance", static s => s.Shadows.FadeDistance, static (s, value) => s.Shadows.FadeDistance = value, NonNegative(1.0)),
            "Fade Distance");
        category.Property(
            "depthRange",
            CreateEnvironmentProperty(world, "Change Shadow Depth Range", static s => s.Shadows.DepthRange, static (s, value) => s.Shadows.DepthRange = value, NonNegative(1.0)),
            "Depth Range");
    }

    private void RefreshInspectorValues() => _componentInspector?.RefreshValues();

    /// <summary>
    /// The resolution problem of a script name, as the Script row shows it: false for an empty name or a name that
    /// resolves to a <see cref="GameplayProxy"/> type of the registered script assemblies; otherwise true and the
    /// message of the resolution (key, value, searched assemblies, hint).
    /// </summary>
    internal static bool TryGetScriptProblem(string scriptName, out string message)
        => TryGetScriptProblem(typeof(GameplayProxy), "script_class_name", scriptName, out message);

    internal static bool TryGetScriptProblem(Type baseType, string key, string scriptName, out string message)
    {
        message = string.Empty;
        if (string.IsNullOrWhiteSpace(scriptName))
        {
            return false;
        }

        return !ElementFactory.TryResolveScriptType(baseType, key, scriptName, out _, out message);
    }

    /// <summary>
    /// The entries of the Script list: the full names of the script classes of the registered assemblies, plus the
    /// current name when it is not among them. Never an empty entry.
    /// </summary>
    internal static List<string> GetScriptChoices(string currentName) => GetScriptChoices(typeof(GameplayProxy), currentName);

    internal static List<string> GetScriptChoices(Type baseType, string currentName)
    {
        var names = ElementFactory.GetScriptTypeNames(baseType);
        if (!string.IsNullOrWhiteSpace(currentName) && !names.Contains(currentName, StringComparer.Ordinal))
        {
            names.Insert(0, currentName);
        }

        return names;
    }

    private void ApplyScriptChange(string description, Func<string> getName, Action<string> setName, string newName)
    {
        string previousName = getName();
        if (string.Equals(previousName, newName, StringComparison.Ordinal))
        {
            return;
        }

        ExecuteHistoryCommand(
            description,
            () =>
            {
                setName(newName);
                RebuildPropertyEditors();
            },
            () =>
            {
                setName(previousName);
                RebuildPropertyEditors();
            });
    }

    private void ApplyWorldEnvironmentChange<T>(
        string description,
        Func<WorldEnvironmentSettings, T> getter,
        Action<WorldEnvironmentSettings, T> setter,
        T newValue)
    {
        ArgumentNullException.ThrowIfNull(getter);
        ArgumentNullException.ThrowIfNull(setter);

        if (_selectedWorld == null)
        {
            return;
        }

        var settings = _selectedWorld.EnvironmentSettings;
        var currentValue = getter(settings);
        if (EqualityComparer<T>.Default.Equals(currentValue, newValue))
        {
            return;
        }

        ExecuteHistoryCommand(
            description,
            () =>
            {
                setter(settings, newValue);
                settings.MarkDirty();
                RefreshInspectorValues();
            },
            () =>
            {
                setter(settings, currentValue);
                settings.MarkDirty();
                RefreshInspectorValues();
            });
    }

    private void ApplyEntityPolicyChange<T>(
        string description,
        Func<Entity, T> getter,
        Action<Entity, T> setter,
        T newValue)
    {
        ArgumentNullException.ThrowIfNull(getter);
        ArgumentNullException.ThrowIfNull(setter);

        if (_selectedEntity == null)
        {
            return;
        }

        Entity entity = _selectedEntity;
        T currentValue = getter(entity);
        if (EqualityComparer<T>.Default.Equals(currentValue, newValue))
        {
            return;
        }

        ExecuteHistoryCommand(
            description,
            () =>
            {
                setter(entity, newValue);
                RefreshInspectorValues();
            },
            () =>
            {
                setter(entity, currentValue);
                RefreshInspectorValues();
            });
    }

    internal void ShowAddComponentDialog()
    {
        if (_selectedEntity == null || _window.Desktop == null)
        {
            return;
        }

        //  Built at every opening: a script reload replaces the gameplay assembly's component types.
        var componentTypes = BuildAddableComponentTypes();
        var componentNames = componentTypes.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        if (componentNames.Count == 0)
        {
            return;
        }

        _ = new EditorListDialog<string>(_window, 360, 420, "Add Component", "Choose the type of component to add.", "Add",
            componentNames, name => name, null, name =>
            {
                if (!componentTypes.TryGetValue(name, out var componentType)
                    || Activator.CreateInstance(componentType) is not EntityComponent component)
                {
                    return false;
                }

                if (_selectedEntity != null)
                {
                    component.Name = EditorComponentNames.CreateUniqueName(_selectedEntity, component);
                }

                AddComponent(component);
                return true;
            });
    }

    private void AddComponent(EntityComponent component)
    {
        if (_selectedEntity == null)
        {
            return;
        }

        var entity = _selectedEntity;
        var selectedSceneComponent = _selectedComponent as SceneComponent;
        bool attachAsChild = selectedSceneComponent != null && component is SceneComponent;
        bool attachAsRoot = !attachAsChild && component is SceneComponent && entity.RootComponent == null;
        ComponentPlacement placement = attachAsChild ? ComponentPlacement.Child
            : attachAsRoot ? ComponentPlacement.Root
            : ComponentPlacement.List;

        if (attachAsChild && EditorSavedComponents.IsRefusedParent(selectedSceneComponent, out var savedParent, out string reason))
        {
            OfferToAddUnderSavedParent(entity, (SceneComponent)component, savedParent, reason);
            return;
        }

        EditorWorldOperations.AddComponent(
            HistoryContext.IsEmpty ? DefaultHistoryContext : HistoryContext,
            entity,
            component,
            placement,
            selectedSceneComponent,
            _selectedComponent,
            ApplyComponentMutationSelection);
    }

    private void OfferToAddUnderSavedParent(Entity entity, SceneComponent component, SceneComponent savedParent, string reason)
    {
        const string title = "Component not added";
        if (MessageBoxes == null)
        {
            Logs.WriteWarning($"{title}: {reason}");
            return;
        }

        if (savedParent == null)
        {
            MessageBoxes.ShowMessage(title, reason);
            return;
        }

        var context = HistoryContext.IsEmpty ? DefaultHistoryContext : HistoryContext;
        string addLabel = savedParent is StaticModelComponent ? "Add to Static Model" : "Add to parent";
        MessageBoxes.Show(title, $"{reason}\n\nAdd it to {EditorSavedComponents.Describe(savedParent)} instead?",
            [addLabel, "Cancel"], 0, 1, answer =>
            {
                // The answer comes frames later: the selection or the parent may be gone.
                if (answer != 0 || !ReferenceEquals(_selectedEntity, entity)
                    || !EditorWorldOperations.TryGetPlacement(entity, savedParent, out _, out _))
                {
                    return;
                }

                component.Name = EditorComponentNames.CreateUniqueName(entity, component);
                EditorWorldOperations.AddComponent(context, entity, component, ComponentPlacement.Child, savedParent,
                    _selectedComponent, ApplyComponentMutationSelection);
            });
    }

    private void ExecuteHistoryCommand(string description, Action execute, Action undo)
    {
        EditorHistoryService.Current.Execute(
            HistoryContext.IsEmpty ? DefaultHistoryContext : HistoryContext,
            new EditorDelegateCommand(description, execute, undo));
    }

    private void ApplyComponentMutationSelection(EntityComponent component)
    {
        _selectedComponent = component;
        RebuildComponentTree();
        SetSelectedComponent(component);
        SelectedComponentChanged?.Invoke(component);
    }

    /// <summary>
    /// The components the Add Component dialog offers, by display name: the concrete component types of the assemblies
    /// <see cref="ElementFactory"/> resolves names in (the non-collectible assemblies and the registered gameplay script
    /// assembly), with a public parameterless constructor and not marked <c>[Browsable(false)]</c>. Built at every call, so
    /// that a reloaded or unregistered script assembly is never offered.
    /// </summary>
    internal static IReadOnlyDictionary<string, Type> BuildAddableComponentTypes()
    {
        return ElementFactory.GetDerivedTypesFrom<EntityComponent>()
            .Where(type => type.GetConstructor(Type.EmptyTypes) != null
                && IsAddableComponentType(type))
            .Select(type => new
            {
                Type = type,
                Name = type.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? type.Name,
            })
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Type, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsAddableComponentType(Type type)
    {
        //  An unresolved component only stands for a component of unknown type found in a file (ADR-0119).
        //  A sub-mesh is generated by its Static Model; one added by hand draws nothing. It is still loaded and saved.
        return type != typeof(UnresolvedComponent)
               && type != typeof(StaticModelSubMeshComponent)
               && type.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false;
    }

    private static string GetDisplayName(EntityComponent component)
    {
        return component.GetType().GetCustomAttribute<DisplayNameAttribute>()?.DisplayName
            ?? component.GetType().Name;
    }

    /// <summary>Display name of the component type, followed by the instance name when it says something more.</summary>
    internal static string GetComponentLabel(EntityComponent component)
    {
        var displayName = GetDisplayName(component);
        var instanceName = component.Name?.Trim();

        if (string.IsNullOrWhiteSpace(instanceName)
            || string.Equals(instanceName, displayName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(instanceName, component.GetType().Name, StringComparison.OrdinalIgnoreCase)
            || instanceName.StartsWith("Object ", StringComparison.OrdinalIgnoreCase))
        {
            return displayName;
        }

        return $"{displayName} [{instanceName}]";
    }

    private static string DescribeEntity(Entity entity)
    {
        return entity == null
            ? "<null>"
            : $"'{entity.Name}'";
    }

    private static string DescribeWorld(World world)
    {
        return world == null
            ? "<null>"
            : $"'{world.Name}'";
    }

    private static string DescribeComponent(EntityComponent component)
    {
        if (component == null)
        {
            return "<null>";
        }

        return $"'{GetComponentLabel(component)}' owner={DescribeEntity(component.Owner)}";
    }

    private static void Trace(string message)
    {
        Logs.WriteTrace($"[EntityDetails] {message}");
    }
}