using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Design;
using CasaEngine.Editor.Diagnostics;
using CasaEngine.Editor.History;
using CasaEngine.Editor.ContentBrowser;
using CasaEngine.Editor.ContentBrowser.Controls;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.ContentBrowser.Views;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Dependencies;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI.Backend.MonoGame;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Core.UI.DragDrop;
using MGUI.Core.UI.Text;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Thickness = MonoGame.Extended.Thickness;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;
using FormsClipboard = System.Windows.Forms.Clipboard;
using FormsDialogResult = System.Windows.Forms.DialogResult;
using FormsOpenFileDialog = System.Windows.Forms.OpenFileDialog;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// A two-pane content browser panel.
/// Left pane  : folder tree  (<see cref="MGTreeView"/>).
/// Right pane : content view (<see cref="IContentView"/>).
/// The data model is <see cref="ContentItem"/> (file-system based) and the
/// tree is populated by <see cref="FileSystemScanner"/>.
/// </summary>
public class ContentBrowserPanel
{
    private const int ToolTipMaxWidth = 480;
    private const int ToolTipMaxHeight = 600;

    private static readonly Color ToolbarBackgroundColor = EditorThemePalette.ToolbarBackground;
    private static readonly Color TreeBackgroundColor = EditorThemePalette.TreeBackground;
    private static readonly Color ContentBackgroundColor = EditorThemePalette.ContentBackground;
    private static readonly Color PanelBorderColor = EditorThemePalette.PanelBorder;

    private sealed class ContextMenuExtension
    {
        public string Label { get; }
        public Action<ContentItem> Action { get; }

        public ContextMenuExtension(string label, Action<ContentItem> action)
        {
            Label = label;
            Action = action;
        }
    }

    private sealed class ContentBrowserViewState
    {
        public ContentBrowserViewState(string folderPath, IReadOnlyList<string> selectionPaths)
        {
            FolderPath = folderPath;
            SelectionPaths = selectionPaths;
        }

        public string FolderPath { get; }

        public IReadOnlyList<string> SelectionPaths { get; }
    }

    private sealed class GridItemDropTargetRegistration
    {
    }

    private sealed class ItemToolTipBinding
    {
        public ItemToolTipBinding(
            MGToolTip toolTip,
            MGContentPresenter previewPresenter,
            MGTextBlock nameText,
            MGTextBlock typeText,
            MGTextBlock pathText,
            MGTextBlock sizeText,
            MGTextBlock dimensionsText,
            MGTextBlock modifiedText)
        {
            ToolTip = toolTip;
            PreviewPresenter = previewPresenter;
            NameText = nameText;
            TypeText = typeText;
            PathText = pathText;
            SizeText = sizeText;
            DimensionsText = dimensionsText;
            ModifiedText = modifiedText;
        }

        public MGToolTip ToolTip { get; }

        public MGContentPresenter PreviewPresenter { get; }

        public MGImage PreviewImage { get; set; }

        public bool IsTexture { get; set; }

        public MGTextBlock NameText { get; }

        public MGTextBlock TypeText { get; }

        public MGTextBlock PathText { get; }

        public MGTextBlock SizeText { get; }

        public MGTextBlock DimensionsText { get; }

        public MGTextBlock ModifiedText { get; }

        public string RegisteredPreviewPath { get; set; }

        public string RegisteredDimensionPath { get; set; }
    }

    internal sealed class ExecutedContentBrowserCommand : IRefusableEditorCommand
    {
        private readonly FileOperationService _fileOperationService;
        private readonly ReversibleFileOperation _operation;
        private readonly Action _applyExecuteViewState;
        private readonly Action _applyUndoViewState;
        private bool _isInitialized;
        // A composite or a transaction runs Undo without reading the answer: a redo after a refused undo must not touch any file.
        private bool _isApplied = true;

        public ExecutedContentBrowserCommand(
            string description,
            FileOperationService fileOperationService,
            ReversibleFileOperation operation,
            Action applyExecuteViewState,
            Action applyUndoViewState)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(description);
            ArgumentNullException.ThrowIfNull(fileOperationService);
            ArgumentNullException.ThrowIfNull(operation);
            ArgumentNullException.ThrowIfNull(applyExecuteViewState);
            ArgumentNullException.ThrowIfNull(applyUndoViewState);

            Description = description;
            _fileOperationService = fileOperationService;
            _operation = operation;
            _applyExecuteViewState = applyExecuteViewState;
            _applyUndoViewState = applyUndoViewState;
        }

        public string Description { get; }

        public string PermanentRefusal { get; private set; }

        public void Execute()
        {
            if (!_isInitialized)
            {
                _isInitialized = true;
                _applyExecuteViewState();
                return;
            }

            TryRedo(out _);
        }

        public void Undo() => TryUndo(out _);

        public bool TryRedo(out string refusal)
        {
            refusal = null;
            PermanentRefusal = null;
            if (_isApplied)
            {
                return true;
            }

            if (!Run(_operation.Redo, out refusal))
            {
                return false;
            }

            _isApplied = true;
            _applyExecuteViewState();
            return true;
        }

        public bool TryUndo(out string refusal)
        {
            refusal = null;
            PermanentRefusal = null;
            if (!_isApplied)
            {
                return true;
            }

            if (!Run(_operation.Undo, out refusal))
            {
                return false;
            }

            _isApplied = false;
            _applyUndoViewState();
            return true;
        }

