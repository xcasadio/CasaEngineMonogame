using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Textures;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Input;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using MGUI.Shared.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Thickness = MonoGame.Extended.Thickness;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Document for a <c>.texture</c> asset (plan P7): the catalogued image the texture samples, drawn as a quad in the standard
/// front 2D viewport (ADR-0307), and in the Inspector the sampler state (filter, address modes U, V and W, maximum
/// anisotropy), Save and Reload, saved through <see cref="EditorAssetWriterService"/>.
/// </summary>
/// <remarks>
/// The edits go through <see cref="TextureAssetDocument"/>, which builds a new <see cref="SamplerState"/> for each change and
/// never alters the previous one. <see cref="CreateContent"/> builds only the viewport, on the preview world of
/// <see cref="TexturePreviewWorld"/>, which frames the image when it opens; <see cref="CreateInspectorContent"/> builds the details
/// shown by the editor's Inspector while the tab is the active document. The preview texture is released by
/// <see cref="Dispose"/>, which the editor calls when the tab closes.
/// </remarks>
internal sealed class TextureAssetDocumentPanel : IDisposable
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "texture";

    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly IWindowInputSource _windowInputSource;

    private Texture2D _previewTexture;
    private MGElement _viewportContent;
    private MGElement _inspectorRoot;
    private TexturePreviewWorld _previewWorld;
    private WorldViewportPanel _viewportPanel;
    private string _statusMessage = string.Empty;
    private MGTextBlock _headerText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGInspector _inspector;

    private TextureAssetDocument _document;
    private string _loadedRelativePath;
    private Guid _loadedCatalogId;
    private bool _isDirty;
    private bool _disposed;
    private readonly DocumentInspectorHistory _history;

    /// <param name="editorRuntime">The editor runtime that hosts the preview world; null shows no image.</param>
    /// <param name="windowInputSource">The window input of the editor, needed by the standard viewport; null shows no image.</param>
    public TextureAssetDocumentPanel(MGWindow window, GraphicsDevice graphicsDevice, HostedEditorGameAdapter editorRuntime = null, IWindowInputSource windowInputSource = null)
    {
        ArgumentNullException.ThrowIfNull(window);

        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _history = new DocumentInspectorHistory(EditorHistoryContextKind.Texture, OnDocumentChanged);
        EditorDirtyStateService.Current.DirtyStateChanged += OnDirtyStateChanged;
    }

    public TextureAssetDocument Document => _document;

    public string LoadedRelativePath => _loadedRelativePath;

    public bool IsDirty => _isDirty;

    /// <summary>Text of the status line.</summary>
    public string StatusMessage => _statusMessage;

    public event Action<TextureAssetDocumentPanel> DirtyStateChanged;

    /// <summary>
    /// Gives the panel the id of its history context (the id of its tab). From then on a sampler edit is an entry of the editor
    /// history (ADR-0315, D2) and the modified state of the document is the history's, not the panel's own flag; without it an
    /// edit only marks the panel modified.
    /// </summary>
    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _history.ContextId = historyContextId;
    }

    /// <summary>True when the document is modified: its history says so, or an edit that no history holds marked the panel.</summary>
    public bool IsModified => _isDirty || _history.IsModified;

    public static bool TryLoadAsset(string fullPath, out TextureAssetDocument document, out string error)
    {
        document = null;
        if (!File.Exists(fullPath)
            || !Path.GetExtension(fullPath).Equals(Constants.FileNameExtensions.Texture, StringComparison.OrdinalIgnoreCase))
        {
            error = $"'{fullPath}' is not a {Constants.FileNameExtensions.Texture} file.";
            return false;
        }

        return TextureAssetDocument.TryLoad(fullPath, out document, out error);
    }

    /// <summary>Builds the viewport of the tab on first call; returns the same element afterwards.</summary>
    public MGElement CreateContent()
    {
        if (_viewportContent != null)
        {
            return _viewportContent;
        }

        if (_editorRuntime != null && _graphicsDevice != null && _windowInputSource != null)
        {
            // ADR-0307: the image is a quad of the preview world, shown in the standard front 2D viewport (pan, zoom, F).
            _previewWorld = new TexturePreviewWorld(_editorRuntime, "TexturePreviewWorld");
            _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
            {
                EnablePreviewSelection = true,
                EnablePreviewGizmo = false,
                ShowEditorOverlays = false,
                UseFront2dCamera = true,
            };
            _viewportContent = _viewportPanel.CreateContent();
            _viewportPanel.SetWorldOverride(_previewWorld.GetOrCreatePreviewWorld());
            RefreshImage();
        }
        else
        {
            SetStatus("The image preview needs the editor runtime and window input, which are not available.");
            _viewportContent = new MGTextBlock(_window, "The image preview needs the editor runtime and window input, which are not available.")
            {
                Margin = new Thickness(8, 6, 8, 4),
                Opacity = 0.75f,
                WrapText = true,
            };
        }

        return _viewportContent;
    }

    /// <summary>The inspector control of the panel, created by <see cref="CreateInspectorContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    /// <summary>
    /// The Inspector content of the tab: the texture name and file, the status line, Save and Reload, and in an
    /// <see cref="MGInspector"/> the image file (read-only) and the sampler fields. Shown by the editor's Inspector while the tab is the active document; built on first call.
    /// </summary>
    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _headerText = new MGTextBlock(_window, "[b]Texture[/b]")
        {
            Margin = new Thickness(8, 6, 8, 4),
            WrapText = true,
        };

        _sourceText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(8, 0, 8, 4),
            Opacity = 0.8f,
            WrapText = true,
        };

        _statusText = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(_statusMessage))
        {
            Margin = new Thickness(8, 0, 8, 8),
            Opacity = 0.7f,
            WrapText = true,
        };

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(8, 0, 8, 8),
        };
        toolbar.TryAddChild(CreateButton("Save", () => TrySaveLoadedAsset(out _)));
        toolbar.TryAddChild(CreateButton("Reload", RequestReload));

        // The sampler fields: one inspector, kept for the panel's lifetime, with its own scrolling and search.
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = EditorInspectorOptions.CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        var root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        root.TryAddChild(_headerText, Dock.Top);
        root.TryAddChild(_sourceText, Dock.Top);
        root.TryAddChild(_statusText, Dock.Top);
        root.TryAddChild(toolbar, Dock.Top);
        root.TryAddChild(_inspector, Dock.Top);
        _inspectorRoot = root;

        RefreshInspector();
        return _inspectorRoot;
    }

    /// <summary>Routes the input of the frame to the standard viewport; no-op while the viewport is not built.</summary>
    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard = false, bool editorShellBlocksPointer = false)
    {
        _viewportPanel?.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksPointer);
    }

    /// <summary>Releases the input of the standard viewport when a press lands outside it; no-op while it is not built.</summary>
    public void ReleaseInputIfOutside(Point position)
    {
        _viewportPanel?.ReleaseInputIfOutside(position);
    }

    /// <summary>Binds the standard viewport before the hosted runtime draws; no-op while it is not built.</summary>
    public void DrawViewport(GameTime gameTime)
    {
        _viewportPanel?.DrawViewport(gameTime);
    }

    public void LoadAsset(TextureAssetDocument document, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        // Text typed but not committed yet belongs to the document it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _document = document;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        SetDirty(false);
        _history.MarkSaved();
        RefreshInspector();
        RefreshImage();
    }

    /// <summary>Applies the text being typed in the inspector, which makes it an unsaved change.</summary>
    internal void CommitPendingEdit() => _inspector?.CommitPendingEdit();

    /// <summary>Decodes the image again when it is one of <paramref name="assetIds"/> (ADR-0515); the sampler is left as it is.</summary>
    internal void ReloadImage(IReadOnlyCollection<Guid> assetIds)
    {
        if (GetImageInfo() is { } image && assetIds.Contains(image.Id))
        {
            RefreshImage();
        }
    }

    /// <summary>Says whether the document has unsaved changes; set by the editor, which also follows its history.</summary>
    internal Func<bool> IsModifiedSource { get; set; }

    /// <summary>Asks before the unsaved changes are dropped, and runs the action when the user accepts.</summary>
    internal Action<Action> AskDiscardChanges { get; set; }

    // The Reload button: unsaved changes are only dropped once the user said so.
    private void RequestReload()
    {
        _inspector?.CommitPendingEdit();
        if (!(IsModifiedSource?.Invoke() ?? IsDirty))
        {
            ReloadFromDisk();
            return;
        }

        AskDiscardChanges?.Invoke(() => ReloadFromDisk());
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out TextureAssetDocument document, out string error))
        {
            SetStatus(error);
            return false;
        }

        // The file replaces the document: what the history holds no longer applies to it.
        _history.Clear();
        LoadAsset(document, fullPath);
        SetStatus($"Reloaded {_loadedRelativePath}");
        return true;
    }

    /// <summary>Changes one sampler field as an entry of the editor history (the panel is marked modified when no history holds
    /// it); nothing changes on failure, and nothing is recorded when the field already has the value.</summary>
    public bool TryApplySamplerEdit(string key, string value, out string error)
    {
        if (_document == null)
        {
            error = "No texture asset is loaded.";
            return false;
        }

        if (!TextureAssetDocument.TryApply(_document.Sampler, key, value, out SamplerState updated, out error))
        {
            SetStatus($"Cannot set {key}: {error}");
            return false;
        }

        string before = TextureAssetDocument.Format(_document.Sampler, key);
        string after = TextureAssetDocument.Format(updated, key);
        TextureAssetDocument document = _document;
        var outcome = _history.Apply($"Texture {key}", before, after, text => document.TryApply(key, text, out _));
        if (outcome == DocumentChangeOutcome.Untracked)
        {
            SetDirty(true);
        }

        SetStatus(outcome == DocumentChangeOutcome.Unchanged
            ? $"{key} = {after}"
            : $"{key} = {after} (not saved)");
        return true;
    }

    public bool TrySaveLoadedAsset(out string errorMessage)
    {
        errorMessage = null;

        if (_document == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No texture asset is loaded.";
            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            SetStatus(errorMessage);
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _document.Texture, EditorAssetSaveSource.TextureEditorPanel);
            SetDirty(false);
            _history.MarkSaved();
            SetStatus($"Saved {_loadedRelativePath}");
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            SetStatus($"Cannot save {_loadedRelativePath}: {exception.Message}");
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        EditorDirtyStateService.Current.DirtyStateChanged -= OnDirtyStateChanged;
        _disposed = true;

        // The viewport goes first: it stops showing the preview world before the world and the texture are released.
        _viewportPanel?.Dispose();
        _viewportPanel = null;
        _previewWorld?.Dispose();
        _previewWorld = null;
        ReleasePreviewTexture();
    }

    private void RefreshInspector()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_document == null)
        {
            _headerText.Text = "[b]Texture[/b]";
            _sourceText.Text = "No texture asset loaded.";
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        _headerText.Text = EditorMarkup.Bold(_document.Texture.Name ?? string.Empty);
        _sourceText.Text = FTTokenizer.EscapeMarkdown(_loadedRelativePath ?? string.Empty);

        var builder = new InspectorBuilder();
        AssetInfo imageInfo = GetImageInfo();
        string imageText = imageInfo?.FileName ?? $"{_document.ImageAssetId} (not in the asset catalog)";
        builder.Category("image", "Image")
            .Property("image", new InspectorProperty<string>(() => imageText), "Image");

        var sampler = builder.Category("sampler", "Sampler");
        sampler.Property(TextureAssetDocument.FilterKey, CreateSamplerProperty(TextureAssetDocument.FilterKey, s => s.Filter), "Filter");
        sampler.Property(TextureAssetDocument.AddressUKey, CreateSamplerProperty(TextureAssetDocument.AddressUKey, s => s.AddressU), "Address U");
        sampler.Property(TextureAssetDocument.AddressVKey, CreateSamplerProperty(TextureAssetDocument.AddressVKey, s => s.AddressV), "Address V");
        sampler.Property(TextureAssetDocument.AddressWKey, CreateSamplerProperty(TextureAssetDocument.AddressWKey, s => s.AddressW), "Address W");
        sampler.Property(
            TextureAssetDocument.MaxAnisotropyKey,
            CreateSamplerProperty(TextureAssetDocument.MaxAnisotropyKey, s => s.MaxAnisotropy)
                .WithMetadata(new InspectorPropertyMetadata
                {
                    Minimum = TextureAssetDocument.MinMaxAnisotropy,
                    Maximum = TextureAssetDocument.MaxMaxAnisotropy,
                    Step = 1,
                }),
            "Max anisotropy");

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    /// <summary>The row of one sampler field: its value is read from the document, and written by
    /// <see cref="TryApplySamplerEdit"/> (an entry of the editor history). The editor is the one of the value type: a
    /// drop-down for an enum, a number for the anisotropy.</summary>
    private InspectorProperty<T> CreateSamplerProperty<T>(string key, Func<SamplerState, T> read)
    {
        return new InspectorProperty<T>(
            () => _document != null ? read(_document.Sampler) : default,
            value => TryApplySamplerEdit(key, Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture), out _));
    }

    private AssetInfo GetImageInfo()
    {
        return _document != null && _document.ImageAssetId != Guid.Empty ? AssetCatalog.Get(_document.ImageAssetId) : null;
    }

    /// <summary>Decodes the image of the document and shows it as a quad in the preview world, framed by the viewport; no-op while the viewport is not built.</summary>
    private void RefreshImage()
    {
        if (_previewWorld == null)
        {
            return;
        }

        AssetInfo imageInfo = GetImageInfo();
        Texture2D texture = null;
        if (_graphicsDevice != null && imageInfo != null && !string.IsNullOrWhiteSpace(imageInfo.FileName))
        {
            string imagePath = Path.Combine(EngineEnvironment.ProjectPath, imageInfo.FileName);
            try
            {
                using var stream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                texture = Texture2D.FromStream(_graphicsDevice, stream);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
            {
                SetStatus($"The image cannot be shown: '{imagePath}' could not be decoded ({exception.Message}).");
                Logs.WriteWarning($"Texture preview of '{imagePath}': {exception.Message}");
            }
        }

        // The world drops the previous quad first; only then is its texture released.
        Texture2D previous = _previewTexture;
        _previewTexture = texture;
        _previewWorld.SetTiles(
            texture != null ? new[] { texture } : Array.Empty<Texture2D>(),
            texture != null ? new[] { Point.Zero } : Array.Empty<Point>());
        _viewportPanel?.SetSelectedEntity(null);
        previous?.Dispose();
        if (texture != null)
        {
            _viewportPanel?.FocusEntity(_previewWorld.PreviewEntity);
        }
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = 84,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private void ReleasePreviewTexture()
    {
        _previewTexture?.Dispose();
        _previewTexture = null;
    }

    /// <summary>After an undo or a redo the combos show the sampler again; the first run of an edit leaves them as the user set them.</summary>
    private void OnDocumentChanged(bool rebuildInspector)
    {
        if (rebuildInspector)
        {
            RefreshInspector();
        }
    }

    // The modified state follows the history after the command ran: an undo or a redo is described only then.
    private void OnDirtyStateChanged(object sender, EditorDirtyStateChangedEventArgs e)
    {
        if ((e.ChangeKind == EditorDirtyStateChangeKind.Undo || e.ChangeKind == EditorDirtyStateChangeKind.Redo)
            && e.Context == _history.Context)
        {
            SetStatus(IsModified ? "Sampler changed (not saved)" : "Sampler is as saved");
        }
    }

    private void SetDirty(bool isDirty)
    {
        if (_isDirty == isDirty)
        {
            return;
        }

        _isDirty = isDirty;
        DirtyStateChanged?.Invoke(this);
    }

    private void SetStatus(string status)
    {
        _statusMessage = status ?? string.Empty;
        if (_statusText != null)
        {
            _statusText.Text = FTTokenizer.EscapeMarkdown(status);
        }
    }
}
