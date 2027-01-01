using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.ScreenEditor;
using CasaEngine.EditorServices.ScreenEditor.Selection;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Preview;
using CasaEngine.EditorServices.ScreenEditor.Session;
using CasaEngine.EditorServices.ScreenEditor.Xaml;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

/// <summary>The content of a screen's two files at one moment; null for a file that could not be read.</summary>
internal readonly record struct ExternalScreenVersion(byte[] Xaml, byte[] Asset);

/// <summary>What to do when the files of an open screen are reported changed on disk.</summary>
internal enum ExternalScreenChange
{
    /// <summary>The files hold what was last loaded or saved.</summary>
    None,

    /// <summary>The screen is not modified: it takes the new files.</summary>
    Reload,

    /// <summary>The screen is modified: it is kept, and this version of the files is announced.</summary>
    KeepAndWarn,

    /// <summary>The document is kept without a new announcement: already announced, or the files cannot be read.</summary>
    Keep,
}

/// <summary>Which corner handle initiated the resize drag.</summary>
public enum ResizeAnchor { TopLeft, TopRight, BottomLeft, BottomRight }

public sealed class UIScreenPreviewPanel
{
    private readonly MGWindow _window;
    private readonly UIScreenXamlParser _xamlParser = new();
    private readonly UIScreenXamlSerializer _xamlSerializer = new();
    private readonly UIScreenPreviewBuilder _previewBuilder = new();

    private MGDockPanel _root;
    private MGTextBlock _titleText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGTextBlock _coordinateText;   // Q-03: cursor coordinate display
    private MGBorder _previewSurface;
    private IReadOnlyDictionary<DocumentNodeId, MGElement> _nodeMap = new Dictionary<DocumentNodeId, MGElement>();
    private UIScreenSelectionService _selectionService;
    private UIScreenDocument _currentDocument;
    private UIScreenAsset _currentAsset;
    private MGWindow _shownPreviewWindow;
    // What the document gives the shown window, kept to place it again when the preview resolution changes, and where the
    // preview puts it, in screen design pixels.
    private Point _declaredWindowPosition;
    private Point _declaredWindowSize;
    private Point _previewWindowPosition;
    private readonly object _reloadSync = new();
    private string _loadedAssetFilePath;
    private string _loadedSourceXamlPath;
    // The catalog entry of the .uiscreen and its path when last seen: the content browser can give the file another path.
    private Guid _loadedCatalogId;
    private string _loadedRelativePath;
    // The source XAML's and the .uiscreen asset's own bytes at the time they were last loaded (LoadAsset),
    // so ShouldReload can tell a change made by someone else on disk apart from a write this panel itself
    // just performed through TrySaveDocument (T4.4, D13) -- both files are watched, so a save fires the
    // same watcher event a real external edit would. UIScreenDocument.OriginalBytes is internal to
    // CasaEngine.EditorServices and not visible here, so the XAML bytes are read and kept separately.
    private byte[] _loadedXamlBytes;
    private byte[] _loadedAssetBytes;
    // The world_attachments of the .uiscreen when it was last loaded or saved: it is written only when the document has others.
    private IReadOnlyList<UIScreenWorldAttachmentData> _savedWorldAttachments = Array.Empty<UIScreenWorldAttachmentData>();
    // True when the .uiscreen names an element twice: the next save writes world_attachments even if nothing else changed them.
    private bool _hasRepeatedAttachments;
    // The external version last announced to the user, so that one version is announced once.
    private byte[] _announcedXamlBytes;
    private byte[] _announcedAssetBytes;
    // The external version the user accepted to overwrite; a later one is a new conflict.
    private byte[] _acceptedXamlBytes;
    private byte[] _acceptedAssetBytes;
    private bool _reloadRequested;
    private string _reloadReason = string.Empty;
    private FileSystemWatcher _assetWatcher;
    private FileSystemWatcher _sourceXamlWatcher;

    // ── screen animations (ui_animations) ────────────────────────────────
    // Read again on every preview window: rebuilding the preview, for any reason, drops the animation playing.
    private UIScreenPreviewAnimations _animations = UIScreenPreviewAnimations.None;
    private int _selectedAnimationIndex;
    private MGStackPanel _animationRow;
    private MGTextBlock _animationPickText;
    private MGButton _animationPickButton;
    private MGButton _animationPlayButton;

    // ── elements attached to the world (world_attachments, ADR-0435) ──────
    private UIScreenPreviewWorldAttachments _worldAttachments = UIScreenPreviewWorldAttachments.None;

    // ── drag-to-move / drag-to-resize state ──────────────────────────────
    private DocumentNodeId? _draggingNodeId;
    private ResizeAnchor? _resizeAnchor;   // null = move drag
    // Anchor captured at LMBPress (before DragStart fires) to avoid re-detection lag
    private DocumentNodeId? _pendingResizeNodeId;
    private ResizeAnchor?   _pendingResizeAnchor;
    private const int ResizeHandleSize = 12;
    private const int MinDragThreshold = 3;

    // ── resolution presets ───────────────────────────────────────────────
    private int _previewWidth = 1280;
    private int _previewHeight = 720;

    // ── zoom ─────────────────────────────────────────────────────────────
    private float _zoomFactor = 1f;
    private const float ZoomStep = 0.25f;
    private const float ZoomMin = 0.25f;
    private const float ZoomMax = 4f;

    // ── frame and design scale (ADR-0277) ────────────────────────────────
    // The frame has the chosen window size times the zoom; the screen canvas inside it has the window size in
    // screen design pixels and a render transform of scale DesignScale * Zoom, so the screen is drawn as the game
    // draws it in a window of that size (ADR-0079).
    private MGCanvas _screenFrame;
    private MGCanvas _screenCanvas;
    private UIScreenPreviewLayout _layout = UIScreenPreviewLayout.Compute(1280, 720, 1f, null);

    /// <summary>The project's virtual resolution, read each time the preview layout is computed; null for none.
    /// Defaults to the editor's project settings.</summary>
    internal Func<VirtualResolutionSettings> VirtualResolutionSource { get; set; } = () => GameSettings.ProjectSettings.VirtualResolution;

    /// <summary>
    /// Holds the bitmap fonts of the shown screen's <c>fonts</c> field, on a registry the preview's text engine is attached to
    /// (ADR-0279). Null previews without them, in the editor's own font.
    /// </summary>
    internal UIScreenPreviewFonts PreviewFonts { get; set; }

    /// <summary>Gives back the fonts the shown screen holds; called when the panel is closed.</summary>
    internal void ReleaseFonts() => PreviewFonts?.Release();

    /// <summary>
    /// Holds the fonts <paramref name="asset"/> declares before its preview is built, and gives back those of the previous
    /// screen. Returns what could not be held, as one line for the status, or null.
    /// </summary>
    private string HoldFontsOf(UIScreenAsset asset)
    {
        if (PreviewFonts == null)
        {
            return null;
        }

        var errors = PreviewFonts.Hold(asset.Fonts);
        if (errors.Count == 0)
        {
            return null;
        }

        string message = string.Join(" ", errors);
        Logs.WriteWarning($"UIScreen preview fonts: {message}");
        return message;
    }

    /// <summary>The current geometry of the preview (ADR-0277).</summary>
    internal UIScreenPreviewLayout Layout => _layout;

    /// <summary>The simulated window size of the preview.</summary>
    internal Point PreviewResolution => new(_previewWidth, _previewHeight);

    private static readonly (string Label, int W, int H)[] ResolutionPresets =
    {
        ("1280×720",  1280, 720),
        ("1920×1080", 1920, 1080),
        ("375×667",   375,  667),
        ("768×1024",  768,  1024),
    };

    /// <summary>Provides selection state for drawing the overlay. Must be set before the panel is drawn.</summary>
    public void SetSelectionService(UIScreenSelectionService service)
        => _selectionService = service;

    /// <summary>When true, a grid overlay is drawn over the preview surface by the editor.</summary>
    public bool ShowGrid { get; private set; }

    /// <summary>When true, drag-to-move snaps to the 32-pixel grid.</summary>
    public bool SnapToGrid { get; private set; }

    /// <summary>Current zoom factor (1 = 100%).</summary>
    public float ZoomFactor => _zoomFactor;

    /// <summary>The size of the whole preview frame and the part of it that is visible, in window pixels; null while
    /// there is no frame.</summary>
    internal (Point Size, Rectangle Visible)? PreviewFrame
        => _screenFrame == null ? null : (_screenFrame.LayoutBounds.Size, _screenFrame.ActualLayoutBounds);

    /// <summary>Returns the screen-space bounds of the preview surface, or null if not yet created.
    /// Uses <see cref="MGElement.ActualLayoutBounds"/> which accounts for clipping by parent containers
    /// (including the ScrollViewer viewport) and the scroll offset.</summary>
    public Rectangle? PreviewSurfaceBounds
        => _previewSurface?.ActualLayoutBounds is { Width: > 0, Height: > 0 } b ? b : (Rectangle?)null;