        // What the operation reports while it runs is the reason of its refusal.
        private bool Run(Func<FileOperationService, bool> step, out string refusal)
        {
            string reported = null;
            void Keep(string message) => reported = message;
            _fileOperationService.ErrorOccurred += Keep;
            try
            {
                bool done = step(_fileOperationService);
                refusal = done ? null : reported;
                PermanentRefusal = !done && _fileOperationService.IsRefusedForGood ? reported : null;
                return done;
            }
            finally
            {
                _fileOperationService.ErrorOccurred -= Keep;
            }
        }
    }

    private readonly FileOperationService _fileOperationService = new();
    private readonly ThumbnailCache _thumbnailCache;
    private readonly CasaDesktopRuntime _runtime;
    private readonly List<string> _externalDropPaths = new();
    private readonly ConditionalWeakTable<MGElement, ContentItem> _externalDropTargetFolders = new();
    private readonly ConditionalWeakTable<MGElement, GridItemDropTargetRegistration> _gridItemDropTargetRegistrations = new();
    private readonly ConditionalWeakTable<MGElement, ItemToolTipBinding> _itemToolTipBindings = new();
    private readonly Dictionary<string, List<ItemToolTipBinding>> _tooltipPreviewBindings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<MGTextBlock>> _tooltipDimensionTexts = new(StringComparer.OrdinalIgnoreCase);
    private int _thumbnailTreeWalks;
    private string _pendingOperationError = string.Empty;
    private string _pendingOperationWarning = string.Empty;
    private readonly ContentContextMenu _contextMenu;
    private readonly InlineRenameOverlay _inlineRenameOverlay;
    private string _pendingCurrentFolderPath;
    private List<string> _pendingSelectionPaths;
    private readonly List<string> _clipboardPaths = new();
    private bool _clipboardMoveOperation;
    private readonly Dictionary<ContentItemType, List<ContextMenuExtension>> _contextMenuExtensions = new();
    private bool _pluginAssetTypesChanged;

    /// <summary>Raised when a file is selected (single click).</summary>
    public event Action<ContentItem> FileSelected;
    /// <summary>Raised when a file is opened (double-click).</summary>
    public event Action<ContentItem> FileOpened;
    /// <summary>Raised when a file or folder is deleted.</summary>
    public event Action<ContentItem> FileDeleted;
    /// <summary>Raised when a file or folder is renamed (item, old name).</summary>
    public event Action<ContentItem, string> FileRenamed;
    /// <summary>Raised when a file or folder is moved (item, old parent).</summary>
    public event Action<ContentItem, ContentItem> FileMoved;
    /// <summary>Raised when the selection set changes.</summary>
    public event Action<IReadOnlyList<ContentItem>> SelectionChanged;

    private readonly MGWindow _window;
    private readonly EditorMessageBoxes _messageBoxes;
    private AssetDeletionPrompt _deletionPrompt;
    private AssetUsersLookup _usersLookup;

    /// <summary>The dependency search asked before a deletion; without one the question stays the plain one.</summary>
    internal AssetDependencySearch AssetSearch { get; set; }

    /// <summary>The modified documents, which a search does not see.</summary>
    internal Func<IReadOnlyList<string>> UnsavedDocuments { get; set; }

    public ContentBrowserConfig Config { get; }

    public ContentBrowserEvents Events { get; } = new();

    // UI controls
    private MGTreeView _treeView = null!;
    private MGContentPresenter _contentViewHost = null!;
    private MGComboBox<string> _viewModeComboBox = null!;
    private MGStackPanel _breadcrumbBar = null!;
    private MGTextBox _searchBox = null!;
    private MGButton _btnBack = null!;
    private MGButton _btnForward = null!;
    private MGButton _btnParent = null!;
    private GridView _gridView = null!;
    private DetailView _detailView = null!;
    private IContentView _activeContentView = null!;
    private IReadOnlyList<ContentItem> _visibleItems = Array.Empty<ContentItem>();

    // Data model
    private ContentItem _rootItem;
    private ContentItem _currentFolder;

    /// <summary>Maps each tree-view item → ContentItem (folder).</summary>
    private readonly Dictionary<MGTreeViewItem, ContentItem> _itemToFolder = new();

    // The row under the last right click in the tree, until the menu of the tree has opened.
    private MGTreeViewItem _rightClickedTreeItem;

    // Navigation history
    private readonly Stack<ContentItem> _backHistory = new();
    private readonly Stack<ContentItem> _forwardHistory = new();

    // Search filter
    private string _searchFilter = string.Empty;

    private static readonly MGSolidFillBrush DropHighlightBrush = new(EditorThemePalette.DropHighlight);


    /// <summary>Drops what the file operations remember for the history entries; to call when the history is cleared.</summary>
    public void ForgetHistoryState() => _fileOperationService.ForgetTakenPaths();

    public ContentBrowserPanel(MGWindow window)
        : this(window, null, null)
    {
    }

    public ContentBrowserPanel(MGWindow window, ContentBrowserConfig config)
        : this(window, config, null, null)
    {
    }

    internal ContentBrowserPanel(MGWindow window, HostedEditorGameAdapter editorRuntime, EditorMessageBoxes messageBoxes)
        : this(window, null, editorRuntime, messageBoxes)
    {
    }

    /// <param name="messageBoxes">The editor's shared message box queue (ADR-0041); null gives this panel a queue of its own.</param>
    internal ContentBrowserPanel(MGWindow window, ContentBrowserConfig config, HostedEditorGameAdapter editorRuntime, EditorMessageBoxes messageBoxes)
    {
        _window = window;
        _messageBoxes = messageBoxes ?? new EditorMessageBoxes(window.Desktop);
        Config = config ?? new ContentBrowserConfig();
        if (window.Desktop.Runtime is not CasaDesktopRuntime runtime)
        {
            throw new InvalidOperationException($"{nameof(ContentBrowserPanel)} requires the CasaEngine MGUI backend runtime.");
        }

        _runtime = runtime;
        List<IAssetThumbnailRenderer> assetThumbnailRenderers = null;
        if (editorRuntime != null)
        {
            assetThumbnailRenderers =
            [
                new ParticleSceneThumbnailRenderer(runtime.GraphicsDevice, Config.ThumbnailSize, editorRuntime),
                new SpriteSceneThumbnailRenderer(runtime.GraphicsDevice, Config.ThumbnailSize, editorRuntime),
            ];
        }

        _thumbnailCache = new ThumbnailCache(
            runtime.GraphicsDevice,
            Config.ThumbnailSize,
            500,
            assetThumbnailRenderers);
        ConfigureThumbnailCacheInteractions(_thumbnailCache);
        _contextMenu = new ContentContextMenu(window);
        _inlineRenameOverlay = new InlineRenameOverlay(window)
        {
            Refused = reason => _messageBoxes.ShowMessage("Content Browser", reason),
        };
        _fileOperationService.ErrorOccurred += OnFileOperationError;
        _fileOperationService.WarningOccurred += OnFileOperationWarning;
        _runtime.EndUpdate += OnRuntimeEndUpdate;
    }

    /// <summary>
    /// Builds and returns the root MGUI element for this panel.
    /// Intended to be used as a <c>DockPanelNode.ContentFactory</c> result.
    /// </summary>
    public MGElement CreateContent()
    {
        // Toolbar row
        var toolbar = WrapPanelSurface(BuildToolbar(), ToolbarBackgroundColor, new Thickness(6, 4, 6, 4));

        // Tree view (left pane)
        _treeView = new MGTreeView(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _treeView.SelectionChanged += OnFolderSelectionChanged;
        _treeView.KeyboardHandler.Pressed += OnTreeViewKeyPressed;
        _treeView.ItemRightClicked += (_, item) => _rightClickedTreeItem = item;
        _treeView.MouseHandler.RMBReleasedInside += OnTreeViewRightClick;

        var treePane = WrapPanelSurface(_treeView, TreeBackgroundColor);

        // Content views (right pane)
        _gridView = new GridView(_window, Config.ThumbnailSize, GetGridItemPreviewTexture, ConfigureGridItemElement);
        _detailView = new DetailView(_window, GetIconForType, ConfigureDetailItemElement);

        BindContentViewEvents(_gridView);
        BindContentViewEvents(_detailView);
        ConfigureContentViewInteractions(_gridView.RootElement);
        ConfigureContentViewInteractions(_detailView.ListView);

        _activeContentView = Config.DefaultViewMode == ContentViewMode.Detail ? _detailView : _gridView;
        _contentViewHost = new MGContentPresenter(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _contentViewHost.SetContent(_activeContentView.RootElement);
        var contentPane = WrapPanelSurface(_contentViewHost, ContentBackgroundColor);

        // Grid: [tree | splitter | list]
        var splitter = new MGGridSplitter(_window);
        var contentGrid = new MGGrid(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        contentGrid.AddRow(GridLength.CreateWeightedLength(1));
        contentGrid.AddColumn(GridLength.CreateWeightedLength(1));
        contentGrid.AddColumn(GridLength.CreatePixelLength(splitter.Size));
        contentGrid.AddColumn(GridLength.CreateWeightedLength(2));

        contentGrid.TryAddChild(0, 0, treePane);
        contentGrid.TryAddChild(0, 1, splitter);
        contentGrid.TryAddChild(0, 2, contentPane);

        // Outer dock: toolbar on top, content fills
        var outerPanel = new MGDockPanel(_window);
        outerPanel.TryAddChild(toolbar, Dock.Top);
        outerPanel.TryAddChild(contentGrid, Dock.Top); // last child fills

        EditorAssetCatalogService.AssetAdded += OnAssetAdded;
        EditorAssetCatalogService.AssetRemoved += OnAssetRemoved;
        EditorAssetCatalogService.AssetRenamed += OnAssetRenamed;
        EditorAssetCatalogService.AssetCleared += OnAssetCleared;
        EditorProjectAuthoringService.ProjectLoaded += OnProjectLoaded;
        EditorExtensionRegistries.Current.AssetTypes.Changed += () => _pluginAssetTypesChanged = true;

        // Initial population
        RebuildTree();

        return outerPanel;
    }

    /// <summary>Forces a complete rescan from disk.</summary>
    public void Refresh()
    {
        RebuildTree();
    }

    public void InvalidateThumbnail(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return;
        }

        _thumbnailCache.Invalidate(fullPath);
        if (_rootItem == null)
        {
            return;
        }

        var item = FindItemInTree(fullPath);
        if (item == null)
        {
            return;
        }

        item.Thumbnail = null;
        _gridView?.RefreshItemPresentation(item);
    }

    public IReadOnlyList<string> GetAutomationStateSnapshot()
    {
        var result = new List<string>(8)
        {
            $"Root: {_rootItem?.FullPath ?? "<none>"}",
            $"Current folder: {_currentFolder?.FullPath ?? "<none>"}",
            $"View mode: {(_activeContentView == _detailView ? "Details" : "Grid")}",
            $"Thumbnail cache entries: {_thumbnailCache.EntryCount}",
        };

        int currentFolderItemCount = _currentFolder?.Children.Count ?? 0;
        int particleThumbnailCount = 0;
        int loadedParticleThumbnailCount = 0;
        int spriteThumbnailCount = 0;
        int loadedSpriteThumbnailCount = 0;
        if (_currentFolder != null)
        {
            foreach (var item in _currentFolder.Children)
            {
                if (item.Type == ContentItemType.Particle)
                {
                    particleThumbnailCount++;
                    var particleThumbnail = _thumbnailCache.GetOrRequest(item, GetIconForType(item.Type));
                    if (particleThumbnail.IsLoaded && particleThumbnail.Texture != null)
                    {
                        loadedParticleThumbnailCount++;
                    }

                    continue;
                }

                if (item.Type != ContentItemType.Sprite)
                {
                    continue;
                }

                spriteThumbnailCount++;
                var spriteThumbnail = _thumbnailCache.GetOrRequest(item, GetIconForType(item.Type));
                if (spriteThumbnail.IsLoaded && spriteThumbnail.Texture != null)
                {
                    loadedSpriteThumbnailCount++;
                }
            }
        }

        result.Add($"Current folder items: {currentFolderItemCount}");
        result.Add($"Particle thumbnails: {loadedParticleThumbnailCount}/{particleThumbnailCount} loaded");
        result.Add($"Sprite thumbnails: {loadedSpriteThumbnailCount}/{spriteThumbnailCount} loaded");
        var gridState = _gridView.GetAutomationStateSnapshot();
        for (int index = 0; index < gridState.Count; index++)
        {
            result.Add(gridState[index]);
        }
        return result;
    }

    public bool TryApplyAutomationScrollTarget(string target)
    {
        if (_activeContentView != _gridView)
        {
            return false;
        }

        return _gridView.TryApplyAutomationScrollTarget(target);
    }

    public string GetPerformanceDiagnosticContext()
    {
        var activeView = _activeContentView == _detailView
            ? "Detail"
            : _activeContentView == _gridView
                ? "Grid"
                : "None";
        return $"cbView={activeView} cbItems={_currentFolder?.Children.Count ?? 0} cbTreeFolders={_itemToFolder.Count} cbSearchLength={_searchFilter.Length} cbThumbs={_thumbnailCache.EntryCount}";
    }

    /// <summary>Records in the history an asset file just created with its catalog entry, and selects it.</summary>
    public void RecordCreatedAsset(string description, string filePath, Guid assetId)
    {
        var undoViewState = CaptureViewState();
        var operation = _fileOperationService.CreateAssetOperation(filePath, assetId);
        var executeViewState = CreateViewState(Path.GetDirectoryName(filePath), operation.SelectionAfterExecute);
        ExecuteHistoryOperation(description, operation, executeViewState, undoViewState);
    }

    public void RegisterContextMenuExtension(ContentItemType type, string label, Action<ContentItem> action)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new ArgumentException("A context menu extension label is required.", nameof(label));
        }

        if (action == null)
        {
            throw new ArgumentNullException(nameof(action));
        }

        if (!_contextMenuExtensions.TryGetValue(type, out var extensions))
        {
            extensions = new List<ContextMenuExtension>();
            _contextMenuExtensions[type] = extensions;
        }

        extensions.Add(new ContextMenuExtension(label, action));
    }

    public void Update()
    {
        _thumbnailCache.Update();

        if (_fileOperationService.ConsumePendingExternalChanges())
        {
            _thumbnailCache.InvalidateAll();
            RebuildTree();
        }

        if (_pluginAssetTypesChanged)
        {
            _pluginAssetTypesChanged = false;
            RefreshItemTypes(_rootItem);
            RefreshAssetList();
        }

        _deletionPrompt?.Update();
        _usersLookup?.Update();

        if (!string.IsNullOrEmpty(_pendingOperationError))
        {
            _messageBoxes.ShowMessage("Content Browser", _pendingOperationError);
            _pendingOperationError = string.Empty;
        }

        if (!string.IsNullOrEmpty(_pendingOperationWarning))
        {
            _messageBoxes.ShowMessage("Content Browser", _pendingOperationWarning);
            _pendingOperationWarning = string.Empty;
        }
    }

    private static void RefreshItemTypes(ContentItem folder)
    {
        if (folder == null)
        {
            return;
        }

        foreach (var child in folder.Children)
        {
            child.RefreshType();
            RefreshItemTypes(child);
        }
    }

    /// <summary>Navigates to the given folder, updating history.</summary>
    public void NavigateTo(ContentItem folder)
    {
        if (folder == null || !folder.IsDirectory)
        {
            return;
        }

        if (_currentFolder != null && _currentFolder != folder)
        {
            _backHistory.Push(_currentFolder);
            _forwardHistory.Clear();
        }

        _currentFolder = folder;
        UpdateBreadcrumb();
        RefreshAssetList();
        UpdateNavButtons();

        // Try to select matching tree node
        SelectTreeNode(folder);
    }

    public bool TryNavigateToFolderPath(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return false;
        }

        string normalizedFolderPath = Path.GetFullPath(folderPath);
        if (_rootItem == null)
        {
            _pendingCurrentFolderPath = normalizedFolderPath;
            RebuildTree();
        }

        if (_rootItem == null)
        {
            return false;
        }

        ContentItem folder = FindFolder(_rootItem, normalizedFolderPath);
        if (folder == null)
        {
            _pendingCurrentFolderPath = normalizedFolderPath;
            RebuildTree();

            folder = _currentFolder;
            if (folder == null || !string.Equals(folder.FullPath, normalizedFolderPath, StringComparison.OrdinalIgnoreCase))
            {
                folder = FindFolder(_rootItem, normalizedFolderPath);
            }
        }

        if (folder == null)
        {
            return false;
        }

        NavigateTo(folder);
        return true;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Toolbar
    // ─────────────────────────────────────────────────────────────────────────

    private MGElement BuildToolbar()
    {
        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Margin = new Thickness(4, 2, 4, 2),
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // ◄ Back
        _btnBack = MakeIconButton(EditorIcons.Undo, "Back", GoBack);
        toolbar.TryAddChild(_btnBack);

        // ► Forward
        _btnForward = MakeIconButton(EditorIcons.Redo, "Forward", GoForward);
        toolbar.TryAddChild(_btnForward);

        // ↑ Parent
        _btnParent = MakeIconButton(EditorIcons.FolderOpen, "Parent folder", GoUp);
        toolbar.TryAddChild(_btnParent);

        // Refresh
        toolbar.TryAddChild(MakeIconButton(EditorIcons.RefreshCw, "Refresh", () => Refresh()));

        // ── Separator ──
        toolbar.TryAddChild(new MGSeparator(_window, Orientation.Vertical)
        {
            Margin = new Thickness(4, 0, 4, 0),
            PreferredHeight = 20,
        });

        // ── Breadcrumb ──
        _breadcrumbBar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        toolbar.TryAddChild(_breadcrumbBar);

        // ── Spacer (push search to the right) ──
        toolbar.TryAddChild(new MGTextBlock(_window, string.Empty)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinWidth = 20,
        });

        // ── Search box ──
        _searchBox = new MGTextBox(_window, CharacterLimit: 200)
        {
            PlaceholderText = "Search...",
            MinWidth = 140,
            MaxWidth = 250,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _searchBox.TextChanged += OnSearchTextChanged;

        // Search icon + box
        if (EditorIcons.Search != null)
        {
            toolbar.TryAddChild(new MGImage(_window, EditorIcons.AsImage(EditorIcons.Search)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 16, PreferredHeight = 16,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        toolbar.TryAddChild(_searchBox);

        toolbar.TryAddChild(new MGSeparator(_window, Orientation.Vertical)
        {
            Margin = new Thickness(4, 0, 4, 0),
            PreferredHeight = 20,
        });

        _viewModeComboBox = new MGComboBox<string>(_window)
        {
            MinWidth = 110,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _viewModeComboBox.SetItemsSource(new[] { "Grid", "Details" });
        _viewModeComboBox.SelectedItem = Config.DefaultViewMode == ContentViewMode.Detail ? "Details" : "Grid";
        _viewModeComboBox.SelectedItemChanged += OnViewModeChanged;
        toolbar.TryAddChild(_viewModeComboBox);

        return toolbar;
    }

    private void BindContentViewEvents(IContentView view)
    {
        view.SelectionChanged += items => OnContentViewSelectionChanged(view, items);
        view.FileDoubleClicked += item =>
        {
            if (view == _activeContentView)
            {
                FileOpened?.Invoke(item);
                Events.RaiseFileOpened(item);
            }
        };
        view.DirectoryDoubleClicked += item =>
        {
            if (view == _activeContentView)
            {
                NavigateTo(item);
            }
        };
    }

    private void ConfigureThumbnailCacheInteractions(ThumbnailCache cache)
    {
        cache.ThumbnailReady += OnThumbnailReady;
        cache.ThumbnailFailed += OnThumbnailFailed;
        cache.ThumbnailEvicted += OnThumbnailEvicted;
        cache.ThumbnailsCleared += OnThumbnailsCleared;
    }

    private void ConfigureContentViewInteractions(MGElement element)
    {
        element.AllowDrop = true;
        element.DragEnter += OnAssetListDragEnter;
        element.DragOver += OnAssetListDragOver;
        element.DragLeave += OnAssetListDragLeave;
        element.Drop += OnAssetListDrop;
        element.KeyboardHandler.Pressed += OnAssetListKeyPressed;
        element.MouseHandler.DragStart += OnAssetListDragStart;
        element.MouseHandler.RMBReleasedInside += OnAssetListRightClick;
    }

    private void OnViewModeChanged(object sender, MGUI.Shared.Helpers.EventArgs<string> e)
    {
        if (string.Equals(e.NewValue, "Details", StringComparison.Ordinal))
        {
            SetActiveContentView(_detailView);
            return;
        }

        SetActiveContentView(_gridView);
    }

    private void SetActiveContentView(IContentView view)
    {
        if (_contentViewHost == null || _activeContentView == view)
        {
            return;
        }

        var previousSelection = GetSelectedItems();
        view.SetItems(_visibleItems);
        _activeContentView = view;
        _contentViewHost.SetContent(view.RootElement);
        view.RestoreSelection(previousSelection);
    }

    private void OnContentViewSelectionChanged(IContentView view, IReadOnlyList<ContentItem> selectedItems)
    {
        if (view != _activeContentView)
        {
            return;
        }

        var selected = selectedItems.Count > 0 ? selectedItems[0] : null;
        if (selected != null && !selected.IsDirectory)
        {
            FileSelected?.Invoke(selected);
            Events.RaiseFileSelected(selected);
        }

        SelectionChanged?.Invoke(selectedItems);
        Events.RaiseSelectionChanged(selectedItems);
    }

    private MGButton MakeIconButton(Texture2D icon, string tooltip, Action action)
    {
        var btn = new MGButton(_window, _ => action())
        {
            Padding = new Thickness(2, 2, 2, 2),
        };

        if (icon != null)
        {
            btn.SetContent(new MGImage(_window, EditorIcons.AsImage(icon)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 18,
                PreferredHeight = 18,
            });
        }
        else
        {
            btn.SetContent(new MGTextBlock(_window, tooltip));
        }

        var toolTip = new MGToolTip(_window, btn, 0, 0);
        toolTip.SetContent(new MGTextBlock(_window, tooltip));
        btn.ToolTip = toolTip;
        return btn;
    }

    private void UpdateBreadcrumb()
    {
        _breadcrumbBar.TryRemoveAll();

        if (_currentFolder == null || _rootItem == null)
        {
            return;
        }

        // Build path segments from root → current
        var segments = new List<ContentItem>();
        var node = _currentFolder;
        while (node != null)
        {
            segments.Add(node);
            node = node.Parent;
        }
        segments.Reverse();

        for (var i = 0; i < segments.Count; i++)
        {
            var seg = segments[i];

            if (i > 0)
            {
                _breadcrumbBar.TryAddChild(new MGTextBlock(_window, ">")
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0, 2, 0),
                });
            }

            var breadcrumbBtn = new MGButton(_window, _ => NavigateTo(seg))
            {
                Padding = new Thickness(4, 1, 4, 1),
            };
            RegisterExternalDropTarget(seg, breadcrumbBtn);
            breadcrumbBtn.SetContent(new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(seg.Name))
            {
                VerticalAlignment = VerticalAlignment.Center,
            });
            _breadcrumbBar.TryAddChild(breadcrumbBtn);
        }
    }

    private void GoBack()
    {
        if (_backHistory.Count == 0)
        {
            return;
        }

        if (_currentFolder != null)
        {
            _forwardHistory.Push(_currentFolder);
        }

        _currentFolder = _backHistory.Pop();
        UpdateBreadcrumb();
        RefreshAssetList();
        UpdateNavButtons();
        SelectTreeNode(_currentFolder);
    }

    private void GoForward()
    {
        if (_forwardHistory.Count == 0)
        {
            return;
        }

        if (_currentFolder != null)
        {
            _backHistory.Push(_currentFolder);
        }

        _currentFolder = _forwardHistory.Pop();
        UpdateBreadcrumb();
        RefreshAssetList();
        UpdateNavButtons();
        SelectTreeNode(_currentFolder);
    }

    private void GoUp()
    {
        if (_currentFolder?.Parent == null)
        {
            return;
        }

        NavigateTo(_currentFolder.Parent);
    }

    private void UpdateNavButtons()
    {
        _btnBack.IsEnabled = _backHistory.Count > 0;
        _btnForward.IsEnabled = _forwardHistory.Count > 0;
        _btnParent.IsEnabled = _currentFolder?.Parent != null;
    }
    
    private void ConfigureGridItemElement(ContentItem item, MGElement element)
    {
        ConfigureItemToolTip(item, element);
        element.OverlayBrush = null;
        element.AllowDrop = item.IsDirectory;
        RegisterExternalDropTarget(item, element);
        EnsureGridItemDropTargetHandlers(element);
    }

    private void EnsureGridItemDropTargetHandlers(MGElement element)
    {
        if (_gridItemDropTargetRegistrations.TryGetValue(element, out _))
        {
            return;
        }

        element.DragEnter += OnGridItemDropTargetDragEnter;
        element.DragOver += OnGridItemDropTargetDragOver;
        element.DragLeave += OnGridItemDropTargetDragLeave;
        element.Drop += OnGridItemDropTargetDrop;
        _gridItemDropTargetRegistrations.Add(element, new GridItemDropTargetRegistration());
    }

    private void ConfigureDetailItemElement(ContentItem item, MGElement element)
    {
        ConfigureItemToolTip(item, element);
        RegisterExternalDropTarget(item, element);
    }

    private Texture2D GetGridItemPreviewTexture(ContentItem item)
    {
        var placeholder = GetIconForType(item.Type);
        var cached = _thumbnailCache.GetOrRequest(item, placeholder);
        if (cached.IsLoaded && cached.Texture != null)
        {
            item.Thumbnail = cached.Texture;
            return cached.Texture;
        }

        return item.Thumbnail ?? placeholder;
    }

    /// <summary>Returns the best icon <see cref="Texture2D"/> for the given type.</summary>
    private Texture2D GetIconForType(ContentItemType type) => ContentItemDisplay.GetIcon(Config, type);
    
    private void OnTreeViewRightClick(object sender, BaseMouseReleasedEventArgs e)
    {
        // The row raises its own event first: every command of the menu then aims at that folder. A click beside the rows
        // aims at the current folder.
        var folder = _rightClickedTreeItem != null && _itemToFolder.TryGetValue(_rightClickedTreeItem, out var clicked)
            ? clicked
            : _currentFolder;
        _rightClickedTreeItem = null;

        var menu = _contextMenu.CreateTreeMenu(
            folder,
            HasClipboardItems,
            () => NavigateTo(folder),
            () => CreateNewFolder(folder),
            () => OnRenameItemRequested(folder),
            // The clicked folder alone: the selection of the grid belongs to the grid.
            () => SetClipboardItems(new[] { folder }, false),
            () => SetClipboardItems(new[] { folder }, true),
            () => OnCopyPathRequested(folder),
            () => PasteIntoFolder(folder),
            () => OnDeleteItemRequested(folder));
        AppendPluginAssetCreation(menu, folder);
        _treeView.GetDesktop().TryOpenContextMenu(menu, e.Position);
    }

    private void OnAssetListRightClick(object sender, BaseMouseReleasedEventArgs e)
    {
        //  The grid view selects its card itself; the details view has to select the row under the pointer
        var selected = _activeContentView == _detailView ? _detailView.SelectRowAt(e.Position) : GetSelectedItem();

        var reimport = selected == null || selected.IsDirectory || ReimportHost == null
            ? null
            : ModelReimportTarget.Find(selected.FullPath);

        var menu = _contextMenu.CreateContentMenu(
            selected,
            HasClipboardItems,
            OnNewFolderRequested,
            OnImportRequested,
            Refresh,
            OnPasteRequested,
            selected == null ? null : () => OnOpenItemRequested(selected),
            selected == null ? null : () => OnRenameItemRequested(selected),
            selected == null ? null : () => OnDuplicateRequested(selected),
            selected == null ? null : () => OnCopyRequested(selected),
            selected == null ? null : () => OnCutRequested(selected),
            selected == null ? null : () => OnCopyPathRequested(selected),
            selected == null ? null : () => OnShowInExplorer(selected),
            selected == null ? null : () => OnPropertiesRequested(selected),
            selected == null ? null : () => OnDeleteItemRequested(selected),
            reimport == null ? null : () => OnReimportRequested(reimport, chooseFile: false),
            reimport == null ? null : () => OnReimportRequested(reimport, chooseFile: true));

        if (selected != null)
        {
            AppendContextMenuExtensions(menu, selected);
        }

        if (selected is { IsDirectory: false } && AssetSearch != null)
        {
            menu.AddSeparator();
            menu.AddButton("Find Users", _ => FindUsers(selected));
        }

        if (selected == null || selected.IsDirectory)
        {
            AppendPluginAssetCreation(menu, selected ?? _currentFolder);
        }

        var target = sender as MGElement ?? _contentViewHost;
        target.GetDesktop().TryOpenContextMenu(menu, e.Position);
    }
    
    private void OnOpenItemRequested(ContentItem item)
    {
        if (item.IsDirectory)
        {
            NavigateTo(item);
            return;
        }

        FileOpened?.Invoke(item);
        Events.RaiseFileOpened(item);
    }

    private void OnNewFolderRequested() => CreateNewFolder(_currentFolder);

    // Creates a folder in parent; the view stays on the current folder.
    private void CreateNewFolder(ContentItem parent)
    {
        if (parent == null)
        {
            return;
        }

        string folderName = "New Folder";
        string candidatePath = Path.Combine(parent.FullPath, folderName);
        int suffix = 1;
        while (Directory.Exists(candidatePath))
        {
            folderName = $"New Folder ({suffix++})";
            candidatePath = Path.Combine(parent.FullPath, folderName);
        }

        var undoViewState = CaptureViewState();
        if (_fileOperationService.TryCreateDirectoryOperation(parent.FullPath, folderName, out var operation))
        {
            var executeViewState = CreateViewState(_currentFolder.FullPath, operation.SelectionAfterExecute);
            ExecuteHistoryOperation("Create Folder", operation, executeViewState, undoViewState);
        }
    }

    private void OnRenameItemRequested(ContentItem item)
    {
        if (item.Parent == null)
        {
            return;
        }

        if (!TryGetRenameAnchorBounds(item, out var anchorBounds, out var focusAfterRename))
        {
            Logs.WriteWarning($"[ContentBrowser] Cannot start rename without a valid anchor: {item.FullPath}");
            return;
        }

        _inlineRenameOverlay.Show(item, anchorBounds, TryCommitInlineRename, focusAfterClose: focusAfterRename);
    }

    private void OnDeleteItemRequested(ContentItem item)
    {
        //  The root has no parent: it is the project folder itself, which the menu does not offer to delete either
        if (item.Parent == null)
        {
            return;
        }

        AskBeforeDeleting($"Delete '{item.Name}'?", new[] { item }, () => DeleteItem(item));
    }

    // The answer goes to the console; nothing waits for it.
    private void FindUsers(ContentItem item)
    {
        if (AssetSearch?.Start() is not { } search)
        {
            return;
        }

        _usersLookup ??= new AssetUsersLookup(Logs.WriteInfo);
        _usersLookup.Find(
            search.Graph, search.ProjectFolder, item.FullPath, UnsavedDocuments?.Invoke() ?? Array.Empty<string>());
    }

    // One and several items are asked about the same way.
    private void AskBeforeDeleting(string question, IReadOnlyList<ContentItem> items, Action delete)
    {
        if (AssetSearch?.Start() is not { } search)
        {
            _messageBoxes.AskYesNo("Content Browser", question, confirmed =>
            {
                if (confirmed)
                {
                    delete();
                }
            });
            return;
        }

        _deletionPrompt ??= new AssetDeletionPrompt(_messageBoxes);
        _deletionPrompt.Ask(
            "Content Browser", question, search.Graph, search.ProjectFolder, items.Select(item => item.FullPath).ToList(),
            UnsavedDocuments?.Invoke() ?? Array.Empty<string>(), delete);
    }

    private void DeleteItem(ContentItem item)
    {
        InvalidateThumbnailForItem(item);
        var undoViewState = CaptureViewState();
        if (_fileOperationService.TryDeleteOperation(new[] { item.FullPath }, out var operation))
        {
            var executeViewState = CreateViewState(GetFolderPathAfterDelete(new[] { item }), operation.SelectionAfterExecute);
            ExecuteHistoryOperation("Delete", operation, executeViewState, undoViewState);
            FileDeleted?.Invoke(item);
            Events.RaiseFileDeleted(item);
        }
    }

    private void OnDuplicateRequested(ContentItem item)
    {
        if (item.Parent == null)
        {
            return;
        }

        var undoViewState = CaptureViewState();
        if (_fileOperationService.TryCopyOperation(new[] { item.FullPath }, item.Parent.FullPath, out var operation))
        {
            var executeViewState = CreateViewState(_currentFolder?.FullPath, operation.SelectionAfterExecute);
            ExecuteHistoryOperation("Duplicate", operation, executeViewState, undoViewState);
        }
    }

    private void OnCopyRequested(ContentItem item)
    {
        SetClipboardItems(GetContextItems(item), false);
    }

    private void OnCutRequested(ContentItem item)
    {
        SetClipboardItems(GetContextItems(item), true);
    }

    private void OnPasteRequested() => PasteIntoFolder(_currentFolder);

    private void PasteIntoFolder(ContentItem folder)
    {
        if (folder == null)
        {
            return;
        }

        var clipboardItems = ResolveClipboardItems();
        if (!CanPasteIntoFolder(folder, clipboardItems, _clipboardMoveOperation))
        {
            return;
        }

        if (TransferItems(folder, clipboardItems, !_clipboardMoveOperation))
        {
            if (_clipboardMoveOperation)
            {
                ClearClipboardItems();
            }
        }
    }

    private void OnImportRequested()
    {
        if (_currentFolder == null)
        {
            return;
        }

        using var dialog = new FormsOpenFileDialog
        {
            Title = "Import files into the Content Browser",
            CheckFileExists = true,
            Multiselect = true,
            Filter = "Supported assets (*.tmx;*.tmj;*.png;*.jpg;*.jpeg;*.bmp;*.fbx;*.gltf;*.glb)|*.tmx;*.tmj;*.png;*.jpg;*.jpeg;*.bmp;*.fbx;*.gltf;*.glb|Tiled maps (*.tmx;*.tmj)|*.tmx;*.tmj|All files (*.*)|*.*",
        };

        if (dialog.ShowDialog() != FormsDialogResult.OK || dialog.FileNames.Length == 0)
        {
            return;
        }

        ImportFiles(dialog.FileNames, _currentFolder.FullPath);
    }

    // « Import File... » and the drop: a model that is already there is asked about first.
    private void ImportFiles(string[] paths, string folderPath)
        => ModelImportConflicts.Import(paths, folderPath, ReimportHost, _messageBoxes,
            files => ImportNow(files, folderPath),
            (target, path) => Reimport(target, path, confirmed: false));

    private void ImportNow(string[] paths, string folderPath)
    {
        var undoViewState = CaptureViewState();
        if (_fileOperationService.TryImportOperation(paths, folderPath, out var operation))
        {
            var executeViewState = CreateViewState(folderPath, operation.SelectionAfterExecute);
            ExecuteHistoryOperation("Import", operation, executeViewState, undoViewState);
        }
    }

    /// <summary>What the reimport of a model needs from the editor; without it the entries are not shown.</summary>
    public ModelReimportHost ReimportHost { get; set; }

    private void OnReimportRequested(ModelReimportTarget target, bool chooseFile)
    {
        string refusal = target.Refusal ?? ModelReimport.Refusal(ReimportHost, []);
        if (refusal != null)
        {
            _messageBoxes.ShowMessage("Reimport", refusal);
            return;
        }

        string originalPath = chooseFile ? null : ImportSourceStore.FindOriginalPath(EngineEnvironment.ProjectPath, target.SourceId);
        if (originalPath == null || !File.Exists(originalPath))
        {
            originalPath = AskOriginalPath(target, originalPath);
        }

        if (originalPath != null)
        {
            Reimport(target, originalPath, confirmed: false);
        }
    }

    private static string AskOriginalPath(ModelReimportTarget target, string knownPath)
    {
        string name = Path.GetFileName(AssetCatalog.Get(target.SourceId)!.FileName);
        string extension = Path.GetExtension(name);
        using var dialog = new FormsOpenFileDialog
        {
            Title = $"Reimport '{name}' from",
            CheckFileExists = true,
            Filter = $"{extension} files (*{extension})|*{extension}",
            InitialDirectory = knownPath == null ? string.Empty : Path.GetDirectoryName(knownPath),
        };

        return dialog.ShowDialog() == FormsDialogResult.OK ? dialog.FileName : null;
    }

    /// <summary>
    /// Computes and writes in one go. The question about a new model comes first, then the reimport is computed again.
    /// </summary>
    internal void Reimport(ModelReimportTarget target, string originalPath, bool confirmed)
    {
        var plan = ModelReimport.Plan(target, originalPath, out string error);
        if (plan == null)
        {
            _messageBoxes.ShowMessage("Reimport", error);
            return;
        }

        if (!confirmed && ModelReimport.NewModel(target, plan) is { } newModel)
        {
            _messageBoxes.AskYesNo("Reimport",
                $"The import did not make '{AssetCatalog.Get(target.ModelId)?.FileName}': a new model '{newModel.FileName}' is made, and the worlds keep showing the old one. Reimport?",
                yes =>
                {
                    if (yes)
                    {
                        Reimport(target, originalPath, confirmed: true);
                    }
                });
            return;
        }

        if (!ModelReimport.TryApply(ReimportHost, target, plan, originalPath, out var applied, out string message))
        {
            _messageBoxes.ShowMessage("Reimport", message);
            return;
        }

        if (applied != null)
        {
            AddReimportToHistory(applied);
        }

        _messageBoxes.ShowMessage("Reimport", message);
    }

    private (bool Done, string Error)? _reimportStep;

    /// <summary>The history entry of a reimport just written, for the menu and for <c>asset.reimport</c>.</summary>
    internal void AddReimportToHistory(AppliedModelReimport applied)
    {
        // The reimport moved nothing in the view: it is still as it was before it.
        var undoViewState = CaptureViewState();
        var operation = new ReversibleFileOperation(
            _ => ShowReimportSwitch(applied, applied.TryRedo(ReimportHost, out string redoError), redoError),
            _ => ShowReimportSwitch(applied, applied.TryUndo(ReimportHost, out string undoError), undoError));
        ExecuteHistoryOperation("Reimport", operation, CreateViewState(_currentFolder?.FullPath, []), undoViewState);
        RefreshReimported(applied);
    }

    /// <summary>What the last undo or redo of a reimport did, then forgotten.</summary>
    internal (bool Done, string Error)? TakeReimportStepResult()
    {
        var step = _reimportStep;
        _reimportStep = null;
        return step;
    }

    private bool ShowReimportSwitch(AppliedModelReimport applied, bool done, string error)
    {
        _reimportStep = (done, error);
        if (done)
        {
            RefreshReimported(applied);
        }

        if (!done)
        {
            _fileOperationService.ReportRefusal(error, applied.IsRefusedForGood);
        }
        else if (error != null)
        {
            _messageBoxes.ShowMessage("Reimport", error);
        }

        return done;
    }

    /// <summary>
    /// After an undo or a redo of the editor that did nothing: when the entry can never run as the files are, offers to
    /// forget it, in place of the message of the refusal. Enter and Escape keep it.
    /// </summary>
    internal void OfferToForgetRefusedStep(bool undo)
    {
        var stack = EditorHistoryService.Current.GetOrCreate(EditorHistoryContext.ContentBrowser);
        var command = undo ? stack.UndoRefusedForGood : stack.RedoRefusedForGood;
        if (command == null)
        {
            return;
        }

        _pendingOperationError = string.Empty;
        string done = undo ? "undone" : "redone";
        string next = undo ? "the step before it can be undone" : "the step after it can be redone";
        _messageBoxes.Show("Content Browser",
            $"{command.PermanentRefusal}\n\n'{command.Description}' cannot be {done} as the files are now. If you forget this step, "
            + $"it can no longer be {done}: no file is touched, the files stay as they are, and {next}.",
            ["OK", "Forget this step"], 0, 0, answer =>
            {
                if (answer == 1)
                {
                    stack.Forget(command);
                }
            });
    }

    private void RefreshReimported(AppliedModelReimport applied)
    {
        foreach (string path in applied.Paths)
        {
            InvalidateThumbnail(path);
        }

        Refresh();
    }

    private void OnRuntimeEndUpdate(object sender, EventArgs e)
    {
        if (_runtime.RawInputSource is not IWindowFileDropSource fileDropSource)
        {
            return;
        }

        _externalDropPaths.Clear();
        fileDropSource.DrainDroppedFiles(_externalDropPaths);
        if (_externalDropPaths.Count == 0)
        {
            return;
        }

        var targetFolder = ResolveExternalDropTargetFolder();
        if (targetFolder == null)
        {
            return;
        }

        ImportExternalDroppedFiles(_externalDropPaths, targetFolder);
    }

    private ContentItem ResolveExternalDropTargetFolder()
    {
        if (_rootItem == null)
        {
            return null;
        }

        var hoveredElement = _window.HoveredElement;
        var registeredFolder = ResolveRegisteredDropTargetFolder(hoveredElement);
        if (registeredFolder != null)
        {
            return registeredFolder;
        }

        if (hoveredElement != null && _contentViewHost != null && _contentViewHost.IsSelfOrAncestorOf(hoveredElement))
        {
            return _currentFolder;
        }

        return null;
    }

    private ContentItem ResolveRegisteredDropTargetFolder(MGElement hoveredElement)
    {
        var currentElement = hoveredElement;
        while (currentElement != null)
        {
            if (_externalDropTargetFolders.TryGetValue(currentElement, out var folder) && folder.IsDirectory)
            {
                return folder;
            }

            currentElement = currentElement.Parent;
        }

        return null;
    }

    private void ImportExternalDroppedFiles(IReadOnlyList<string> externalPaths, ContentItem targetFolder)
    {
        if (externalPaths.Count == 0 || !targetFolder.IsDirectory || !Directory.Exists(targetFolder.FullPath))
        {
            return;
        }

        var paths = new string[externalPaths.Count];
        for (int index = 0; index < externalPaths.Count; index++)
        {
            paths[index] = externalPaths[index];
        }

        ImportFiles(paths, targetFolder.FullPath);
    }

    private void RegisterExternalDropTarget(ContentItem item, MGElement element)
    {
        _externalDropTargetFolders.Remove(element);

        if (!item.IsDirectory)
        {
            return;
        }

        _externalDropTargetFolders.Add(element, item);
    }

    private void OnPropertiesRequested(ContentItem item)
    {
        _messageBoxes.ShowMessage($"Properties - {item.Name}", BuildPropertiesText(item));
    }

    private void OnCopyPathRequested(ContentItem item)
    {
        if (item == null)
        {
            return;
        }

        try
        {
            FormsClipboard.SetText(item.FullPath);
        }
        catch (Exception ex)
        {
            OnFileOperationError($"Cannot copy '{item.FullPath}' to the clipboard.\n{ex.Message}");
        }
    }

    private void OnShowInExplorer(ContentItem item)
    {
        try
        {
            var dir = item.IsDirectory ? item.FullPath : Path.GetDirectoryName(item.FullPath);
            if (dir != null && Directory.Exists(dir))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            Logs.WriteWarning($"[ContentBrowser] Cannot show '{item.FullPath}' in Explorer: {ex.Message}");
        }
    }

    private void OnSearchTextChanged(object sender, MGUI.Shared.Helpers.EventArgs<string> e)
    {
        _searchFilter = e.NewValue?.Trim() ?? string.Empty;
        RefreshAssetList();
    }

    private void OnTreeViewKeyPressed(object sender, BaseKeyPressedEventArgs e)
    {
        if (e.IsHandled || _treeView.SelectedItem == null)
        {
            return;
        }

        if (!_itemToFolder.TryGetValue(_treeView.SelectedItem, out var folder))
        {
            return;
        }

        switch (e.Key)
        {
            case Keys.Enter:
                NavigateTo(folder);
                e.SetHandledBy(_treeView, true);
                break;
            case Keys.F2:
                OnRenameItemRequested(folder);
                e.SetHandledBy(_treeView, true);
                break;
            case Keys.Delete:
                OnDeleteItemRequested(folder);
                e.SetHandledBy(_treeView, true);
                break;
            case Keys.Back:
                GoUp();
                e.SetHandledBy(_treeView, true);
                break;
        }
    }

    private void OnAssetListKeyPressed(object sender, BaseKeyPressedEventArgs e)
    {
        if (e.IsHandled)
        {
            return;
        }

        // A drag of items is given up: nothing is dropped at the release.
        var dragDrop = _window.GetDesktop()?.DragDropManager;
        if (e.Key == Keys.Escape && dragDrop?.IsDragging == true)
        {
            dragDrop.CancelDrag();
            e.SetHandledBy(sender as MGElement ?? _contentViewHost, true);
            return;
        }

        var selected = GetSelectedItem();
        if (selected == null)
        {
            return;
        }

        switch (e.Key)
        {
            case Keys.Enter:
                if (selected.IsDirectory)
                {
                    NavigateTo(selected);
                }
                else
                {
                    FileOpened?.Invoke(selected);
                }

                e.SetHandledBy(sender as MGElement ?? _contentViewHost, true);
                break;
            case Keys.F2:
                OnRenameItemRequested(selected);
                e.SetHandledBy(sender as MGElement ?? _contentViewHost, true);
                break;
            case Keys.Delete:
                OnDeleteSelectedItemsRequested();
                e.SetHandledBy(sender as MGElement ?? _contentViewHost, true);
                break;
            case Keys.Back:
                GoUp();
                e.SetHandledBy(sender as MGElement ?? _contentViewHost, true);
                break;
        }
    }
    
    private void OnAssetItemDragStart(MGElement element, ContentItem item, BaseMouseDragStartEventArgs e)
    {
        var draggedItems = GetDraggedItems(item);
        if (draggedItems.Count == 0)
        {
            return;
        }

        element.DoDragDrop(new DragDropData(draggedItems, DragDropEffect.Copy | DragDropEffect.Move));
        e.SetHandledBy(element, true);
    }

    private void OnAssetListDragStart(object sender, BaseMouseDragStartEventArgs e)
    {
        if (!e.IsLMB)
        {
            return;
        }

        ContentItem draggedItem = null;
        if (sender == _gridView.RootElement)
        {
            draggedItem = _gridView.PressedItem;
        }

        draggedItem ??= GetSelectedItem();
        if (draggedItem == null)
        {
            return;
        }

        OnAssetItemDragStart(sender as MGElement ?? _contentViewHost, draggedItem, e);
    }

    private void OnAssetListDragEnter(object sender, DragEnterEventArgs e)
    {
        if (sender is not MGElement element)
        {
            return;
        }

        if (CanDropIntoFolder(_currentFolder, e.Data.GetData<List<ContentItem>>()))
        {
            element.OverlayBrush = DropHighlightBrush;
        }
    }

    private void OnAssetListDragOver(object sender, DragOverEventArgs e)
    {
        if (sender is not MGElement element)
        {
            return;
        }

        e.Data.DropEffect = GetCurrentDropEffect();
        element.OverlayBrush = CanDropIntoFolder(_currentFolder, e.Data.GetData<List<ContentItem>>())
            ? DropHighlightBrush
            : null;
    }

    private void OnAssetListDragLeave(object sender, DragLeaveEventArgs e)
    {
        if (sender is MGElement element)
        {
            element.OverlayBrush = null;
        }
    }

    private void OnAssetListDrop(object sender, DropEventArgs e)
    {
        if (sender is MGElement element)
        {
            element.OverlayBrush = null;
        }

        if (_currentFolder == null)
        {
            return;
        }

        PerformDrop(_currentFolder, e.Data.GetData<List<ContentItem>>(), e.Data.DropEffect);
    }

    private void OnFolderDropTargetDragEnter(MGElement targetElement, ContentItem targetFolder, DragEnterEventArgs e)
    {
        if (CanDropIntoFolder(targetFolder, e.Data.GetData<List<ContentItem>>()))
        {
            targetElement.OverlayBrush = DropHighlightBrush;
        }
    }

    private void OnFolderDropTargetDragOver(MGElement targetElement, ContentItem targetFolder, DragOverEventArgs e)
    {
        e.Data.DropEffect = GetCurrentDropEffect();
        targetElement.OverlayBrush = CanDropIntoFolder(targetFolder, e.Data.GetData<List<ContentItem>>())
            ? DropHighlightBrush
            : null;
    }

    private void OnFolderDropTargetDragLeave(MGElement targetElement, ContentItem targetFolder, DragLeaveEventArgs e)
    {
        targetElement.OverlayBrush = null;
    }

    private void OnFolderDropTargetDrop(MGElement targetElement, ContentItem targetFolder, DropEventArgs e)
    {
        targetElement.OverlayBrush = null;
        PerformDrop(targetFolder, e.Data.GetData<List<ContentItem>>(), e.Data.DropEffect);
    }

    private void OnGridItemDropTargetDragEnter(object sender, DragEnterEventArgs e)
    {
        if (TryResolveGridItemDropTarget(sender, out var targetElement, out var targetFolder))
        {
            OnFolderDropTargetDragEnter(targetElement, targetFolder, e);
        }
    }

    private void OnGridItemDropTargetDragOver(object sender, DragOverEventArgs e)
    {
        if (TryResolveGridItemDropTarget(sender, out var targetElement, out var targetFolder))
        {
            OnFolderDropTargetDragOver(targetElement, targetFolder, e);
            return;
        }

        e.Data.DropEffect = DragDropEffect.None;
    }

    private void OnGridItemDropTargetDragLeave(object sender, DragLeaveEventArgs e)
    {
        if (TryResolveGridItemDropTarget(sender, out var targetElement, out var targetFolder))
        {
            OnFolderDropTargetDragLeave(targetElement, targetFolder, e);
        }
    }

    private void OnGridItemDropTargetDrop(object sender, DropEventArgs e)
    {
        if (TryResolveGridItemDropTarget(sender, out var targetElement, out var targetFolder))
        {
            OnFolderDropTargetDrop(targetElement, targetFolder, e);
        }
    }

    private bool TryResolveGridItemDropTarget(object sender, out MGElement targetElement, out ContentItem targetFolder)
    {
        if (sender is MGElement element)
        {
            var folder = ResolveRegisteredDropTargetFolder(element);
            if (folder != null)
            {
                targetElement = element;
                targetFolder = folder;
                return true;
            }
        }

        targetElement = null!;
        targetFolder = null!;
        return false;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Catalog / project event handlers
    // ─────────────────────────────────────────────────────────────────────────

    private void OnProjectLoaded(object sender, EventArgs e) => RebuildTree();
    private void OnAssetAdded(object sender, AssetInfo e) => RebuildTree();
    private void OnAssetRemoved(object sender, AssetInfo e) => RebuildTree();
    private void OnAssetRenamed(object sender, EventArgs<AssetInfo, string> a) => RebuildTree();
    private void OnAssetCleared(object sender, EventArgs e) => RebuildTree();

    // ─────────────────────────────────────────────────────────────────────────
    //  Tree building
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Rescans the project directory from disk and rebuilds the full UI.
    /// </summary>
    private void RebuildTree()
    {
        using var performancePhase = EditorPerformanceProbe.BeginPhase("ContentBrowserPanel.RebuildTree");

        if (_inlineRenameOverlay.IsOpen)
        {
            _inlineRenameOverlay.Cancel();
        }

        _itemToFolder.Clear();

        var rootPath = GetConfiguredRootPath();
        if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath))
        {
            _rootItem = null;
            _currentFolder = null;
            _fileOperationService.ClearRoot();
            _treeView?.ClearItems();
            _gridView?.SetItems(Array.Empty<ContentItem>());
            _detailView?.SetItems(Array.Empty<ContentItem>());
            return;
        }

        _rootItem = FileSystemScanner.ScanDirectory(rootPath);
        _fileOperationService.SetRoot(_rootItem);

        var targetFolderPath = _pendingCurrentFolderPath ?? _currentFolder?.FullPath;
        _pendingCurrentFolderPath = null;
        _currentFolder = string.IsNullOrWhiteSpace(targetFolderPath)
            ? _rootItem
            : FindFolder(_rootItem, targetFolderPath) ?? _rootItem;

        RefreshTreeView();
        RefreshAssetList();
        UpdateBreadcrumb();
        UpdateNavButtons();
    }

    /// <summary>Rebuilds the <see cref="_treeView"/> from <see cref="_rootItem"/>.</summary>
    private void RefreshTreeView()
    {
        using var performancePhase = EditorPerformanceProbe.BeginPhase("ContentBrowserPanel.RefreshTreeView");

        _treeView.ClearItems();
        _itemToFolder.Clear();

        if (_rootItem == null)
        {
            return;
        }

        var rootTvi = BuildTreeItem(_rootItem);
        rootTvi.IsExpanded = true;
        _treeView.AddItem(rootTvi);
    }

    private MGTreeViewItem BuildTreeItem(ContentItem folder)
    {
        var item = new MGTreeViewItem(_window) { IsExpanded = false };

        // Header: icon + name
        var header = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        var folderIcon = GetIconForType(ContentItemType.Folder);
        if (folderIcon != null)
        {
            header.TryAddChild(new MGImage(_window, EditorIcons.AsImage(folderIcon)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 16,
                PreferredHeight = 16,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        header.TryAddChild(new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(folder.Name))
        {
            VerticalAlignment = VerticalAlignment.Center,
        });
        item.Header = header;
        item.AllowDrop = true;
        RegisterExternalDropTarget(folder, item);
        RegisterExternalDropTarget(folder, header);
        item.DragEnter += (_, e) => OnFolderDropTargetDragEnter(header, folder, e);
        item.DragOver += (_, e) => OnFolderDropTargetDragOver(header, folder, e);
        item.DragLeave += (_, e) => OnFolderDropTargetDragLeave(header, folder, e);
        item.Drop += (_, e) => OnFolderDropTargetDrop(header, folder, e);

        _itemToFolder[item] = folder;

        foreach (var child in folder.SubFolders)
        {
            if (ShouldIncludeItem(child))
            {
                item.AddItem(BuildTreeItem(child));
            }
        }

        return item;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Tree selection → asset list
    // ─────────────────────────────────────────────────────────────────────────

    private void OnFolderSelectionChanged(object sender, MGTreeViewItem tvi)
    {
        if (tvi != null && _itemToFolder.TryGetValue(tvi, out var folder))
        {
            if (_currentFolder != null && _currentFolder != folder)
            {
                _backHistory.Push(_currentFolder);
                _forwardHistory.Clear();
            }

            _currentFolder = folder;
            UpdateBreadcrumb();
            UpdateNavButtons();
        }

        RefreshAssetList();
    }

    private void RefreshAssetList()
    {
        using var performancePhase = EditorPerformanceProbe.BeginPhase("ContentBrowserPanel.RefreshAssetList");

        var displayFolder = _currentFolder ?? _rootItem;
        var previousSelection = GetSelectedItems();
        var pendingSelectionPaths = _pendingSelectionPaths;
        _pendingSelectionPaths = null;
        ClearTooltipRegistrations();
        if (displayFolder == null)
        {
            _visibleItems = Array.Empty<ContentItem>();
            _activeContentView?.SetItems(_visibleItems);
            return;
        }

        var orderedItems = ContentBrowserItemQuery.GetVisibleItems(displayFolder, _searchFilter, ShouldIncludeItem);
        _visibleItems = orderedItems;
        _activeContentView.SetItems(_visibleItems);

        if (pendingSelectionPaths != null && pendingSelectionPaths.Count > 0)
        {
            var restoredSelection = new List<ContentItem>();
            for (int selectionIndex = 0; selectionIndex < pendingSelectionPaths.Count; selectionIndex++)
            {
                string selectionPath = pendingSelectionPaths[selectionIndex];
                for (int itemIndex = 0; itemIndex < orderedItems.Count; itemIndex++)
                {
                    if (!string.Equals(orderedItems[itemIndex].FullPath, selectionPath, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    restoredSelection.Add(orderedItems[itemIndex]);
                    break;
                }
            }

            if (restoredSelection.Count > 0)
            {
                _activeContentView.RestoreSelection(restoredSelection);
                return;
            }
        }

        _activeContentView.RestoreSelection(previousSelection);
    }

    private List<ContentItem> GetDraggedItems(ContentItem primaryItem)
    {
        var selectedItems = GetSelectedItems();
        if (selectedItems.Count == 0 || !selectedItems.Contains(primaryItem))
        {
            return new List<ContentItem> { primaryItem };
        }

        return selectedItems;
    }

    private List<ContentItem> GetSelectedItems()
    {
        var selectedItems = new List<ContentItem>();
        if (_activeContentView == null)
        {
            return selectedItems;
        }

        foreach (var item in _activeContentView.SelectedItems)
        {
            selectedItems.Add(item);
        }

        return selectedItems;
    }

    private ContentItem GetSelectedItem()
    {
        var selectedItems = GetSelectedItems();
        return selectedItems.Count > 0 ? selectedItems[0] : null;
    }

    // The keyboard of the editor window, which a replay drives (ADR-0604), not the one of the computer.
    private DragDropEffect GetCurrentDropEffect()
        => _window.GetDesktop()?.InputTracker.Keyboard.IsControlDown == true
            ? DragDropEffect.Copy
            : DragDropEffect.Move;

    private static bool CanDropIntoFolder(ContentItem targetFolder, IReadOnlyList<ContentItem> draggedItems)
    {
        if (targetFolder == null || !targetFolder.IsDirectory || draggedItems == null || draggedItems.Count == 0)
        {
            return false;
        }

        foreach (var draggedItem in draggedItems)
        {
            if (draggedItem == null)
            {
                return false;
            }

            if (string.Equals(draggedItem.FullPath, targetFolder.FullPath, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var targetPath = Path.Combine(targetFolder.FullPath, draggedItem.Name);
            if (string.Equals(draggedItem.FullPath, targetPath, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (draggedItem.IsDirectory && IsChildPath(targetFolder.FullPath, draggedItem.FullPath))
            {
                return false;
            }
        }

        return true;
    }

    private static bool CanPasteIntoFolder(ContentItem targetFolder, IReadOnlyList<ContentItem> clipboardItems, bool isMoveOperation)
    {
        if (targetFolder == null || !targetFolder.IsDirectory || clipboardItems == null || clipboardItems.Count == 0)
        {
            return false;
        }

        foreach (var clipboardItem in clipboardItems)
        {
            if (clipboardItem == null)
            {
                return false;
            }

            if (clipboardItem.IsDirectory && string.Equals(clipboardItem.FullPath, targetFolder.FullPath, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (clipboardItem.IsDirectory && IsChildPath(targetFolder.FullPath, clipboardItem.FullPath))
            {
                return false;
            }

            if (isMoveOperation)
            {
                var targetPath = Path.Combine(targetFolder.FullPath, clipboardItem.Name);
                if (string.Equals(clipboardItem.FullPath, targetPath, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void PerformDrop(ContentItem targetFolder, IReadOnlyList<ContentItem> draggedItems, DragDropEffect effect)
    {
        if (!CanDropIntoFolder(targetFolder, draggedItems))
        {
            return;
        }

        var actualEffect = effect == DragDropEffect.None ? GetCurrentDropEffect() : effect;
        var copied = actualEffect.HasFlag(DragDropEffect.Copy) && !actualEffect.HasFlag(DragDropEffect.Move);
        _ = TransferItems(targetFolder, draggedItems!, copied);
    }

    private static bool IsChildPath(string candidateChildPath, string parentPath)
    {
        var normalizedParent = Path.GetFullPath(parentPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var normalizedChild = Path.GetFullPath(candidateChildPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        return normalizedChild.StartsWith(normalizedParent, StringComparison.OrdinalIgnoreCase);
    }

    private void OnFileOperationError(string message)
    {
        _pendingOperationError = message;
    }

    private void OnFileOperationWarning(string message)
    {
        // One operation can report several warnings before they are shown: none of them replaces another.
        _pendingOperationWarning = string.IsNullOrEmpty(_pendingOperationWarning)
            ? message
            : $"{_pendingOperationWarning}\n\n{message}";
    }

    private void OnDeleteSelectedItemsRequested()
    {
        var selectedItems = GetSelectedItems();
        if (selectedItems.Count == 0)
        {
            return;
        }

        if (selectedItems.Count == 1)
        {
            OnDeleteItemRequested(selectedItems[0]);
            return;
        }

        AskBeforeDeleting($"Delete {selectedItems.Count} items?", selectedItems, () => DeleteItems(selectedItems));
    }

    private void DeleteItems(List<ContentItem> selectedItems)
    {
        var itemsToDelete = selectedItems.OrderByDescending(item => item.FullPath.Length).ToList();
        for (int i = 0; i < itemsToDelete.Count; i++)
        {
            InvalidateThumbnailForItem(itemsToDelete[i]);
        }

        var sourcePaths = new List<string>(itemsToDelete.Count);
        for (int i = 0; i < itemsToDelete.Count; i++)
        {
            sourcePaths.Add(itemsToDelete[i].FullPath);
        }

        var undoViewState = CaptureViewState();
        if (_fileOperationService.TryDeleteOperation(sourcePaths, out var operation))
        {
            var executeViewState = CreateViewState(GetFolderPathAfterDelete(itemsToDelete), operation.SelectionAfterExecute);
            ExecuteHistoryOperation("Delete Items", operation, executeViewState, undoViewState);
            for (int i = 0; i < itemsToDelete.Count; i++)
            {
                FileDeleted?.Invoke(itemsToDelete[i]);
                Events.RaiseFileDeleted(itemsToDelete[i]);
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Helpers
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Finds a folder in the tree by path.</summary>
    private static ContentItem FindFolder(ContentItem root, string fullPath)
    {
        if (string.Equals(root.FullPath, fullPath, StringComparison.OrdinalIgnoreCase))
        {
            return root;
        }

        foreach (var sub in root.SubFolders)
        {
            var found = FindFolder(sub, fullPath);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    /// <summary>Selects the tree node corresponding to the given folder.</summary>
    private void SelectTreeNode(ContentItem folder)
    {
        if (folder == null)
        {
            return;
        }

        foreach (var kvp in _itemToFolder)
        {
            if (string.Equals(kvp.Value.FullPath, folder.FullPath, StringComparison.OrdinalIgnoreCase))
            {
                _treeView.SelectedItem = kvp.Key;
                return;
            }
        }
    }

    private bool TransferItems(ContentItem targetFolder, IReadOnlyList<ContentItem> items, bool copied)
    {
        var sourcePaths = new List<string>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            sourcePaths.Add(items[i].FullPath);
        }

        var undoViewState = CaptureViewState();
        ReversibleFileOperation operation;
        bool succeeded = copied
            ? _fileOperationService.TryCopyOperation(sourcePaths, targetFolder.FullPath, out operation)
            : _fileOperationService.TryMoveOperation(sourcePaths, targetFolder.FullPath, out operation);
        if (!succeeded)
        {
            return false;
        }

        string executeFolderPath = _currentFolder?.FullPath;
        if (!copied)
        {
            executeFolderPath = TranslateFolderPath(_currentFolder?.FullPath, sourcePaths, operation.SelectionAfterExecute);
        }

        var executeViewState = CreateViewState(executeFolderPath, operation.SelectionAfterExecute);
        ExecuteHistoryOperation(copied ? "Copy Items" : "Move Items", operation, executeViewState, undoViewState);

        if (!copied)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Parent == null)
                {
                    continue;
                }

                Events.RaiseFileMoved(items[i], items[i].Parent);
            }
        }

        return true;
    }

    private static string PredictDestinationPath(ContentItem targetFolder, ContentItem item)
    {
        var baseName = item.IsDirectory ? item.Name : Path.GetFileNameWithoutExtension(item.Name);
        var extension = item.IsDirectory ? string.Empty : Path.GetExtension(item.Name);
        var candidatePath = Path.Combine(targetFolder.FullPath, item.Name);
        var suffix = 1;

        while (Directory.Exists(candidatePath) || File.Exists(candidatePath))
        {
            var uniqueName = item.IsDirectory
                ? $"{baseName} ({suffix++})"
                : $"{baseName} ({suffix++}){extension}";
            candidatePath = Path.Combine(targetFolder.FullPath, uniqueName);
        }

        return candidatePath;
    }

    private bool HasClipboardItems => _clipboardPaths.Count > 0;

    private void SetClipboardItems(IReadOnlyList<ContentItem> items, bool moveOperation)
    {
        _clipboardPaths.Clear();
        foreach (var item in items)
        {
            _clipboardPaths.Add(item.FullPath);
        }

        _clipboardMoveOperation = moveOperation;
    }

    private void ClearClipboardItems()
    {
        _clipboardPaths.Clear();
        _clipboardMoveOperation = false;
    }

    private IReadOnlyList<ContentItem> ResolveClipboardItems()
    {
        var items = new List<ContentItem>();
        if (_rootItem == null)
        {
            return items;
        }

        foreach (var path in _clipboardPaths)
        {
            var item = FindItemByPath(_rootItem, path);
            if (item != null)
            {
                items.Add(item);
            }
        }

        return items;
    }

    private IReadOnlyList<ContentItem> GetContextItems(ContentItem item)
    {
        if (item == null)
        {
            return Array.Empty<ContentItem>();
        }

        var selectedItems = GetSelectedItems();
        if (selectedItems.Count == 0)
        {
            return new[] { item };
        }

        foreach (var selectedItem in selectedItems)
        {
            if (string.Equals(selectedItem.FullPath, item.FullPath, StringComparison.OrdinalIgnoreCase))
            {
                return selectedItems;
            }
        }

        return new[] { item };
    }

    private ContentBrowserViewState CaptureViewState()
    {
        var selectionPaths = new List<string>();
        var selectedItems = GetSelectedItems();
        for (int i = 0; i < selectedItems.Count; i++)
        {
            selectionPaths.Add(selectedItems[i].FullPath);
        }

        return new ContentBrowserViewState(_currentFolder?.FullPath, selectionPaths);
    }

    private ContentBrowserViewState CreateViewState(string folderPath, IReadOnlyList<string> selectionPaths)
        => new(folderPath, selectionPaths);

    private void RestoreViewState(ContentBrowserViewState viewState)
    {
        _pendingCurrentFolderPath = viewState.FolderPath;
        SetPendingSelectionPaths(viewState.SelectionPaths);
        RebuildTree();
    }

    private void SetPendingSelectionPaths(IReadOnlyList<string> selectionPaths)
    {
        if (selectionPaths == null || selectionPaths.Count == 0)
        {
            _pendingSelectionPaths = null;
            return;
        }

        _pendingSelectionPaths = new List<string>(selectionPaths.Count);
        for (int i = 0; i < selectionPaths.Count; i++)
        {
            _pendingSelectionPaths.Add(selectionPaths[i]);
        }
    }

    private void ExecuteHistoryOperation(
        string description,
        ReversibleFileOperation operation,
        ContentBrowserViewState executeViewState,
        ContentBrowserViewState undoViewState)
    {
        EditorHistoryService.Current.Execute(
            EditorHistoryContext.ContentBrowser,
            new ExecutedContentBrowserCommand(
                description,
                _fileOperationService,
                operation,
                () => RestoreViewState(executeViewState),
                () => RestoreViewState(undoViewState)));
    }

    private string GetFolderPathAfterDelete(IReadOnlyList<ContentItem> removedItems)
    {
        if (_currentFolder == null)
        {
            return null;
        }

        string currentFolderPath = _currentFolder.FullPath;
        for (int i = 0; i < removedItems.Count; i++)
        {
            if (IsSamePathOrDescendant(currentFolderPath, removedItems[i].FullPath))
            {
                return removedItems[i].Parent?.FullPath ?? _rootItem?.FullPath;
            }
        }

        return currentFolderPath;
    }

    private static string TranslateFolderPath(string folderPath, string sourcePath, string destinationPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !IsSamePathOrDescendant(folderPath, sourcePath))
        {
            return folderPath;
        }

        if (string.Equals(folderPath, sourcePath, StringComparison.OrdinalIgnoreCase))
        {
            return destinationPath;
        }

        string relativeSuffix = folderPath[sourcePath.Length..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.IsNullOrWhiteSpace(relativeSuffix)
            ? destinationPath
            : Path.Combine(destinationPath, relativeSuffix);
    }

    private static string TranslateFolderPath(string folderPath, IReadOnlyList<string> sourcePaths, IReadOnlyList<string> destinationPaths)
    {
        string translatedPath = folderPath;
        int count = Math.Min(sourcePaths.Count, destinationPaths.Count);
        for (int i = 0; i < count; i++)
        {
            translatedPath = TranslateFolderPath(translatedPath, sourcePaths[i], destinationPaths[i]);
        }

        return translatedPath;
    }

    private static bool IsSamePathOrDescendant(string path, string rootPath)
    {
        if (string.Equals(path, rootPath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string normalizedRootPath = rootPath.EndsWith(Path.DirectorySeparatorChar) || rootPath.EndsWith(Path.AltDirectorySeparatorChar)
            ? rootPath
            : rootPath + Path.DirectorySeparatorChar;
        return path.StartsWith(normalizedRootPath, StringComparison.OrdinalIgnoreCase);
    }

    private string BuildPropertiesText(ContentItem item)
    {
        var relativePath = item.FullPath;
        var rootPath = GetConfiguredRootPath();
        if (!string.IsNullOrWhiteSpace(rootPath)
            && relativePath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
        {
            relativePath = Path.GetRelativePath(rootPath, item.FullPath);
        }

        return string.Join(Environment.NewLine, new[]
        {
            $"Name: {item.Name}",
            $"Type: {ContentItemDisplay.GetTypeLabel(item)}",
            $"Path: {relativePath}",
            $"Full path: {item.FullPath}",
            $"Size: {(item.IsDirectory ? "-" : ContentItemDisplay.FormatSize(item.Size))}",
            $"Modified: {(item.LastModified == default ? "-" : item.LastModified.ToString("yyyy-MM-dd HH:mm"))}",
        });
    }

    private void AppendContextMenuExtensions(MGContextMenu menu, ContentItem item)
    {
        if (!_contextMenuExtensions.TryGetValue(item.Type, out var extensions) || extensions.Count == 0)
        {
            return;
        }

        menu.AddSeparator();
        foreach (var extension in extensions)
        {
            menu.AddButton(extension.Label, _ => extension.Action(item));
        }
    }

    private void AppendPluginAssetCreation(MGContextMenu menu, ContentItem folder)
    {
        var isFirst = true;
        foreach (var entry in EditorExtensionRegistries.Current.AssetTypes.Entries)
        {
            if (folder == null || entry.Contribution.CreateAsset == null)
            {
                continue;
            }

            if (isFirst)
            {
                menu.AddSeparator();
                isFirst = false;
            }

            // The menu outlives the plugin until it opens again: it keeps the extension, not the entry.
            var extension = entry.Contribution.Extension;
            menu.AddButton(PluginAssetCreation.GetLabel(entry.Contribution), _ => CreatePluginAsset(EditorExtensionRegistries.Current.AssetTypes.Find(extension), folder));
        }
    }

    private void CreatePluginAsset(PluginAssetTypeEntry entry, ContentItem folder)
    {
        if (entry == null)
        {
            return;
        }

        if (!PluginAssetCreation.TryCreate(entry, folder.FullPath, out var createdPath, out var error))
        {
            _messageBoxes.ShowMessage("Content Browser", error);
        }
        else if (createdPath != null)
        {
            _pendingCurrentFolderPath = folder.FullPath;
            _pendingSelectionPaths = new List<string> { createdPath };
            RebuildTree();
        }
    }

    private string GetConfiguredRootPath()
    {
        var configuredRoot = string.IsNullOrWhiteSpace(Config.RootDirectory)
            ? EngineEnvironment.ProjectPath
            : Config.RootDirectory;

        if (string.IsNullOrWhiteSpace(configuredRoot))
        {
            return string.Empty;
        }

        if (Path.IsPathRooted(configuredRoot) || string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            return configuredRoot;
        }

        return Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, configuredRoot));
    }

    private bool ShouldIncludeItem(ContentItem item)
    {
        if (!Config.ShowHiddenFiles && item.Name.StartsWith(".", StringComparison.Ordinal))
        {
            return false;
        }

        if (item.IsDirectory)
        {
            foreach (var excludedDirectory in Config.ExcludedDirectories)
            {
                if (string.Equals(item.Name, excludedDirectory, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        foreach (var excludedExtension in Config.ExcludedExtensions)
        {
            if (string.Equals(item.Extension, NormalizeExtension(excludedExtension), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static string NormalizeExtension(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        return extension.StartsWith(".", StringComparison.Ordinal) ? extension : $".{extension}";
    }

    private bool TryCommitInlineRename(ContentItem item, string newName)
    {
        var parentDirectory = Path.GetDirectoryName(item.FullPath);
        if (string.IsNullOrWhiteSpace(parentDirectory))
        {
            return false;
        }

        var newFullPath = Path.Combine(parentDirectory, newName);
        InvalidateThumbnailForItem(item);
        var oldName = item.Name;
        var undoViewState = CaptureViewState();
        if (!_fileOperationService.TryRenameOperation(item.FullPath, newName, out var operation))
        {
            return false;
        }

        var executeFolderPath = TranslateFolderPath(_currentFolder?.FullPath, item.FullPath, newFullPath);
        var executeViewState = CreateViewState(executeFolderPath, operation.SelectionAfterExecute);
        ExecuteHistoryOperation("Rename", operation, executeViewState, undoViewState);

        FileRenamed?.Invoke(item, oldName);
        Events.RaiseFileRenamed(item, oldName);
        return true;
    }

    /// <param name="focusAfterRename">Element that must regain keyboard focus once the rename popup closes,
    /// so that shortcuts keep targeting the pane the rename was started from.</param>
    private bool TryGetRenameAnchorBounds(ContentItem item, out Rectangle anchorBounds, out MGElement focusAfterRename)
    {
        var selectedFromView = GetSelectedItem();
        if (selectedFromView != null && string.Equals(selectedFromView.FullPath, item.FullPath, StringComparison.OrdinalIgnoreCase)
            && _activeContentView.TryGetPrimarySelectionBounds(out anchorBounds))
        {
            focusAfterRename = _activeContentView.KeyboardFocusElement;
            return true;
        }

        foreach (var (treeItem, folder) in _itemToFolder)
        {
            if (!string.Equals(folder.FullPath, item.FullPath, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var headerBounds = treeItem.HeaderContent?.ActualLayoutBounds ?? Rectangle.Empty;
            if (!headerBounds.IsEmpty)
            {
                anchorBounds = headerBounds;
                focusAfterRename = _treeView;
                return true;
            }
        }

        anchorBounds = Rectangle.Empty;
        focusAfterRename = null;
        return false;
    }

    //  Every walk of the whole tree made for thumbnails is counted: one per event, never one per thumbnail of a clear
    private ContentItem FindItemInTree(string fullPath)
    {
        _thumbnailTreeWalks++;
        return FindItemByPath(_rootItem, fullPath);
    }

    private static ContentItem FindItemByPath(ContentItem root, string fullPath)
    {
        if (string.Equals(root.FullPath, fullPath, StringComparison.OrdinalIgnoreCase))
        {
            return root;
        }

        foreach (var child in root.Children)
        {
            var found = FindItemByPath(child, fullPath);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private void OnThumbnailReady(string path, Texture2D texture, Point sourceSize)
    {
        if (_rootItem == null)
        {
            return;
        }

        var item = FindItemInTree(path);
        if (item == null)
        {
            return;
        }

        item.Thumbnail = texture;
        _gridView.RefreshItemPresentation(item);

        if (_tooltipPreviewBindings.TryGetValue(path, out var bindings))
        {
            foreach (var binding in bindings)
            {
                ShowToolTipPreview(binding, texture);
            }
        }

        if (_tooltipDimensionTexts.TryGetValue(path, out var dimensionLabels))
        {
            foreach (var dimensionLabel in dimensionLabels)
            {
                dimensionLabel.SetText($"Dimensions: {sourceSize.X} x {sourceSize.Y}", MGTextInvalidationMode.ReflowLocal);
            }
        }
    }

    //  No picture will come: a tooltip shown while it was loading says so instead of waiting for ever.
    private void OnThumbnailFailed(string path)
    {
        if (_tooltipDimensionTexts.TryGetValue(path, out var dimensionLabels))
        {
            foreach (var dimensionLabel in dimensionLabels)
            {
                dimensionLabel.SetText(DescribeDimensions(default), MGTextInvalidationMode.ReflowLocal);
            }
        }
    }

    internal static string DescribeDimensions(ThumbnailCacheResult preview)
    {
        if (preview.SourceSize.HasValue)
        {
            return $"Dimensions: {preview.SourceSize.Value.X} x {preview.SourceSize.Value.Y}";
        }

        return preview.IsPending ? "Dimensions: loading..." : "Dimensions: unknown";
    }

    //  The texture is about to be released: nothing may keep drawing it. The preview is requested again when the item is shown.
    private void OnThumbnailEvicted(string path)
    {
        //  The tooltips first: the item of a deleted or renamed file is no longer in the tree
        if (_tooltipPreviewBindings.TryGetValue(path, out var bindings))
        {
            foreach (var binding in bindings)
            {
                ShowToolTipPreview(binding, null);
            }
        }

        var item = _rootItem == null ? null : FindItemInTree(path);
        if (item == null)
        {
            return;
        }

        item.Thumbnail = null;
        //  Not a refresh of the card: asking the cache again here would evict another entry, without end
        _gridView?.ShowPreview(item, GetIconForType(item.Type));
    }

    //  Every texture is about to be released. One walk of the tree, however many thumbnails the cache held.
    private void OnThumbnailsCleared()
    {
        foreach (var bindings in _tooltipPreviewBindings.Values)
        {
            foreach (var binding in bindings)
            {
                ShowToolTipPreview(binding, null);
            }
        }

        //  The cards rather than the items of the tree: a card can show an item the tree no longer holds
        _gridView?.ShowPreviewOnEveryCard(item =>
        {
            item.Thumbnail = null;
            return GetIconForType(item.Type);
        });

        if (_rootItem != null)
        {
            _thumbnailTreeWalks++;
            DropThumbnails(_rootItem);
        }
    }

    private static void DropThumbnails(ContentItem item)
    {
        item.Thumbnail = null;
        foreach (var child in item.Children)
        {
            DropThumbnails(child);
        }
    }

    private void InvalidateThumbnailForItem(ContentItem item)
    {
        if (item == null)
        {
            return;
        }

        _thumbnailCache.Invalidate(item.FullPath);
        item.Thumbnail = null;

        foreach (var child in item.Children)
        {
            InvalidateThumbnailForItem(child);
        }
    }

    private void ConfigureItemToolTip(ContentItem item, MGElement host)
    {
        var previewResult = _thumbnailCache.GetOrRequest(item, GetIconForType(item.Type));
        var binding = GetOrCreateItemToolTipBinding(host);
        binding.IsTexture = item.Type == ContentItemType.Texture;
        //  Only a real thumbnail: the icon of the type, returned as a placeholder, is not a preview
        ShowToolTipPreview(binding, previewResult.IsLoaded ? previewResult.Texture : null);
        UpdateTooltipPreviewRegistration(binding, item.FullPath);
        SetToolTipText(binding.NameText, FTTokenizer.EscapeMarkdown(item.Name));
        SetToolTipText(binding.TypeText, $"Type: {ContentItemDisplay.GetTypeLabel(item)}");
        SetToolTipText(binding.PathText, $"Path: {FTTokenizer.EscapeMarkdown(ContentItemDisplay.GetRelativePath(GetConfiguredRootPath(), item))}");
        SetToolTipText(binding.SizeText, $"Size: {(item.IsDirectory ? "-" : ContentItemDisplay.FormatSize(item.Size))}");

        if (item.Type == ContentItemType.Texture)
        {
            string dimensions = DescribeDimensions(previewResult);
            binding.DimensionsText.Visibility = Visibility.Visible;
            SetToolTipText(binding.DimensionsText, dimensions);
            UpdateTooltipDimensionsRegistration(binding, item.FullPath);
        }
        else
        {
            binding.DimensionsText.Visibility = Visibility.Collapsed;
            SetToolTipText(binding.DimensionsText, string.Empty);
            UpdateTooltipDimensionsRegistration(binding, null);
        }

        SetToolTipText(binding.ModifiedText, $"Modified: {(item.LastModified == default ? "-" : item.LastModified.ToString("yyyy-MM-dd HH:mm"))}");
        //  Again now that the texts are those of this item
        FitToolTipHeight(binding);
    }

    private ItemToolTipBinding GetOrCreateItemToolTipBinding(MGElement host)
    {
        if (_itemToolTipBindings.TryGetValue(host, out var binding))
        {
            return binding;
        }

        var toolTip = new MGToolTip(_window, host, 260, 190)
        {
            ShowDelayOverride = TimeSpan.FromMilliseconds(180),
        };

        var panel = new MGStackPanel(_window, Orientation.Vertical)
        {
            Padding = new Thickness(10),
            Spacing = 6,
        };

        var previewPresenter = new MGContentPresenter(_window)
        {
            PreferredWidth = 200,
            PreferredHeight = 200,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        panel.TryAddChild(previewPresenter);

        var nameText = new MGTextBlock(_window, string.Empty)
        {
            IsBold = true,
            WrapText = true,
        };
        var typeText = new MGTextBlock(_window, string.Empty);
        var pathText = new MGTextBlock(_window, string.Empty)
        {
            WrapText = true,
        };
        var sizeText = new MGTextBlock(_window, string.Empty);
        var dimensionsText = new MGTextBlock(_window, string.Empty)
        {
            Visibility = Visibility.Collapsed,
        };
        var modifiedText = new MGTextBlock(_window, string.Empty);

        panel.TryAddChild(nameText);
        panel.TryAddChild(typeText);
        panel.TryAddChild(pathText);
        panel.TryAddChild(sizeText);
        panel.TryAddChild(dimensionsText);
        panel.TryAddChild(modifiedText);

        toolTip.SetContent(panel);
        host.ToolTip = toolTip;

        binding = new ItemToolTipBinding(
            toolTip,
            previewPresenter,
            nameText,
            typeText,
            pathText,
            sizeText,
            dimensionsText,
            modifiedText);
        _itemToolTipBindings.Add(host, binding);
        return binding;
    }

    //  A null texture removes the preview and keeps the text
    private void ShowToolTipPreview(ItemToolTipBinding binding, Texture2D previewTexture)
    {
        bool hasPreview = previewTexture != null;
        //  Most registered tooltips show no preview: nothing to measure again for them
        if (!hasPreview && binding.PreviewPresenter.Visibility == Visibility.Collapsed)
        {
            return;
        }

        binding.PreviewPresenter.Visibility = hasPreview ? Visibility.Visible : Visibility.Collapsed;

        if (!hasPreview)
        {
            if (binding.PreviewImage != null)
            {
                binding.PreviewImage.Source = null;
            }

            FitToolTipHeight(binding);
            return;
        }

        if (binding.PreviewImage == null)
        {
            binding.PreviewImage = new MGImage(_window, new MGTextureData(EditorIcons.AsImage(previewTexture)!))
            {
                PreferredWidth = 200,
                PreferredHeight = 200,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            binding.PreviewPresenter.SetContent(binding.PreviewImage);
        }
        else
        {
            binding.PreviewImage.Source = new MGTextureData(EditorIcons.AsImage(previewTexture)!);
        }

        FitToolTipHeight(binding);
    }

    //  The width depends on the type and grows for a line that does not wrap, up to ToolTipMaxWidth; MGUI measures it again
    //  when a text changes
    private static void FitToolTipHeight(ItemToolTipBinding binding)
    {
        int width = binding.IsTexture ? 280 : 260;
        binding.ToolTip.ApplySizeToContent(SizeToContent.WidthAndHeight, width, 1, ToolTipMaxWidth, ToolTipMaxHeight, false);
    }

    private static void SetToolTipText(MGTextBlock textBlock, string value)
    {
        textBlock.SetText(value, MGTextInvalidationMode.ReflowLocal);
    }

    private void UpdateTooltipPreviewRegistration(ItemToolTipBinding binding, string path)
    {
        if (!string.IsNullOrWhiteSpace(binding.RegisteredPreviewPath))
        {
            UnregisterTooltipPreview(binding.RegisteredPreviewPath, binding);
        }

        binding.RegisteredPreviewPath = null;
        if (!string.IsNullOrWhiteSpace(path))
        {
            RegisterTooltipPreview(path, binding);
            binding.RegisteredPreviewPath = path;
        }
    }

    private void UpdateTooltipDimensionsRegistration(ItemToolTipBinding binding, string path)
    {
        if (!string.IsNullOrWhiteSpace(binding.RegisteredDimensionPath))
        {
            UnregisterTooltipDimensions(binding.RegisteredDimensionPath, binding.DimensionsText);
        }

        binding.RegisteredDimensionPath = null;
        if (!string.IsNullOrWhiteSpace(path))
        {
            RegisterTooltipDimensions(path, binding.DimensionsText);
            binding.RegisteredDimensionPath = path;
        }
    }

    private void RegisterTooltipPreview(string path, ItemToolTipBinding binding)
    {
        if (!_tooltipPreviewBindings.TryGetValue(path, out var bindings))
        {
            bindings = new List<ItemToolTipBinding>();
            _tooltipPreviewBindings[path] = bindings;
        }

        bindings.Add(binding);
    }

    private void UnregisterTooltipPreview(string path, ItemToolTipBinding binding)
    {
        if (!_tooltipPreviewBindings.TryGetValue(path, out var bindings))
        {
            return;
        }

        bindings.Remove(binding);
        if (bindings.Count == 0)
        {
            _tooltipPreviewBindings.Remove(path);
        }
    }

    private void RegisterTooltipDimensions(string path, MGTextBlock dimensionsLabel)
    {
        if (!_tooltipDimensionTexts.TryGetValue(path, out var labels))
        {
            labels = new List<MGTextBlock>();
            _tooltipDimensionTexts[path] = labels;
        }

        labels.Add(dimensionsLabel);
    }

    private void UnregisterTooltipDimensions(string path, MGTextBlock dimensionsLabel)
    {
        if (!_tooltipDimensionTexts.TryGetValue(path, out var labels))
        {
            return;
        }

        labels.Remove(dimensionsLabel);
        if (labels.Count == 0)
        {
            _tooltipDimensionTexts.Remove(path);
        }
    }

    private void ClearTooltipRegistrations()
    {
        _tooltipPreviewBindings.Clear();
        _tooltipDimensionTexts.Clear();
    }

    private MGBorder WrapPanelSurface(MGElement content, Color backgroundColor, Thickness? padding = null)
    {
        var border = new MGBorder(_window, new Thickness(1), new MGUniformBorderBrush(new MGSolidFillBrush(PanelBorderColor)))
        {
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(backgroundColor)),
            Padding = padding ?? new Thickness(4),
            CornerRadius = new MGCornerRadius(6),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        border.SetContent(content);
        return border;
    }
}