    public UIScreenPreviewPanel(MGWindow window)
    {
        _window = window;
    }

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        var toolbar = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 4,
            Padding = new Thickness(8),
        };

        _titleText = new MGTextBlock(_window, "[b]Screen Preview[/b]")
        {
            WrapText = true,
        };

        _sourceText = new MGTextBlock(_window, "No asset loaded")
        {
            WrapText = true,
            Opacity = 0.8f,
        };

        toolbar.TryAddChild(_titleText);
        toolbar.TryAddChild(_sourceText);

        // ── Resolution presets row ────────────────────────────────────────
        var resolutionRow = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        foreach (var (label, w, h) in ResolutionPresets)
        {
            int capturedW = w, capturedH = h;
            var btn = new MGButton(_window, _ => SetPreviewResolution(capturedW, capturedH))
            {
                Padding = new Thickness(4, 2, 4, 2),
            };
            btn.SetContent(new MGTextBlock(_window, label));
            resolutionRow.TryAddChild(btn);
        }

        // ── Grid toggle ───────────────────────────────────────────────────
        var gridToggle = new MGButton(_window, _ => ShowGrid = !ShowGrid)
        {
            Padding = new Thickness(4, 2, 4, 2),
            Margin = new Thickness(8, 0, 0, 0),
        };
        gridToggle.SetContent(new MGTextBlock(_window, "Grid"));
        resolutionRow.TryAddChild(gridToggle);

        // ── Snap-to-grid toggle ───────────────────────────────────────────
        var snapToggle = new MGButton(_window, _ => SnapToGrid = !SnapToGrid)
        {
            Padding = new Thickness(4, 2, 4, 2),
            Margin = new Thickness(4, 0, 0, 0),
        };
        snapToggle.SetContent(new MGTextBlock(_window, "Snap"));
        resolutionRow.TryAddChild(snapToggle);

        // ── Zoom controls ─────────────────────────────────────────────────
        var zoomOutBtn = new MGButton(_window, _ => SetZoom(_zoomFactor - ZoomStep))
        {
            Padding = new Thickness(4, 2, 4, 2),
            Margin = new Thickness(8, 0, 0, 0),
        };
        zoomOutBtn.SetContent(new MGTextBlock(_window, "−"));
        resolutionRow.TryAddChild(zoomOutBtn);

        var zoomResetBtn = new MGButton(_window, _ => SetZoom(1f))
        {
            Padding = new Thickness(4, 2, 4, 2),
        };
        zoomResetBtn.SetContent(new MGTextBlock(_window, "100%"));
        resolutionRow.TryAddChild(zoomResetBtn);

        var zoomInBtn = new MGButton(_window, _ => SetZoom(_zoomFactor + ZoomStep))
        {
            Padding = new Thickness(4, 2, 4, 2),
        };
        zoomInBtn.SetContent(new MGTextBlock(_window, "+"));
        resolutionRow.TryAddChild(zoomInBtn);

        // ── Export PNG ────────────────────────────────────────────────────
        var exportBtn = new MGButton(_window, _ => ExportAsPng())
        {
            Padding = new Thickness(4, 2, 4, 2),
            Margin = new Thickness(8, 0, 0, 0),
        };
        exportBtn.SetContent(new MGTextBlock(_window, "Export PNG"));
        resolutionRow.TryAddChild(exportBtn);

        toolbar.TryAddChild(resolutionRow);

        // ── Screen animations: pick one, play it, reset the preview ──────
        _animationRow = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4, Visibility = Visibility.Collapsed };
        _animationRow.TryAddChild(new MGTextBlock(_window, "Animation:") { VerticalAlignment = VerticalAlignment.Center });

        _animationPickText = new MGTextBlock(_window, string.Empty);
        _animationPickButton = new MGButton(_window, _ => SelectNextAnimation())
        {
            Padding = new Thickness(4, 2, 4, 2),
        };
        _animationPickButton.SetContent(_animationPickText);
        _animationRow.TryAddChild(_animationPickButton);

        _animationPlayButton = new MGButton(_window, _ => PlaySelectedAnimation())
        {
            Padding = new Thickness(4, 2, 4, 2),
            Margin = new Thickness(4, 0, 0, 0),
        };
        _animationPlayButton.SetContent(new MGTextBlock(_window, "Play"));
        _animationRow.TryAddChild(_animationPlayButton);

        var animationResetButton = new MGButton(_window, _ => ResetAnimation())
        {
            Padding = new Thickness(4, 2, 4, 2),
        };
        animationResetButton.SetContent(new MGTextBlock(_window, "Reset"));
        _animationRow.TryAddChild(animationResetButton);

        toolbar.TryAddChild(_animationRow);

        // ── Coordinate display (Q-03) ─────────────────────────────────────
        _coordinateText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = 0.7f,
            FontSize = 10,
            WrapText = false,
            MinWidth = 120,
            HasStableTextFootprint = true,
        };
        toolbar.TryAddChild(_coordinateText);

        _statusText = new MGTextBlock(_window, "Open a UIScreen asset from the Content Browser.")
        {
            WrapText = true,
            Margin = new Thickness(8, 4, 8, 8),
        };

        _previewSurface = new MGBorder(_window)
        {
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(EditorThemePalette.OverlayPopupBackground)),
            Padding = new Thickness(16),
            Margin = new Thickness(8),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        _previewSurface.MouseHandler.LMBPressedInside += OnPreviewClicked;
        _previewSurface.MouseHandler.DragStart += OnPreviewDragStart;
        _previewSurface.MouseHandler.DragEnd += OnPreviewDragEnd;
        _previewSurface.MouseHandler.MovedInside += OnPreviewMouseMoved;
        _previewSurface.OnEndingDraw += OnPreviewSurfaceEndingDraw;
        // After every layout of the frame, whatever changed it, and before the screen is drawn: as the game does.
        _previewSurface.OnBeginDraw += (_, _) => PlaceWorldAttachments();

        _screenCanvas = new MGCanvas(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            ClipToBounds = true,
        };
        // The frame is a canvas too: a canvas lays its children out at their full size, so the screen canvas keeps its
        // size in design pixels when the frame is smaller than it (draw scale below 1). A single-content host would
        // clamp it to the frame, and only part of the screen would be drawn.
        _screenFrame = new MGCanvas(_window)
        {
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            ClipToBounds = true,
        };
        _screenFrame.TryAddChild(_screenCanvas, 0, 0);

        // Both axes scroll: a frame of 1920 pixels wide does not fit the panel (ADR-0277).
        var previewScrollViewer = new MGScrollViewer(_window, ScrollBarVisibility.Auto, ScrollBarVisibility.Auto);
        previewScrollViewer.SetContent(_previewSurface);

        _root = new MGDockPanel(_window);
        _root.TryAddChild(toolbar, Dock.Top);
        _root.TryAddChild(_statusText, Dock.Bottom);
        _root.TryAddChild(previewScrollViewer, Dock.Top);
        return _root;
    }

    /// <summary>Fired after the document is successfully parsed, or <c>null</c> when load fails.</summary>
    public event Action<UIScreenDocument> DocumentLoaded;

    /// <summary>The document currently loaded into this panel, or null if nothing is open.</summary>
    public UIScreenDocument CurrentDocument => _currentDocument;

    /// <summary>The source XAML file path this panel's <see cref="CurrentDocument"/> was loaded from, or
    /// null if nothing is open.</summary>
    public string LoadedSourceXamlPath => _loadedSourceXamlPath;

    /// <summary>
    /// Writes <see cref="CurrentDocument"/> back to <see cref="LoadedSourceXamlPath"/> with the same
    /// lossless-save guarantees as <see cref="EditorServices.ScreenEditor.Session.UIScreenEditorSession.Save"/>
    /// (T4.4, D13). When its <see cref="UIScreenDocument.WorldAttachments"/> changed since the last load or save, the
    /// <c>world_attachments</c> of the <c>.uiscreen</c>, and no other key, are written first (ADR-0435). Nothing is written when
    /// the content of one of the files cannot be made. Returns <c>false</c> with a message naming the problem when there is
    /// nothing to save or a write fails; returns <c>true</c> on success.
    /// </summary>
    public bool TrySaveDocument(out string errorMessage)
    {
        if (_currentDocument == null || string.IsNullOrWhiteSpace(_loadedSourceXamlPath))
        {
            errorMessage = "No UIScreen document is currently loaded.";
            return false;
        }

        if (!TryFollowFiles(out errorMessage))
        {
            return false;
        }

        // A file that is there but cannot be read may hold another program's version: nothing is written over it.
        if (!TryReadFile(_loadedSourceXamlPath, out var xamlOnDisk))
        {
            errorMessage = $"'{_loadedSourceXamlPath}' cannot be read: not written.";
            return false;
        }

        if (!TryReadFile(_loadedAssetFilePath, out var assetOnDisk))
        {
            errorMessage = $"'{_loadedAssetFilePath}' cannot be read: not written.";
            return false;
        }

        if (IsExternalConflict(xamlOnDisk, _loadedXamlBytes, assetOnDisk, _loadedAssetBytes, _acceptedXamlBytes, _acceptedAssetBytes))
        {
            errorMessage = $"'{_loadedSourceXamlPath}' or its asset changed on disk since it was loaded: not written.";
            return false;
        }

        // Rebuilt at once: the document holds them now, whether the writes that follow succeed or not.
        if (TryTakeWorldAttachments(assetOnDisk))
        {
            LoadDocumentDirectly(_currentDocument);
        }

        string savedPath = _loadedAssetFilePath;
        try
        {
            // Both contents before the first write. The asset goes first: if the XAML then fails, the screen stays modified and
            // the next save writes the XAML only.
            byte[] newAsset = _hasRepeatedAttachments || HasUnsavedWorldAttachments() ? PrepareAsset(assetOnDisk) : null;
            savedPath = _loadedSourceXamlPath;
            var newXaml = UIScreenDocumentFileWriter.Prepare(_currentDocument, _xamlSerializer);

            // The written bytes are the known version from now on, so the watcher event a write fires does not
            // itself look like an external change. Reading the file back could take another program's content instead.
            if (newAsset != null)
            {
                savedPath = _loadedAssetFilePath;
                EditorAssetWriterService.SaveContent(_loadedAssetFilePath, newAsset, _loadedCatalogId);
                assetOnDisk = newAsset;
                _loadedAssetBytes = newAsset;
                if (_hasRepeatedAttachments)
                {
                    // Said here, whether the file was opened so or took that version since.
                    const string removed = "the repeated entries of world_attachments were removed: the first entry of each element is kept.";
                    Logs.WriteWarning($"'{_loadedAssetFilePath}': {removed}");
                    _statusText!.Text = removed;
                }

                MarkWorldAttachmentsSaved();
                savedPath = _loadedSourceXamlPath;
            }

            _loadedXamlBytes = UIScreenDocumentFileWriter.Write(_currentDocument, _loadedSourceXamlPath, newXaml);
            // An accepted external version of the asset is now the known one.
            _loadedAssetBytes = assetOnDisk ?? _loadedAssetBytes;
            _acceptedXamlBytes = null;
            _acceptedAssetBytes = null;
            // The save replaced the announced version: if it comes back, it is a new change.
            _announcedXamlBytes = null;
            _announcedAssetBytes = null;
            errorMessage = null;
            return true;
        }
        catch (IOException ex)
        {
            errorMessage = $"Failed to save '{savedPath}': {ex.Message}";
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            errorMessage = $"Failed to save '{savedPath}': {ex.Message}";
            return false;
        }
        catch (InvalidOperationException ex)
        {
            // The serializer refuses a document it cannot write, a document without a root for instance, and the envelope is
            // refused when one of its fields is malformed.
            errorMessage = $"Failed to save '{savedPath}': {ex.Message}";
            return false;
        }
    }

    private bool HasUnsavedWorldAttachments()
    {
        var attachments = _currentDocument.WorldAttachments;
        if (attachments.Count != _savedWorldAttachments.Count)
        {
            return true;
        }

        for (int i = 0; i < attachments.Count; i++)
        {
            if (!attachments[i].HasSameValues(_savedWorldAttachments[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// When the editor changed no attachment and the asset file is another program's accepted version, gives the document the
    /// <c>world_attachments</c> of that version: its former ones would be written over them by the next change (ADR-0435).
    /// Returns whether the document took other attachments. A version whose field cannot be read is left alone.
    /// </summary>
    private bool TryTakeWorldAttachments(byte[] assetOnDisk)
    {
        if (assetOnDisk == null || assetOnDisk.AsSpan().SequenceEqual(_loadedAssetBytes) || HasUnsavedWorldAttachments())
        {
            return false;
        }

        if (!TryReadWithoutRepeats(assetOnDisk, out var asset, out bool hasRepeated, out string problem))
        {
            // A save that needs no change of the attachments leaves that version as it is.
            _hasRepeatedAttachments = false;
            Logs.WriteWarning($"'{_loadedAssetFilePath}': its attachments to the world were not read. {problem}");
            return false;
        }

        var former = _currentDocument.WorldAttachments;
        _currentDocument.SetWorldAttachments(asset.WorldAttachments);
        bool isSame = former.Count == _currentDocument.WorldAttachments.Count
                      && former.Zip(_currentDocument.WorldAttachments).All(pair => pair.First.HasSameValues(pair.Second));
        MarkWorldAttachmentsSaved();
        _hasRepeatedAttachments = hasRepeated;
        return !isSame;
    }

    /// <summary>
    /// Reads an envelope as a save would repair it, without the entries that name an element a second time. False, with the
    /// <paramref name="problem"/>, when its attachments still cannot be read.
    /// </summary>
    private static bool TryReadWithoutRepeats(byte[] content, out UIScreenAsset asset, out bool hasRepeated, out string problem)
    {
        asset = new UIScreenAsset();
        hasRepeated = false;
        try
        {
            using var reader = new StreamReader(new MemoryStream(content));
            var envelope = JsonHelper.ParseObject(reader.ReadToEnd());
            hasRepeated = UIScreenWorldAttachmentFileWriter.RemoveRepeatedEntries(envelope);
            asset.Load(envelope);
        }
        catch (Exception ex)
        {
            problem = ex.Message;
            return false;
        }

        problem = string.Join(" ", asset.WorldAttachmentFormatErrors);
        return asset.WorldAttachmentFormatErrors.Count == 0;
    }

    private byte[] PrepareAsset(byte[] assetOnDisk)
        => assetOnDisk != null
            ? UIScreenWorldAttachmentFileWriter.Prepare(assetOnDisk, _currentDocument.WorldAttachments)
            : throw new InvalidOperationException("the file is not there, and the attachments to the world cannot be written.");

    /// <summary>The loaded asset takes what its file has now: it is the instance Play in the editor shows.</summary>
    private void MarkWorldAttachmentsSaved()
    {
        _savedWorldAttachments = _currentDocument.WorldAttachments;
        _hasRepeatedAttachments = false;
        _currentAsset.WorldAttachmentFormatErrors.Clear();
        _currentAsset.WorldAttachments.Clear();
        _currentAsset.WorldAttachments.AddRange(_savedWorldAttachments.Select(attachment => attachment.Clone()));
        _currentAsset.WorldAttachmentPreviewErrors.Clear();
    }

    /// <summary>
    /// Whether a reload from disk should actually happen: false only when all four byte arrays are known
    /// and both the XAML and the asset bytes on disk are unchanged from what was last loaded. A watcher
    /// event fires for a save this panel itself just performed through <see cref="TrySaveDocument"/> too
    /// (it is the same file being watched), so this comparison is what tells that apart from a real
    /// external change (T4.4, D13): a null in any position (nothing was ever loaded, or the current read
    /// failed) is treated as "reload" -- the safe default.
    /// </summary>
    internal static bool ShouldReload(byte[] xamlOnDisk, byte[] documentBytes, byte[] assetOnDisk, byte[] loadedAssetBytes)
    {
        if (xamlOnDisk == null || documentBytes == null || assetOnDisk == null || loadedAssetBytes == null)
        {
            return true;
        }

        return !xamlOnDisk.AsSpan().SequenceEqual(documentBytes) || !assetOnDisk.AsSpan().SequenceEqual(loadedAssetBytes);
    }

    internal static ExternalScreenChange DecideExternalChange(byte[] xamlOnDisk, byte[] loadedXaml, byte[] assetOnDisk,
        byte[] loadedAsset, bool isModified, byte[] announcedXaml, byte[] announcedAsset)
    {
        if (xamlOnDisk == null || assetOnDisk == null)
        {
            return ExternalScreenChange.Keep;
        }

        if (!ShouldReload(xamlOnDisk, loadedXaml, assetOnDisk, loadedAsset))
        {
            return ExternalScreenChange.None;
        }

        if (!isModified)
        {
            return ExternalScreenChange.Reload;
        }

        // ShouldReload is false only when both versions are known and equal: announced means nothing new to say.
        return ShouldReload(xamlOnDisk, announcedXaml, assetOnDisk, announcedAsset)
            ? ExternalScreenChange.KeepAndWarn
            : ExternalScreenChange.Keep;
    }

    internal static bool IsExternalConflict(byte[] xamlOnDisk, byte[] loadedXaml, byte[] assetOnDisk, byte[] loadedAsset,
        byte[] acceptedXaml, byte[] acceptedAsset)
        => IsFileConflict(xamlOnDisk, loadedXaml, acceptedXaml) || IsFileConflict(assetOnDisk, loadedAsset, acceptedAsset);

    // A file that is not there, or was never loaded, holds nothing a save could overwrite.
    private static bool IsFileConflict(byte[] onDisk, byte[] loaded, byte[] accepted)
        => onDisk != null && loaded != null
           && !onDisk.AsSpan().SequenceEqual(loaded)
           && (accepted == null || !onDisk.AsSpan().SequenceEqual(accepted));

    /// <summary>Whether another program changed the XAML or the asset file since this screen loaded or saved it, and
    /// that version was not accepted.</summary>
    internal bool HasExternalConflict()
    {
        // A screen that cannot be followed is compared where it was: the save then says why it is refused.
        TryFollowFiles(out _);
        return IsExternalConflict(TryReadBytes(_loadedSourceXamlPath), _loadedXamlBytes,
            TryReadBytes(_loadedAssetFilePath), _loadedAssetBytes, _acceptedXamlBytes, _acceptedAssetBytes);
    }

    /// <summary>The content of the two files now: what an overwrite question is asked about.</summary>
    internal ExternalScreenVersion ReadExternalVersion()
        => new(TryReadBytes(_loadedSourceXamlPath), TryReadBytes(_loadedAssetFilePath));

    /// <summary>The quoted paths of the files whose content in <paramref name="version"/> a save would overwrite.</summary>
    internal string DescribeChangedFiles(ExternalScreenVersion version)
    {
        bool xaml = IsFileConflict(version.Xaml, _loadedXamlBytes, _acceptedXamlBytes);
        bool asset = IsFileConflict(version.Asset, _loadedAssetBytes, _acceptedAssetBytes);
        if (xaml && asset)
        {
            return $"'{_loadedSourceXamlPath}' and '{_loadedAssetFilePath}'";
        }

        return $"'{(asset ? _loadedAssetFilePath : _loadedSourceXamlPath)}'";
    }

    /// <summary>Allows the next save to overwrite <paramref name="version"/>, and no other content.</summary>
    internal void AcceptExternalVersion(ExternalScreenVersion version)
    {
        _acceptedXamlBytes = version.Xaml;
        _acceptedAssetBytes = version.Asset;
    }

    /// <summary>Whether the open screen holds unsaved edits. Without it a screen counts as not modified.</summary>
    internal Func<bool> IsModifiedSource { get; set; }

    /// <summary>Fired after a shown screen was read from its files again, reopened or changed by another program: its nodes
    /// are new ones.</summary>
    internal event Action ReloadedFromDisk;

    /// <summary>Fired once per external version of a modified screen, whose edits are kept.</summary>
    internal event Action<string> ExternalChangeKept;

    /// <summary>
    /// Returns the screen-space <see cref="Microsoft.Xna.Framework.Rectangle"/> where the element mapped to
    /// <paramref name="nodeId"/> is drawn, or null if not found or not visible. The element is laid out without the
    /// preview scale, so its bounds go through the scale of the screen canvas (ADR-0277), then are clipped to the
    /// visible part of the frame — null when fully scrolled out.
    /// </summary>
    public Rectangle? GetElementBounds(DocumentNodeId nodeId)
        => _nodeMap.TryGetValue(nodeId, out var element) ? GetDrawnBounds(element) : null;

    /// <summary>The size of the element mapped to <paramref name="nodeId"/> in screen design pixels (the unit of the
    /// document), or null if not found.</summary>
    public Point? GetElementDesignSize(DocumentNodeId nodeId)
        => _nodeMap.TryGetValue(nodeId, out var element) ? element.LayoutBounds.Size : null;

    private Rectangle? GetDrawnBounds(MGElement element)
    {
        var layoutBounds = element.LayoutBounds;
        if (layoutBounds.Width <= 0 || layoutBounds.Height <= 0 || _screenCanvas == null || _screenFrame == null)
        {
            return null;
        }

        // Unscaled screen space is the layout space minus the scroll origin (MGElement.GetTransform).
        var origin = element.Origin;
        var unscaled = new Rectangle(layoutBounds.X - origin.X, layoutBounds.Y - origin.Y, layoutBounds.Width, layoutBounds.Height);
        var drawn = _layout.ToScreen(unscaled, ScreenPivot, _worldAttachments.GetTranslation(element));
        var visible = Rectangle.Intersect(drawn, _screenFrame.ActualLayoutBounds);
        return visible.Width > 0 && visible.Height > 0 ? visible : null;
    }

    /// <summary>The top-left corner of the screen canvas in unscaled screen space: the pivot of its scale.</summary>
    private Point ScreenPivot => _screenCanvas.LayoutBounds.Location - _screenCanvas.Origin;

    /// <summary>Test hook: the pivot of the screen scale.</summary>
    internal Point ScreenPivotForTests => ScreenPivot;

    /// <summary>Test hook: the laid-out bounds of the screen canvas, before its scale.</summary>
    internal Rectangle ScreenCanvasLayoutBoundsForTests => _screenCanvas?.LayoutBounds ?? Rectangle.Empty;

    /// <summary>Fired when the user clicks a control in the preview. Contains the best-fit <see cref="DocumentNodeId"/>, or null if no match.</summary>
    public event Action<DocumentNodeId?> NodePicked;

    /// <summary>Fired when the user drags a control to a new position. Args: nodeId, deltaX, deltaY.</summary>
    public event Action<DocumentNodeId, int, int> NodeMoveRequested;

    /// <summary>Fired when the user drags a resize handle. Args: nodeId, anchor, deltaX, deltaY.</summary>
    public event Action<DocumentNodeId, ResizeAnchor, int, int> NodeResizeRequested;

    /// <summary>The node that is currently selected in the editor, used to scope drag operations.</summary>
    public DocumentNodeId? SelectedNodeId { get; set; }

    // ─────────────────────────────────────────────────────────────────────
    //  R-01: Incremental property update (avoids full preview rebuild)
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Tries to apply a single property change directly to the live <see cref="MGElement"/>
    /// that maps to <paramref name="nodeId"/>, without triggering a full preview rebuild.
    /// <para/>
    /// Returns <c>true</c> when the patch was applied.
    /// Returns <c>false</c> when the element or property is not patchable — callers should
    /// fall back to <see cref="RefreshPreviewOnly"/> or <see cref="LoadDocumentDirectly"/>.
    /// </summary>
    public bool TryApplyPropertyUpdate(DocumentNodeId nodeId, string propertyName, string value)
    {
        if (!_nodeMap.TryGetValue(nodeId, out var element))
        {
            return false;
        }

        return MGElementPropertyApplier.TryApply(element, propertyName, value);
    }

    /// <summary>
    /// Rebuilds the preview from the current document without firing <see cref="DocumentLoaded"/>
    /// (hierarchy and inspector panels are NOT notified).  Used for lightweight refresh after
    /// property edits that fall through the incremental path.
    /// </summary>
    public void RefreshPreviewOnly()
    {
        if (_currentDocument == null)
        {
            return;
        }

        CreateContent();

        try
        {
            var (previewWindow, nodeMap, designTimeDataError) = BuildPreviewWithMapping(_currentDocument);
            _nodeMap = nodeMap;
            ShowPreviewWindow(previewWindow);
            UIDesignModeContext.EnterDesignTime();
            ReportDesignTimeDataOutcome("Preview refreshed.", designTimeDataError);
        }
        catch (Exception ex)
        {
            _nodeMap = new Dictionary<DocumentNodeId, MGElement>();
            ShowPreviewError("Preview refresh failed", ex.Message, string.Empty);
        }
    }

    /// <summary>
    /// Builds a preview for <paramref name="document"/>, passing <see cref="_currentAsset"/> and
    /// <see cref="_loadedAssetFilePath"/> to <see cref="UIScreenPreviewBuilder"/> so a design-time data file is
    /// loaded and bound (ADR-0038), when an asset is currently loaded.
    /// </summary>
    private (MGWindow Window, IReadOnlyDictionary<DocumentNodeId, MGElement> NodeMap, string DesignTimeDataError) BuildPreviewWithMapping(
        UIScreenDocument document)
    {
        // The layout is computed first: a root that is not a Window is wrapped at the window size in screen design pixels.
        RecomputeLayout();
        int width = _layout.ScreenWidth;
        int height = _layout.ScreenHeight;

        if (_currentAsset == null || string.IsNullOrWhiteSpace(_loadedAssetFilePath))
        {
            var (window, map) = _previewBuilder.BuildWithMapping(_window.GetDesktop(), document, width, height);
            return (window, map, null);
        }

        var (windowWithData, mapWithData) = _previewBuilder.BuildWithMapping(
            _window.GetDesktop(), document, _currentAsset, _loadedAssetFilePath, out var designTimeDataError, width, height);
        return (windowWithData, mapWithData, designTimeDataError);
    }

    /// <summary>Logs and appends a design-time data error (if any) to the status text, without replacing the
    /// preview surface -- the screen itself still built and rendered, just without a data context.</summary>
    private void ReportDesignTimeDataOutcome(string baseStatusMessage, string designTimeDataError)
    {
        if (string.IsNullOrWhiteSpace(designTimeDataError))
        {
            _statusText!.Text = baseStatusMessage + ScreenErrorsStatus();
            return;
        }

        Logs.WriteWarning($"UIScreen preview design-time data: {designTimeDataError}");
        _statusText!.Text = $"{baseStatusMessage} Design-time data: {FTTokenizer.EscapeMarkdown(designTimeDataError)}{ScreenErrorsStatus()}";
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Q-06: Zoom
    // ─────────────────────────────────────────────────────────────────────

    private void SetZoom(float factor)
    {
        _zoomFactor = Math.Clamp(factor, ZoomMin, ZoomMax);
        ApplyPreviewLayout();
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Frame and design scale (ADR-0277)
    // ─────────────────────────────────────────────────────────────────────

    private void RecomputeLayout()
        => _layout = UIScreenPreviewLayout.Compute(_previewWidth, _previewHeight, _zoomFactor, VirtualResolutionSource?.Invoke());

    /// <summary>Applies the current resolution and zoom: rebuilds the screen only when a wrapped root (not a Window) gets
    /// another size, otherwise resizes the frame and rescales the drawn screen. Reports the result on the status line.</summary>
    private void ApplyPreviewLayout()
    {
        var previous = _layout;
        RecomputeLayout();

        bool wrapperSizeChanged = previous.ScreenWidth != _layout.ScreenWidth || previous.ScreenHeight != _layout.ScreenHeight;
        if (_currentDocument != null && wrapperSizeChanged && !IsWindowRoot(_currentDocument))
        {
            RefreshPreviewOnly();
        }
        else
        {
            ApplyLayoutToFrame();
        }

        ReportPreviewLayout();
    }

    private static bool IsWindowRoot(UIScreenDocument document)
        => string.Equals(document.Root?.ControlType, "Window", StringComparison.Ordinal);

    /// <summary>
    /// Adds the built preview window to the screen canvas, where <see cref="PlacePreviewWindow"/> puts it. A screen that
    /// fills the view (ADR-0278) is at the canvas corner, and sized by <see cref="ApplyFillToPreviewWindow"/>.
    /// </summary>
    private void ShowPreviewWindow(MGWindow previewWindow)
    {
        ReadAnimations(previewWindow);
        ReadWorldAttachments(previewWindow);
        previewWindow.IsHitTestVisible = false;
        _shownPreviewWindow = previewWindow;
        _screenCanvas!.TryRemoveAll();
        if (IsFillViewPreview(previewWindow))
        {
            // As DataDrivenScreen does: MGUI clamps the window size to these bounds, declared or default.
            previewWindow.MinWidth = null;
            previewWindow.MinHeight = null;
            previewWindow.MaxWidth = null;
            previewWindow.MaxHeight = null;
            _screenCanvas.TryAddChild(previewWindow, 0, 0);
        }
        else
        {
            _declaredWindowPosition = previewWindow.TopLeft;
            _declaredWindowSize = new Point(
                previewWindow.PreferredWidth ?? previewWindow.WindowWidth,
                previewWindow.PreferredHeight ?? previewWindow.WindowHeight);

            // The canvas alone places the window. A Left or Top kept on it, or a change of them not yet applied, would move
            // its content a second time at its first update: both are zeroed and applied before the first layout.
            previewWindow.TopLeft = Point.Zero;
            previewWindow.ValidateWindowSizeAndPosition();
            _screenCanvas.TryAddChild(previewWindow, 0, 0);
        }

        if (!ReferenceEquals(_previewSurface!.Content, _screenFrame))
        {
            _previewSurface.SetContent(_screenFrame);
        }

        ApplyLayoutToFrame();
    }

    private void ApplyLayoutToFrame()
    {
        if (_screenFrame == null)
        {
            return;
        }

        _screenFrame.PreferredWidth = _layout.FrameWidth;
        _screenFrame.PreferredHeight = _layout.FrameHeight;
        _screenCanvas!.PreferredWidth = _layout.ScreenWidth;
        _screenCanvas.PreferredHeight = _layout.ScreenHeight;
        _screenCanvas.RenderTransform.Scale = new Vector2(_layout.DrawScale);
        ApplyFillToPreviewWindow();
        PlacePreviewWindow();
    }

    /// <summary>
    /// Puts the window where the game puts it in a view of the preview resolution: from its screen alignment and margin, else
    /// at its Left and Top. <see cref="MGWindow.ApplyScreenPlacement"/> is not used: it places against the desktop, which here
    /// is the whole editor.
    /// </summary>
    private void PlacePreviewWindow()
    {
        var window = _shownPreviewWindow;
        if (window == null || IsFillViewPreview(window))
        {
            _previewWindowPosition = Point.Zero;
            return;
        }

        var position = _declaredWindowPosition;
        var margin = window.ScreenMargin;
        if (window.ScreenHorizontalAlignment is { } horizontal)
        {
            int available = Math.Max(0, _layout.ScreenWidth - margin.Left - margin.Right);
            int width = horizontal == HorizontalAlignment.Stretch ? available : Math.Min(_declaredWindowSize.X, available);
            window.WindowWidth = width;
            window.PreferredWidth = width;
            position.X = horizontal switch
            {
                HorizontalAlignment.Right => _layout.ScreenWidth - margin.Right - width,
                HorizontalAlignment.Center => margin.Left + (available - width) / 2,
                _ => margin.Left,
            };
        }

        if (window.ScreenVerticalAlignment is { } vertical)
        {
            int available = Math.Max(0, _layout.ScreenHeight - margin.Top - margin.Bottom);
            int height = vertical == VerticalAlignment.Stretch ? available : Math.Min(_declaredWindowSize.Y, available);
            window.WindowHeight = height;
            window.PreferredHeight = height;
            position.Y = vertical switch
            {
                VerticalAlignment.Bottom => _layout.ScreenHeight - margin.Bottom - height,
                VerticalAlignment.Center => margin.Top + (available - height) / 2,
                _ => margin.Top,
            };
        }

        _previewWindowPosition = position;
        MGCanvas.SetLeft(window, position.X);
        MGCanvas.SetTop(window, position.Y);
    }

    /// <summary>True when the shown window is the root of a screen whose envelope sets <c>fill_view</c> (ADR-0278).</summary>
    private bool IsFillViewPreview(MGWindow previewWindow)
        => previewWindow != null && _currentAsset is { FillView: true } && _currentDocument != null && IsWindowRoot(_currentDocument);

    /// <summary>
    /// A screen that fills the view takes, in design pixels, the size the game gives it in a window of the preview resolution:
    /// <see cref="VirtualResolutionLayout.ComputeFill"/> at the design scale of the layout, floored as at runtime. The canvas,
    /// rounded up, holds it whole.
    /// </summary>
    private void ApplyFillToPreviewWindow()
    {
        if (!IsFillViewPreview(_shownPreviewWindow))
        {
            return;
        }

        // Nested in the canvas, the window is laid out at its preferred size, which its XAML Width and Height set: both
        // that and the window size are written.
        var fill = VirtualResolutionLayout.ComputeFill(_previewWidth, _previewHeight, _layout.DesignScale);
        _shownPreviewWindow.WindowWidth = fill.DesignSize.X;
        _shownPreviewWindow.WindowHeight = fill.DesignSize.Y;
        _shownPreviewWindow.PreferredWidth = fill.DesignSize.X;
        _shownPreviewWindow.PreferredHeight = fill.DesignSize.Y;
    }

    /// <summary>The root window of the screen shown in the preview, for the tests.</summary>
    internal MGWindow ShownPreviewWindowForTests => _shownPreviewWindow;

    /// <summary>The status line, for the tests.</summary>
    internal string StatusTextForTests => _statusText?.Text;

    private string PreviewLayoutText()
        => $"Preview: {_previewWidth}×{_previewHeight}, UI ×{_layout.DesignScale}, zoom {_zoomFactor * 100:F0}%";

    private void ReportPreviewLayout()
    {
        if (_statusText != null)
        {
            _statusText.Text = PreviewLayoutText() + ScreenErrorsStatus();
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Q-08: Export as PNG
    // ─────────────────────────────────────────────────────────────────────

    private void ExportAsPng()
    {
        // Request export via event so Game1 can supply a RenderTarget and GraphicsDevice
        ExportPngRequested?.Invoke();
    }

    /// <summary>Fired when the user requests a PNG export.  Game1 handles the actual rendering.</summary>
    public event Action ExportPngRequested;

    // ─────────────────────────────────────────────────────────────────────
    //  Q-03: Cursor coordinate display
    // ─────────────────────────────────────────────────────────────────────

    private void OnPreviewMouseMoved(object sender, BaseMouseMovedEventArgs e)
    {
        if (_coordinateText == null)
        {
            return;
        }

        // Screen design pixels from the screen's top-left corner (ADR-0277), over the visible frame.
        var pos = e.CurrentPosition;
        var frame = _screenFrame?.ActualLayoutBounds ?? Rectangle.Empty;
        if (_screenCanvas != null && frame.Contains(pos))
        {
            var pivot = ScreenPivot;
            int x = (int)MathF.Floor((pos.X - pivot.X) / _layout.DrawScale);
            int y = (int)MathF.Floor((pos.Y - pivot.Y) / _layout.DrawScale);
            _coordinateText.SetText($"x:{x}  y:{y}", MGTextInvalidationMode.ReflowLocal);
        }
        else
        {
            _coordinateText.SetText(string.Empty, MGTextInvalidationMode.ReflowLocal);
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Document loading
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Rebuilds the preview from an already-parsed document without re-reading from disk.
    /// Called after in-memory edits (e.g. node deletion). Fires <see cref="DocumentLoaded"/>.
    /// </summary>
    public void LoadDocumentDirectly(UIScreenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        CreateContent();

        // The panel owns the document whatever the preview does: a preview that cannot be built must not lose the
        // edits, which stay undoable and savable.
        _currentDocument = document;

        try
        {
            var (previewWindow, nodeMap, designTimeDataError) = BuildPreviewWithMapping(document);
            _nodeMap = nodeMap;
            ShowPreviewWindow(previewWindow);
            UIDesignModeContext.EnterDesignTime();
            ReportDesignTimeDataOutcome("Preview rebuilt.", designTimeDataError);
            DocumentLoaded?.Invoke(document);
        }
        catch (Exception ex)
        {
            _nodeMap = new Dictionary<DocumentNodeId, MGElement>();
            DocumentLoaded?.Invoke(document);
            ShowPreviewError("Preview rebuild failed", ex.Message, string.Empty);
            _statusText!.Text = "Preview rebuild failed.";
        }
    }

    public void LoadAsset(UIScreenAsset asset, string assetFilePath)
    {
        ArgumentNullException.ThrowIfNull(asset);

        CreateContent();

        _titleText!.Text = EditorMarkup.Bold(asset.Name);
        _sourceText!.Text = FTTokenizer.EscapeMarkdown($"{asset.FileName} -> {asset.SourceXamlFile}");

        // Whatever called it (a reopening or a change on disk), a document already shown is replaced by new nodes.
        bool replacesDocument = _currentDocument != null;
        bool documentParsed = false;
        try
        {
            var sourceXamlPath = ResolveSourceXamlPath(asset, assetFilePath);

            // A newly opened asset starts at its own preview resolution (ADR-0277); a reload of the same asset keeps the
            // resolution the user chose. The asset is never written from here.
            bool isNewAsset = !string.Equals(_loadedAssetFilePath, assetFilePath, StringComparison.OrdinalIgnoreCase);
            if (isNewAsset && asset.PreviewResolution.X > 0 && asset.PreviewResolution.Y > 0)
            {
                _previewWidth = asset.PreviewResolution.X;
                _previewHeight = asset.PreviewResolution.Y;
            }

            if (isNewAsset)
            {
                _selectedAnimationIndex = 0;
            }

            ConfigureWatchers(assetFilePath, sourceXamlPath);
            _loadedRelativePath = string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath)
                ? null
                : Path.GetRelativePath(EngineEnvironment.ProjectPath, assetFilePath);
            _loadedCatalogId = _loadedRelativePath == null ? Guid.Empty : OpenAssetFile.CatalogIdOf(_loadedRelativePath);
            _loadedAssetFilePath = assetFilePath;
            _loadedSourceXamlPath = sourceXamlPath;
            _loadedAssetBytes = File.ReadAllBytes(assetFilePath);
            _acceptedXamlBytes = null;
            _acceptedAssetBytes = null;
            _currentAsset = asset;

            var document = _xamlParser.ParseFile(sourceXamlPath);
            // The first entry of an element is the one the editor shows and writes back.
            document.SetWorldAttachments(asset.WorldAttachments.DistinctBy(attachment => attachment.Element));
            _savedWorldAttachments = document.WorldAttachments;
            // Written again only when that makes the file readable: a save of the XAML must not wait for a repair by hand.
            bool isRepairable = TryReadWithoutRepeats(_loadedAssetBytes, out _, out bool hasRepeated, out _);
            _hasRepeatedAttachments = hasRepeated && isRepairable;
            _loadedXamlBytes = File.ReadAllBytes(sourceXamlPath);
            _currentDocument = document;
            documentParsed = true;
            DocumentLoaded?.Invoke(document);

            string fontError = HoldFontsOf(asset);
            var (previewWindow, nodeMap, designTimeDataError) = BuildPreviewWithMapping(document);
            _nodeMap = nodeMap;
            ShowPreviewWindow(previewWindow);
            string loaded = $"Loaded {FTTokenizer.EscapeMarkdown(Path.GetFileName(sourceXamlPath))}. {PreviewLayoutText()}";
            if (fontError != null)
            {
                loaded += $" Fonts: {FTTokenizer.EscapeMarkdown(fontError)}";
            }

            if (hasRepeated)
            {
                string repeated = isRepairable
                    ? "world_attachments names an element twice: the first entry is used. Change the screen and save it to write only that one."
                    : "world_attachments names an element twice and has other errors: the file is not rewritten, correct it by hand.";
                Logs.WriteWarning($"'{assetFilePath}': {repeated}");
                loaded += $" {repeated}";
            }

            foreach (string rootError in RootErrors())
            {
                Logs.WriteWarning($"'{sourceXamlPath}': {rootError}");
            }

            ReportDesignTimeDataOutcome(loaded, designTimeDataError);
        }
        catch (Exception ex)
        {
            _nodeMap = new Dictionary<DocumentNodeId, MGElement>();
            // A parsed document is kept when only its preview fails.
            if (!documentParsed)
            {
                _currentDocument = null;
                _currentAsset = null;
                DocumentLoaded?.Invoke(null);
            }

            ShowPreviewError("Preview unavailable", ex.Message, asset.SourceXamlFile);
            _statusText!.Text = "Preview build failed.";
        }

        if (replacesDocument)
        {
            ReloadedFromDisk?.Invoke();
        }
    }

    public void Update()
    {
        string reloadReason = null;

        lock (_reloadSync)
        {
            if (_reloadRequested)
            {
                _reloadRequested = false;
                reloadReason = _reloadReason;
                _reloadReason = string.Empty;
            }
        }

        if (!string.IsNullOrWhiteSpace(reloadReason))
        {
            ReloadFromDisk(reloadReason);
        }
    }

    internal void ReloadFromDisk(string reloadReason)
    {
        if (string.IsNullOrWhiteSpace(_loadedAssetFilePath))
        {
            return;
        }

        if (!TryFollowFiles(out string followError))
        {
            Logs.WriteWarning(followError);
            _statusText!.Text = FTTokenizer.EscapeMarkdown(followError);
            return;
        }

        var xamlOnDisk = TryReadBytes(_loadedSourceXamlPath);
        var assetOnDisk = TryReadBytes(_loadedAssetFilePath);
        var change = DecideExternalChange(xamlOnDisk, _loadedXamlBytes, assetOnDisk, _loadedAssetBytes,
            _currentDocument != null && IsModifiedSource?.Invoke() == true, _announcedXamlBytes, _announcedAssetBytes);

        // A document that failed to load has nothing to keep: it is loaded again whatever could be read.
        if (_currentDocument == null && change != ExternalScreenChange.None)
        {
            change = ExternalScreenChange.Reload;
        }

        if (change == ExternalScreenChange.KeepAndWarn)
        {
            _announcedXamlBytes = xamlOnDisk;
            _announcedAssetBytes = assetOnDisk;
            string message = $"{DescribeChangedFiles(new ExternalScreenVersion(xamlOnDisk, assetOnDisk))} changed on disk. "
                             + "The unsaved edits are kept: saving will ask first.";
            Logs.WriteWarning(message);
            _statusText!.Text = FTTokenizer.EscapeMarkdown(message);
            ExternalChangeKept?.Invoke(message);
            return;
        }

        if (change != ExternalScreenChange.Reload)
        {
            Logs.WriteDebug($"Skipped UI screen preview reload ({reloadReason}).");
            return;
        }

        try
        {
            var asset = ReadAssetFromFile(_loadedAssetFilePath);
            // Parsed before anything is replaced: a file being written keeps the shown document, and the next change retries.
            if (_currentDocument != null)
            {
                _xamlParser.ParseFile(ResolveSourceXamlPath(asset, _loadedAssetFilePath));
            }

            LoadAsset(asset, _loadedAssetFilePath);
            Logs.WriteInfo($"Reloaded UI screen preview '{asset.Name}' ({reloadReason}).");
            _statusText!.Text = $"Reloaded ({FTTokenizer.EscapeMarkdown(reloadReason)})";
        }
        catch (Exception ex)
        {
            Logs.WriteException(new Exception($"Failed to reload UI screen preview '{_loadedAssetFilePath}' ({reloadReason}).", ex));
            if (_currentDocument == null)
            {
                ShowPreviewError("Preview reload failed", ex.Message, _loadedSourceXamlPath ?? _loadedAssetFilePath ?? string.Empty);
            }

            _statusText!.Text = "Preview reload failed.";
        }
    }

    // Moves the loaded paths to where the catalog has the screen now, with the XAML the moved .uiscreen names; the XAML it was
    // loaded from is kept only when that name reaches no file. False, with a message, when the screen cannot be told: nothing may then be written.
    private bool TryFollowFiles(out string errorMessage)
    {
        errorMessage = null;
        if (_loadedRelativePath == null)
        {
            return true;
        }

        string relativePath = _loadedRelativePath;
        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref relativePath, out errorMessage))
        {
            return false;
        }

        if (string.Equals(relativePath, _loadedRelativePath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string assetFilePath = Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, relativePath));
        string sourceXamlPath;
        try
        {
            // The XAML is the one the asset names where it is now: a file left or put back at the old place is not its own.
            // A screen that did not open has no asset yet: it is read there.
            sourceXamlPath = ResolveSourceXamlPath(_currentAsset ?? ReadAssetFromFile(assetFilePath), assetFilePath);
        }
        catch (FileNotFoundException) when (File.Exists(_loadedSourceXamlPath))
        {
            // Only the .uiscreen was moved and it no longer reaches its XAML: the one it was loaded from is still the only one.
            sourceXamlPath = _loadedSourceXamlPath;
        }
        catch (Exception exception)
        {
            errorMessage = $"Cannot use {relativePath}: its XAML file is not where it was. {exception.Message}";
            return false;
        }

        ConfigureWatchers(assetFilePath, sourceXamlPath);
        _loadedRelativePath = relativePath;
        _loadedAssetFilePath = assetFilePath;
        _loadedSourceXamlPath = sourceXamlPath;
        return true;
    }

    private static byte[] TryReadBytes(string path)
    {
        TryReadFile(path, out var bytes);
        return bytes;
    }

    // False when the file cannot be read; true with null bytes when there is no file.
    private static bool TryReadFile(string path, out byte[] bytes)
    {
        bytes = null;
        if (string.IsNullOrWhiteSpace(path))
        {
            return true;
        }

        try
        {
            bytes = File.ReadAllBytes(path);
            return true;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void ShowPreviewError(string title, string message, string sourcePath)
    {
        DropAnimations();
        _worldAttachments = UIScreenPreviewWorldAttachments.None;

        var errorPanel = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 8,
            Padding = new Thickness(8),
            PreferredWidth = 520,
        };

        errorPanel.TryAddChild(new MGTextBlock(_window, $"[b][c=Orange]{FTTokenizer.EscapeMarkdown(title)}")
        {
            WrapText = true,
        });

        errorPanel.TryAddChild(new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(message))
        {
            WrapText = true,
        });

        if (!string.IsNullOrWhiteSpace(sourcePath))
        {
            errorPanel.TryAddChild(new MGTextBlock(_window, $"Source: {FTTokenizer.EscapeMarkdown(sourcePath)}")
            {
                WrapText = true,
                Opacity = 0.8f,
            });
        }

        errorPanel.TryAddChild(new MGTextBlock(_window, "Save the asset or its XAML source again to trigger a full preview rebuild.")
        {
            WrapText = true,
            Opacity = 0.85f,
        });

        var clipboardText = string.IsNullOrWhiteSpace(sourcePath)
            ? $"{title}\n{message}"
            : $"{title}\n{message}\nSource: {sourcePath}";

        var copyButton = new MGButton(_window, _ => EditorClipboard.Copy(clipboardText))
        {
            Padding = new Thickness(6, 2, 6, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        copyButton.SetContent(new MGTextBlock(_window, "Copy error"));
        errorPanel.TryAddChild(copyButton);

        _previewSurface!.SetContent(errorPanel);
    }

    private void ConfigureWatchers(string assetFilePath, string sourceXamlPath)
    {
        ConfigureWatcher(ref _assetWatcher, assetFilePath);
        ConfigureWatcher(ref _sourceXamlWatcher, sourceXamlPath);
    }

    private void ConfigureWatcher(ref FileSystemWatcher watcher, string filePath)
    {
        string fullPath = Path.GetFullPath(filePath);
        string directory = Path.GetDirectoryName(fullPath) ?? throw new InvalidOperationException("Watcher path must have a directory.");
        string fileName = Path.GetFileName(fullPath);

        if (watcher != null)
        {
            bool sameWatcher = string.Equals(watcher.Path, directory, StringComparison.OrdinalIgnoreCase)
                && string.Equals(watcher.Filter, fileName, StringComparison.OrdinalIgnoreCase);
            if (sameWatcher)
            {
                return;
            }

            watcher.EnableRaisingEvents = false;
            watcher.Changed -= OnWatchedFileChanged;
            watcher.Created -= OnWatchedFileChanged;
            watcher.Deleted -= OnWatchedFileChanged;
            watcher.Renamed -= OnWatchedFileRenamed;
            watcher.Dispose();
        }

        watcher = new FileSystemWatcher(directory, fileName)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.Size,
            IncludeSubdirectories = false,
        };
        watcher.Changed += OnWatchedFileChanged;
        watcher.Created += OnWatchedFileChanged;
        watcher.Deleted += OnWatchedFileChanged;
        watcher.Renamed += OnWatchedFileRenamed;
        watcher.EnableRaisingEvents = true;
    }

    private void OnWatchedFileChanged(object sender, FileSystemEventArgs e)
    {
        RequestReload($"{e.ChangeType}: {Path.GetFileName(e.FullPath)}");
    }

    private void OnWatchedFileRenamed(object sender, RenamedEventArgs e)
    {
        RequestReload($"Renamed: {Path.GetFileName(e.OldFullPath)} -> {Path.GetFileName(e.FullPath)}");
    }

    private void RequestReload(string reason)
    {
        lock (_reloadSync)
        {
            _reloadRequested = true;
            _reloadReason = reason;
        }
    }

    private static UIScreenAsset ReadAssetFromFile(string assetFilePath)
    {
        var document = JsonHelper.ParseObject(File.ReadAllText(assetFilePath));
        if (document["source_xaml_file"] == null)
        {
            throw new InvalidOperationException("UIScreen asset is missing 'source_xaml_file'.");
        }

        var asset = new UIScreenAsset();
        asset.Load(document);
        asset.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, assetFilePath);
        return asset;
    }

    private static string ResolveSourceXamlPath(UIScreenAsset asset, string assetFilePath)
    {
        if (string.IsNullOrWhiteSpace(asset.SourceXamlFile))
        {
            throw new InvalidOperationException("UIScreen asset is missing 'SourceXamlFile'.");
        }

        if (Path.IsPathRooted(asset.SourceXamlFile))
        {
            if (!File.Exists(asset.SourceXamlFile))
            {
                throw new FileNotFoundException("UIScreen XAML file not found.", asset.SourceXamlFile);
            }

            return asset.SourceXamlFile;
        }

        var assetDirectory = Path.GetDirectoryName(assetFilePath);
        if (!string.IsNullOrWhiteSpace(assetDirectory))
        {
            var relativeToAsset = Path.GetFullPath(Path.Combine(assetDirectory, asset.SourceXamlFile));
            if (File.Exists(relativeToAsset))
            {
                return relativeToAsset;
            }
        }

        var relativeToProject = Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, asset.SourceXamlFile));
        if (File.Exists(relativeToProject))
        {
            return relativeToProject;
        }

        throw new FileNotFoundException("UIScreen XAML file not found.", asset.SourceXamlFile);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Screen animations (ui_animations)
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Stops the animation of the former preview window and reads the shown screen's animations on
    /// <paramref name="previewWindow"/>. The selection is kept by its position when the screen still has it.
    /// </summary>
    private void ReadAnimations(MGWindow previewWindow)
    {
        _animations.Stop();
        _animations = _currentAsset != null && _currentDocument != null
            ? UIScreenPreviewAnimations.Read(_currentAsset, _currentDocument, previewWindow, _nodeMap)
            : UIScreenPreviewAnimations.None;

        foreach (string error in _animations.Errors)
        {
            Logs.WriteWarning($"UIScreen preview: {error}");
        }

        if (_selectedAnimationIndex >= _animations.Entries.Count)
        {
            _selectedAnimationIndex = 0;
        }

        RefreshAnimationControls();
    }

    private void DropAnimations()
    {
        _animations.Stop();
        _animations = UIScreenPreviewAnimations.None;
        RefreshAnimationControls();
    }

    /// <summary>The row shows only for a screen that declares animations; Play is offered only for one that was read.</summary>
    private void RefreshAnimationControls()
    {
        if (_animationRow == null)
        {
            return;
        }

        var entries = _animations.Entries;
        _animationRow.Visibility = entries.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (entries.Count == 0)
        {
            _animationPickText.Text = string.Empty;
            _animationPlayButton.IsEnabled = false;
            return;
        }

        var entry = entries[_selectedAnimationIndex];
        string label = FTTokenizer.EscapeMarkdown(entry.Name ?? string.Empty);
        _animationPickText.Text = entry.CanPlay ? label : $"[c=Orange]{label} (invalid)[/c]";
        _animationPickButton.IsEnabled = entries.Count > 1;
        _animationPlayButton.IsEnabled = entry.CanPlay;
    }

    /// <summary>The refused animations and attachments to the world, each named, as a suffix of the status line; empty when there are none.</summary>
    private string ScreenErrorsStatus()
    {
        string errors = string.Join(" ", _animations.Errors.Concat(WorldAttachmentErrors()).Concat(RootErrors()));
        return errors.Length == 0 ? string.Empty : $" {FTTokenizer.EscapeMarkdown(errors)}";
    }

    // The game opens a Window and what derives from it, such as a ToolTip.
    private static bool IsWindowType(string controlType)
    {
        var window = typeof(MGUI.Core.UI.XAML.Window);
        var type = window.Assembly.GetType($"{window.Namespace}.{controlType}");
        return type != null && window.IsAssignableFrom(type);
    }

    // The preview wraps another root in a window of its own, so it shows a screen the game cannot open.
    private IEnumerable<string> RootErrors()
    {
        string rootType = _currentDocument?.Root?.ControlType;
        if (rootType != null && !IsWindowType(rootType))
        {
            yield return $"The root is '{rootType}': the game cannot open this screen, its root must be a 'Window'.";
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Elements attached to the world (world_attachments, ADR-0435)
    // ─────────────────────────────────────────────────────────────────────

    private void ReadWorldAttachments(MGWindow previewWindow)
    {
        _worldAttachments = _currentDocument != null
            ? UIScreenPreviewWorldAttachments.Read(_currentDocument, previewWindow, _nodeMap)
            : UIScreenPreviewWorldAttachments.None;

        foreach (string error in WorldAttachmentErrors())
        {
            Logs.WriteWarning($"UIScreen preview: {error}");
        }
    }

    /// <summary>What the envelope has wrong in <c>world_attachments</c>, then what its elements have.</summary>
    private IEnumerable<string> WorldAttachmentErrors()
        => _currentAsset == null
            ? _worldAttachments.Errors
            : _currentAsset.WorldAttachmentFormatErrors.Concat(_currentAsset.WorldAttachmentPreviewErrors).Concat(_worldAttachments.Errors);

    /// <summary>Puts the attached elements on their preview point. Runs before each draw of the preview, and lays nothing out.</summary>
    internal void PlaceWorldAttachments() => _worldAttachments.Place(in _layout, IsFillViewPreview(_shownPreviewWindow), _previewWindowPosition);

    /// <summary>True when a drag cannot move the node: the preview point says where it is, not its place in the document.</summary>
    private bool IsPlacedByAttachment(DocumentNodeId nodeId)
        => _nodeMap.TryGetValue(nodeId, out var element) && _worldAttachments.IsAttached(element);

    private void SelectNextAnimation()
    {
        int count = _animations.Entries.Count;
        if (count == 0)
        {
            return;
        }

        _selectedAnimationIndex = (_selectedAnimationIndex + 1) % count;
        RefreshAnimationControls();
    }

    /// <summary>Plays the selected animation on the editor desktop, whose clock advances with the elapsed time. Its
    /// completed command is never run.</summary>
    private void PlaySelectedAnimation()
    {
        var entries = _animations.Entries;
        if (_selectedAnimationIndex < entries.Count && entries[_selectedAnimationIndex].CanPlay)
        {
            _animations.Play(_selectedAnimationIndex);
        }
    }

    /// <summary>Rebuilds the preview from the document, as after an edit: the elements show the document's values.</summary>
    private void ResetAnimation() => RefreshPreviewOnly();

    /// <summary>The animations read on the shown preview window, for the tests.</summary>
    internal UIScreenPreviewAnimations AnimationsForTests => _animations;

    /// <summary>Whether the animation row shows, and whether Play is offered, for the tests.</summary>
    internal (bool RowVisible, bool CanPlay) AnimationControlsForTests
        => (_animationRow?.Visibility == Visibility.Visible, _animationPlayButton?.IsEnabled == true);

    /// <summary>Test hooks for the animation buttons.</summary>
    internal void SelectNextAnimationForTests() => SelectNextAnimation();

    internal void PlaySelectedAnimationForTests() => PlaySelectedAnimation();

    internal void ResetAnimationForTests() => ResetAnimation();

    // ─────────────────────────────────────────────────────────────────────
    //  Resolution preset
    // ─────────────────────────────────────────────────────────────────────

    private void SetPreviewResolution(int width, int height)
    {
        if (_previewWidth == width && _previewHeight == height) return;
        _previewWidth = width;
        _previewHeight = height;
        ApplyPreviewLayout();
    }

    /// <summary>Test hook for the resolution buttons.</summary>
    internal void SetPreviewResolutionForTests(int width, int height) => SetPreviewResolution(width, height);

    /// <summary>Test hook for the zoom buttons.</summary>
    internal void SetZoomForTests(float factor) => SetZoom(factor);

    // ─────────────────────────────────────────────────────────────────────
    //  Preview picking
    // ─────────────────────────────────────────────────────────────────────

    private void OnPreviewClicked(object sender, BaseMousePressedEventArgs e)
    {
        var click = e.Position;

        // Reset any pending resize captured from a previous press.
        _pendingResizeNodeId = null;
        _pendingResizeAnchor = null;

        // If the click lands on a resize handle of the currently-selected element:
        // – capture the anchor now (at press time, so DragStart doesn't need to recompute
        //   against possibly-stale bounds or coordinates);
        // – do NOT re-run the picker so the selection stays on the element whose handle
        //   was clicked.
        if (SelectedNodeId.HasValue)
        {
            var selBounds = GetElementBounds(SelectedNodeId.Value);
            if (selBounds.HasValue)
            {
                var anchor = GetResizeAnchor(selBounds.Value, click);
                if (anchor.HasValue)
                {
                    _pendingResizeNodeId = SelectedNodeId;
                    _pendingResizeAnchor = anchor;
                    return; // Don't re-select; DragStart will use the pending values.
                }
            }
        }

        DocumentNodeId? bestId = null;
        var bestArea = int.MaxValue;
        var bestDepth = -1;

        foreach (var (nodeId, element) in _nodeMap)
        {
            // Drawn bounds: scaled like the screen canvas (ADR-0277), scrolled, clipped to the visible frame.
            if (GetDrawnBounds(element) is not { } bounds || !bounds.Contains(click))
            {
                continue;
            }

            var area  = bounds.Width * bounds.Height;
            var depth = _currentDocument != null ? GetNodeDepth(_currentDocument, nodeId) : 0;

            // Prefer the node that is smaller in area; break ties by picking the deeper tree node
            if (area < bestArea || (area == bestArea && depth > bestDepth))
            {
                bestId    = nodeId;
                bestArea  = area;
                bestDepth = depth;
            }
        }

        NodePicked?.Invoke(bestId);
    }

    private static int GetNodeDepth(UIScreenDocument document, DocumentNodeId id)
    {
        static int Recurse(UIScreenNode node, DocumentNodeId target, int depth)
        {
            if (node.Id == target)
            {
                return depth;
            }

            foreach (var child in node.Children)
            {
                var result = Recurse(child, target, depth + 1);
                if (result >= 0)
                {
                    return result;
                }
            }

            return -1;
        }

        return document.Root != null ? Recurse(document.Root, id, 0) : -1;
    }

    /// <summary>Returns the <see cref="ResizeAnchor"/> whose hit-zone contains <paramref name="pos"/>,
    /// or <c>null</c> if the position is not on any corner handle.</summary>
    private ResizeAnchor? GetResizeAnchor(Rectangle r, Point pos)
    {
        int h = ResizeHandleSize;
        if (new Rectangle(r.Left,       r.Top,        h, h).Contains(pos)) return ResizeAnchor.TopLeft;
        if (new Rectangle(r.Right - h,  r.Top,        h, h).Contains(pos)) return ResizeAnchor.TopRight;
        if (new Rectangle(r.Left,       r.Bottom - h, h, h).Contains(pos)) return ResizeAnchor.BottomLeft;
        if (new Rectangle(r.Right - h,  r.Bottom - h, h, h).Contains(pos)) return ResizeAnchor.BottomRight;
        return null;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Drag — move and resize
    // ─────────────────────────────────────────────────────────────────────

    private void OnPreviewDragStart(object sender, BaseMouseDragStartEventArgs e)
    {
        if (!e.IsLMB)
        {
            _draggingNodeId = null;
            return;
        }

        // Fast path: anchor was captured at LMBPress time (most reliable — avoids
        // re-comparing a possibly-stale position against updated layout bounds).
        if (_pendingResizeNodeId.HasValue)
        {
            _draggingNodeId  = _pendingResizeNodeId;
            _resizeAnchor    = _pendingResizeAnchor;
            _pendingResizeNodeId = null;
            _pendingResizeAnchor = null;
            return;
        }

        // Slow path: no pre-captured handle — use selected node for a move drag.
        if (!SelectedNodeId.HasValue)
        {
            _draggingNodeId = null;
            return;
        }

        var nodeId = SelectedNodeId.Value;
        if (GetElementBounds(nodeId) == null || IsPlacedByAttachment(nodeId))
        {
            _draggingNodeId = null;
            return;
        }

        _resizeAnchor   = null;   // move drag
        _draggingNodeId = nodeId;
    }

    private void OnPreviewDragEnd(object sender, BaseMouseDragEndEventArgs e)
    {
        if (!e.IsLMB || _draggingNodeId == null)
        {
            _draggingNodeId = null;
            return;
        }

        var nodeId = _draggingNodeId.Value;
        _draggingNodeId = null;

        var delta = e.PositionDelta;
        if (Math.Abs(delta.X) < MinDragThreshold && Math.Abs(delta.Y) < MinDragThreshold)
        {
            return; // ignore noise
        }

        // The mouse moves in editor pixels; the document is in screen design pixels (ADR-0277).
        int designDeltaX = _layout.ToDesignDelta(delta.X);
        int designDeltaY = _layout.ToDesignDelta(delta.Y);
        if (designDeltaX == 0 && designDeltaY == 0)
        {
            return;
        }

        if (_resizeAnchor.HasValue)
        {
            NodeResizeRequested?.Invoke(nodeId, _resizeAnchor.Value, designDeltaX, designDeltaY);
        }
        else
        {
            NodeMoveRequested?.Invoke(nodeId, designDeltaX, designDeltaY);
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Selection / grid overlay — drawn via MGUI's draw pipeline so
    //  visibility is automatically managed by the element's LayoutBounds.
    //  OnEndingDraw fires only when _previewSurface is actually drawn,
    //  so the overlay never appears on background tabs.
    // ─────────────────────────────────────────────────────────────────────

    private void OnPreviewSurfaceEndingDraw(object sender, MGElement.MGElementDrawEventArgs e)
    {
        if (ShowGrid)
            DrawGridOverlay(e.DA);
        if (_selectionService != null)
            DrawSelectionHighlights(e.DA);
    }

    private void DrawGridOverlay(ElementDrawArgs da)
    {
        // The grid is the snap grid: 32 screen design pixels from the screen's top-left corner, drawn at the preview
        // scale (ADR-0277), over the visible part of the frame.
        if (_screenFrame == null || _screenCanvas == null) return;
        var r = _screenFrame.ActualLayoutBounds;
        if (r.Width <= 0 || r.Height <= 0) return;

        const int gridStep = 32;
        float step = gridStep * _layout.DrawScale;
        if (step < 2f) return;
        var gridColor = Color.FromNonPremultiplied(255, 255, 255, 30);
        var pivot = ScreenPivot;

        float firstX = pivot.X + MathF.Ceiling((r.Left - pivot.X) / step) * step;
        float firstY = pivot.Y + MathF.Ceiling((r.Top - pivot.Y) / step) * step;
        for (float x = firstX; x <= r.Right; x += step)
            da.DT.FillRectangle(Vector2.Zero, new RectangleF(MathF.Floor(x), r.Top, 1, r.Height), gridColor);
        for (float y = firstY; y <= r.Bottom; y += step)
            da.DT.FillRectangle(Vector2.Zero, new RectangleF(r.Left, MathF.Floor(y), r.Width, 1), gridColor);
    }

    private void DrawSelectionHighlights(ElementDrawArgs da)
    {
        var primaryId = _selectionService!.SelectedNodeId;
        var selection = _selectionService.MultiSelection;

        void DrawBorder(Rectangle r, Color color, bool withHandles)
        {
            const int t = 2;
            const int h = 8;
            da.DT.FillRectangle(Vector2.Zero, new RectangleF(r.Left, r.Top, r.Width, t), color);
            da.DT.FillRectangle(Vector2.Zero, new RectangleF(r.Left, r.Bottom - t, r.Width, t), color);
            da.DT.FillRectangle(Vector2.Zero, new RectangleF(r.Left, r.Top, t, r.Height), color);
            da.DT.FillRectangle(Vector2.Zero, new RectangleF(r.Right - t, r.Top, t, r.Height), color);
            if (withHandles)
            {
                // 4 corner handles
                da.DT.FillRectangle(Vector2.Zero, new RectangleF(r.Left, r.Top, h, h), color);
                da.DT.FillRectangle(Vector2.Zero, new RectangleF(r.Right - h, r.Top, h, h), color);
                da.DT.FillRectangle(Vector2.Zero, new RectangleF(r.Left, r.Bottom - h, h, h), color);
                da.DT.FillRectangle(Vector2.Zero, new RectangleF(r.Right - h, r.Bottom - h, h, h), color);
            }
        }

        foreach (var selId in selection)
        {
            var bounds = GetElementBounds(selId);
            if (!bounds.HasValue) continue;
            bool isPrimary = selId == primaryId;
            var color = isPrimary ? Color.FromNonPremultiplied(0, 120, 215, 200) : Color.FromNonPremultiplied(0, 180, 100, 160);
            DrawBorder(bounds.Value, color, isPrimary);
        }

        // Fallback: single selection when multi-selection is empty
        if (selection.Count == 0 && primaryId.HasValue)
        {
            var bounds = GetElementBounds(primaryId.Value);
            if (bounds.HasValue)
                DrawBorder(bounds.Value, Color.FromNonPremultiplied(0, 120, 215, 200), true);
        }
    }
}