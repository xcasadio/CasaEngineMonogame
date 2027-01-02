using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Document for a <c>.textureFlipbooks</c> asset (ADR-0649): the rows of each flipbook are in the editor's Inspector while the
/// tab is the active document. Every change is an entry of the editor history; a refused value is not applied and its reason is
/// shown in the status line.
/// </summary>
internal sealed class TextureFlipbooksAssetInspectorPanel : IDisposable
{
    internal const string InspectorSettingsKey = "textureflipbooks";

    private readonly MGWindow _window;
    private readonly DocumentInspectorHistory _history;

    private MGElement _root;
    private MGElement _inspectorRoot;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGInspector _inspector;
    private MGTextBox _newTextureName;
    private MGStackPanel _previewList;
    private AssetSelector _previewSelector;

    // The preview model is a state of the tab, never saved (ADR-0649).
    private readonly HostedEditorGameAdapter _editorRuntime;
    private AssetHandle<SkinnedMesh> _previewHandle;
    private readonly List<PreviewTextureSize> _previewTextures = new();
    private readonly List<Texture2D> _previewImages = new();

    private TextureFlipbooksAsset _asset;
    private string _loadedRelativePath;
    private Guid _loadedCatalogId;
    private bool _isDirty;

    public TextureFlipbooksAssetInspectorPanel(MGWindow window)
        : this(window, null)
    {
    }

    internal TextureFlipbooksAssetInspectorPanel(MGWindow window, HostedEditorGameAdapter editorRuntime)
    {
        _editorRuntime = editorRuntime;
        _window = window;
        _history = new DocumentInspectorHistory(EditorHistoryContextKind.TextureFlipbooks, OnDocumentChanged, CaptureSnapshot, RestoreSnapshot);
    }

    public TextureFlipbooksAsset LoadedAsset => _asset;

    public string LoadedRelativePath => _loadedRelativePath;

    public bool IsDirty => _isDirty;

    /// <summary>Why the last change was refused, or empty.</summary>
    internal string Status { get; private set; } = string.Empty;

    public event Action<TextureFlipbooksAssetInspectorPanel> DirtyStateChanged;

    /// <summary>Says whether the document has unsaved changes; set by the editor, which also follows its history.</summary>
    internal Func<bool> IsModifiedSource { get; set; }

    internal Action<Action> AskDiscardChanges { get; set; }

    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _history.ContextId = historyContextId;
    }

    public static bool TryLoadAsset(string fullPath, out TextureFlipbooksAsset asset)
    {
        asset = new TextureFlipbooksAsset();

        if (!File.Exists(fullPath)
            || !Path.GetExtension(fullPath).Equals(Constants.FileNameExtensions.TextureFlipbooks, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            asset.Load(JsonHelper.ParseObject(File.ReadAllText(fullPath)));
            asset.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
            var assetInfo = AssetCatalog.GetByFileName(asset.FileName)
                            ?? AssetCatalog.GetByFileName(asset.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                asset.AssetId = assetInfo.Id;
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"Cannot load texture flipbooks asset '{fullPath}'", exception));
            return false;
        }
    }

    public void LoadAsset(TextureFlipbooksAsset asset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        _inspector?.CommitPendingEdit();
        _asset = asset;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        SetDirty(false);
        _history.MarkSaved();
        RefreshInspector();
        RefreshPreview();
        SetStatus(string.Empty);
    }

    /// <summary>The textures of the preview model; empty without one.</summary>
    internal IReadOnlyList<PreviewTextureSize> PreviewTextures => _previewTextures;

    /// <summary>
    /// Takes the textures of the <c>.model</c> asset <paramref name="modelAssetId"/> for the names and the thumbnails, or none
    /// for an empty id. A state of the tab: nothing is saved and no history entry is made.
    /// </summary>
    internal void SetPreviewModel(Guid modelAssetId)
    {
        ReleasePreviewModel();
        var textures = new List<(PreviewTextureSize, Texture2D)>();
        if (modelAssetId != Guid.Empty && _editorRuntime != null)
        {
            try
            {
                _previewHandle = _editorRuntime.AssetContentManager.Acquire<SkinnedMesh>(modelAssetId);
                _previewHandle.Asset.Initialize(_editorRuntime.AssetContentManager);
                foreach (var mesh in _previewHandle.Asset.RiggedModel?.Meshes ?? Array.Empty<RiggedModel.RiggedModelMesh>())
                {
                    if (!string.IsNullOrEmpty(mesh.TextureName) && mesh.Texture != null)
                    {
                        textures.Add((new PreviewTextureSize(mesh.TextureName, mesh.Texture.Width, mesh.Texture.Height), mesh.Texture));
                    }
                }
            }
            catch (Exception exception)
            {
                Logs.WriteException(exception);
                SetStatus($"The preview model cannot be used: {exception.Message}");
            }
        }

        SetPreviewTextures(textures);
        if (_previewSelector != null)
        {
            _previewSelector.AssetId = modelAssetId;
        }
    }

    /// <summary>Gives the textures of the preview model; without a texture there is no thumbnail. Also used by tests.</summary>
    internal void SetPreviewTextures(IReadOnlyList<(PreviewTextureSize Size, Texture2D Image)> textures)
    {
        _previewTextures.Clear();
        _previewImages.Clear();
        for (int index = 0; index < textures.Count; index++)
        {
            if (TextureFlipbooksPreview.Find(_previewTextures, textures[index].Size.Name) == null)
            {
                _previewTextures.Add(textures[index].Size);
                _previewImages.Add(textures[index].Image);
            }
        }

        RefreshInspector();
        RefreshPreview();
    }

    public void Dispose() => ReleasePreviewModel();

    private void ReleasePreviewModel()
    {
        _previewHandle?.Dispose();
        _previewHandle = null;
    }

    /// <summary>The tab: what the document is. The fields are in <see cref="CreateInspectorContent"/>.</summary>
    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        var root = new MGDockPanel(_window);
        root.TryAddChild(new MGTextBlock(_window, "Edit the flipbooks in the Inspector. The preview model is not saved.")
        {
            Margin = new Thickness(8, 6, 8, 8),
            Opacity = 0.8f,
            WrapText = true,
        }, Dock.Top);

        // The selector takes the room the label leaves: in a horizontal stack it would be as wide as its own text, and cut the name there.
        var model = new MGDockPanel(_window) { Margin = new Thickness(8, 0, 8, 8) };
        model.TryAddChild(new MGTextBlock(_window, "Preview model")
        {
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
        }, Dock.Left);
        _previewSelector = new AssetSelector(_window);
        _previewSelector.Filter = static info => info.FileName.EndsWith(Constants.FileNameExtensions.Model, StringComparison.OrdinalIgnoreCase);
        _previewSelector.AssetChanged += (_, id) => SetPreviewModel(id);
        model.TryAddChild(_previewSelector, Dock.Left);
        root.TryAddChild(model, Dock.Top);

        _previewList = new MGStackPanel(_window, Orientation.Vertical) { Spacing = 6, Margin = new Thickness(8) };
        var scroll = new MGScrollViewer(_window, ScrollBarVisibility.Auto, ScrollBarVisibility.Auto);
        scroll.SetContent(_previewList);
        root.TryAddChild(scroll, Dock.Top);
        _root = root;
        RefreshPreview();
        return _root;
    }

    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _sourceText = new MGTextBlock(_window, string.Empty) { Margin = new Thickness(8, 6, 8, 4), Opacity = 0.8f, WrapText = true };
        _statusText = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(Status)) { Margin = new Thickness(8, 0, 8, 8), WrapText = true };

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4, Margin = new Thickness(8, 0, 8, 8) };
        toolbar.TryAddChild(CreateButton("Save", () => TrySaveLoadedAsset(out _)));
        toolbar.TryAddChild(CreateButton("Reload", RequestReload));

        var add = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4, Margin = new Thickness(8, 0, 8, 8) };
        _newTextureName = new MGTextBox(_window) { PreferredWidth = 160 };
        add.TryAddChild(_newTextureName);
        add.TryAddChild(CreateButton("Add flipbook", () => AddFlipbook(_newTextureName.Text), preferredWidth: null));

        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = EditorInspectorOptions.CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        var root = new MGDockPanel(_window);
        root.TryAddChild(_sourceText, Dock.Top);
        root.TryAddChild(_statusText, Dock.Top);
        root.TryAddChild(toolbar, Dock.Top);
        root.TryAddChild(add, Dock.Top);
        root.TryAddChild(_inspector, Dock.Top);
        _inspectorRoot = root;

        RefreshInspector();
        return _inspectorRoot;
    }

    /// <summary>The inspector control, created by <see cref="CreateInspectorContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    /// <summary>
    /// Adds a flipbook of <paramref name="textureName"/>; with a preview model and no name, of the first texture no flipbook
    /// takes, its whole size as the region.
    /// </summary>
    internal bool AddFlipbook(string textureName)
        => Apply("Add flipbook", asset =>
        {
            string name = textureName;
            if (string.IsNullOrWhiteSpace(name) && _previewTextures.Count > 0)
            {
                name = TextureFlipbooksAssetEditing.FindFreeTextureName(asset, _previewTextures.Select(texture => texture.Name));
                if (name == null)
                {
                    return "Every texture of the preview model has a flipbook already.";
                }
            }

            PreviewTextureSize? size = TextureFlipbooksPreview.Find(_previewTextures, name);
            return TextureFlipbooksAssetEditing.AddFlipbook(asset, name, size is { } found ? new Point(found.Width, found.Height) : null);
        });

    /// <summary>
    /// Runs one change of the asset as an entry of the editor history. False, with the reason in the status line, when it was
    /// refused: nothing changed and nothing is recorded.
    /// </summary>
    internal bool Apply(string label, Func<TextureFlipbooksAsset, string> change, bool rebuildInspector = true)
    {
        if (_asset == null)
        {
            return false;
        }

        string refusal = null;
        if (_history.Apply(label, () => refusal = change(_asset), rebuildInspector) == DocumentChangeOutcome.Untracked)
        {
            SetDirty(true);
        }

        SetStatus(refusal ?? string.Empty);
        return refusal == null;
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out string followError))
        {
            SetStatus(followError);
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out var asset))
        {
            SetStatus($"Cannot reload {_loadedRelativePath}");
            return false;
        }

        _history.Clear();
        LoadAsset(asset, fullPath);
        SetStatus($"Reloaded {_loadedRelativePath}");
        return true;
    }

    public bool TrySaveLoadedAsset(out string errorMessage)
    {
        errorMessage = null;
        _inspector?.CommitPendingEdit();

        if (_asset == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No texture flipbooks asset is loaded.";
            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            SetStatus(errorMessage);
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _asset, EditorAssetSaveSource.TextureFlipbooksEditorPanel);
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

    private void OnDocumentChanged(bool rebuildInspector)
    {
        if (rebuildInspector)
        {
            RefreshInspector();
        }

        RefreshPreview();
    }

    /// <summary>The title of a flipbook: its texture, marked when the preview model lacks it.</summary>
    internal string DescribeFlipbook(int index)
    {
        string name = At(index).TextureName;
        bool missing = _previewTextures.Count > 0 && TextureFlipbooksPreview.Find(_previewTextures, name) == null;
        return missing ? $"Flipbook {index + 1}: {name} (missing)" : $"Flipbook {index + 1}: {name}";
    }

    // One block per flipbook: its title, the rectangles outside the texture, and a thumbnail per named image.
    private void RefreshPreview()
    {
        if (_previewList == null)
        {
            return;
        }

        _previewList.TryRemoveAll();
        if (_asset == null)
        {
            return;
        }

        for (int index = 0; index < _asset.Flipbooks.Count; index++)
        {
            _previewList.TryAddChild(new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(DescribeFlipbook(index))));
            PreviewTextureSize? size = TextureFlipbooksPreview.Find(_previewTextures, At(index).TextureName);
            if (size is not { } texture)
            {
                continue;
            }

            var outside = TextureFlipbooksPreview.FindOutside(_asset, index, texture);
            if (outside.Count > 0)
            {
                _previewList.TryAddChild(new MGTextBlock(_window,
                    FTTokenizer.EscapeMarkdown($"Outside the {texture.Width} x {texture.Height} texture: {string.Join(", ", outside)}"))
                {
                    WrapText = true,
                });
            }

            Texture2D image = _previewImages[_previewTextures.IndexOf(texture)];
            if (image == null)
            {
                continue;
            }

            var row = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 8 };
            foreach (var named in At(index).Images)
            {
                if (TextureFlipbooksPreview.IsOutside(At(index).Source, named.Origin, texture))
                {
                    continue;
                }

                var cell = new MGStackPanel(_window, Orientation.Vertical) { Spacing = 2 };
                var region = new Rectangle(named.Origin.X, named.Origin.Y, At(index).Source.Width, At(index).Source.Height);
                cell.TryAddChild(new MGImage(_window, new MGTextureData(EditorIcons.AsImage(image), region), Stretch: Stretch.Uniform)
                {
                    PreferredWidth = 64,
                    PreferredHeight = 64,
                });
                cell.TryAddChild(new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(named.Name)));
                row.TryAddChild(cell);
            }

            _previewList.TryAddChild(row);
        }
    }

    private string CaptureSnapshot()
        => EditorAssetWriterService.TrySerializeAsset(_asset, out JObject document)
            ? document.ToString(Newtonsoft.Json.Formatting.None)
            : string.Empty;

    private void RestoreSnapshot(string snapshot)
    {
        var restored = new TextureFlipbooksAsset();
        restored.Load(JsonHelper.ParseObject(snapshot));
        restored.FileName = _asset.FileName;
        restored.AssetId = _asset.AssetId;
        _asset = restored;
    }

    private void RefreshInspector()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_asset == null)
        {
            _sourceText.Text = "No texture flipbooks asset loaded.";
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        _sourceText.Text = FTTokenizer.EscapeMarkdown(_loadedRelativePath ?? string.Empty);
        var builder = new InspectorBuilder();
        for (int index = 0; index < _asset.Flipbooks.Count; index++)
        {
            BuildFlipbook(builder, index);
        }

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    private SkinnedMeshTextureFlipbook At(int index) => _asset.Flipbooks[index];

    private void BuildFlipbook(InspectorBuilder builder, int index)
    {
        var category = builder.Category($"flipbook{index}", DescribeFlipbook(index));
        category.Property("texture", Field("Texture", () => At(index).TextureName,
            value => asset => TextureFlipbooksAssetEditing.SetTexture(asset, index, value), rebuild: true), "Texture");

        var source = category.Group("source", "Region");
        source.Property("x", Field("Region X", () => At(index).Source.X, value => asset => SetSource(asset, index, x: value)), "X");
        source.Property("y", Field("Region Y", () => At(index).Source.Y, value => asset => SetSource(asset, index, y: value)), "Y");
        source.Property("width", Field("Region width", () => At(index).Source.Width, value => asset => SetSource(asset, index, width: value)), "Width");
        source.Property("height", Field("Region height", () => At(index).Source.Height, value => asset => SetSource(asset, index, height: value)), "Height");

        category.Property("mode", Field("Mode", () => At(index).Mode,
            value => asset => TextureFlipbooksAssetEditing.SetMode(asset, index, value)), "Mode");
        category.Property("holdmin", Field("Hold min", () => At(index).HoldMinSeconds,
            value => asset => TextureFlipbooksAssetEditing.SetHoldMin(asset, index, value)), "Hold min (s)");
        category.Property("holdmax", Field("Hold max", () => At(index).HoldMaxSeconds,
            value => asset => TextureFlipbooksAssetEditing.SetHoldMax(asset, index, value)), "Hold max (s)");
        category.Property("autostart", Field("Auto start", () => At(index).AutoStart,
            value => asset => TextureFlipbooksAssetEditing.SetAutoStart(asset, index, value)), "Auto start");

        var frames = category.Group("frames", "Sequence");
        for (int frame = 0; frame < At(index).Frames.Count; frame++)
        {
            int entry = frame;
            var group = frames.Group($"frame{entry}", $"Frame {entry + 1}");
            group.Property("x", Field("Frame X", () => At(index).Frames[entry].Origin.X,
                value => asset => SetFrame(asset, index, entry, x: value)), "X");
            group.Property("y", Field("Frame Y", () => At(index).Frames[entry].Origin.Y,
                value => asset => SetFrame(asset, index, entry, y: value)), "Y");
            group.Property("seconds", Field("Frame seconds", () => At(index).Frames[entry].Seconds,
                value => asset => SetFrame(asset, index, entry, seconds: value)), "Seconds");
            group.CustomRow("buttons", ItemButtons(
                () => Apply("Move frame", asset => TextureFlipbooksAssetEditing.MoveFrame(asset, index, entry, -1)),
                () => Apply("Move frame", asset => TextureFlipbooksAssetEditing.MoveFrame(asset, index, entry, 1)),
                () => Apply("Remove frame", asset => TextureFlipbooksAssetEditing.RemoveFrame(asset, index, entry))), spansRow: true);
        }

        frames.CustomRow("add", CreateButton("Add frame",
            () => Apply("Add frame", asset => TextureFlipbooksAssetEditing.AddFrame(asset, index)), preferredWidth: null), spansRow: true);

        var images = category.Group("images", "Named images");
        for (int image = 0; image < At(index).Images.Count; image++)
        {
            int entry = image;
            var group = images.Group($"image{entry}", $"Image {entry + 1}");
            group.Property("name", Field("Image name", () => At(index).Images[entry].Name,
                value => asset => SetImage(asset, index, entry, name: value), rebuild: true), "Name");
            group.Property("x", Field("Image X", () => At(index).Images[entry].Origin.X,
                value => asset => SetImage(asset, index, entry, x: value)), "X");
            group.Property("y", Field("Image Y", () => At(index).Images[entry].Origin.Y,
                value => asset => SetImage(asset, index, entry, y: value)), "Y");
            group.CustomRow("buttons", ItemButtons(
                () => Apply("Move image", asset => TextureFlipbooksAssetEditing.MoveImage(asset, index, entry, -1)),
                () => Apply("Move image", asset => TextureFlipbooksAssetEditing.MoveImage(asset, index, entry, 1)),
                () => Apply("Remove image", asset => TextureFlipbooksAssetEditing.RemoveImage(asset, index, entry))), spansRow: true);
        }

        images.CustomRow("add", CreateButton("Add image",
            () => Apply("Add image", asset => TextureFlipbooksAssetEditing.AddImage(asset, index)), preferredWidth: null), spansRow: true);

        category.CustomRow("remove", CreateButton("Remove flipbook",
            () => Apply("Remove flipbook", asset => TextureFlipbooksAssetEditing.RemoveFlipbook(asset, index)), preferredWidth: null), spansRow: true);
    }

    private static string SetSource(TextureFlipbooksAsset asset, int index, int? x = null, int? y = null, int? width = null, int? height = null)
    {
        Rectangle source = asset.Flipbooks[index].Source;
        return TextureFlipbooksAssetEditing.SetSource(asset, index,
            new Rectangle(x ?? source.X, y ?? source.Y, width ?? source.Width, height ?? source.Height));
    }

    private static string SetFrame(TextureFlipbooksAsset asset, int index, int frame, int? x = null, int? y = null, float? seconds = null)
    {
        TextureFlipbookFrame current = asset.Flipbooks[index].Frames[frame];
        return TextureFlipbooksAssetEditing.SetFrame(asset, index, frame,
            new Point(x ?? current.Origin.X, y ?? current.Origin.Y), seconds ?? current.Seconds);
    }

    private static string SetImage(TextureFlipbooksAsset asset, int index, int image, string name = null, int? x = null, int? y = null)
    {
        TextureFlipbookImage current = asset.Flipbooks[index].Images[image];
        return TextureFlipbooksAssetEditing.SetImage(asset, index, image, name ?? current.Name,
            new Point(x ?? current.Origin.X, y ?? current.Origin.Y));
    }

    private InspectorProperty<T> Field<T>(string label, Func<T> read, Func<T, Func<TextureFlipbooksAsset, string>> write, bool rebuild = false)
        => new(read, value => Apply(label, write(value), rebuild));

    private MGElement ItemButtons(Action up, Action down, Action remove)
    {
        var panel = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        panel.TryAddChild(CreateButton("Up", up, preferredWidth: 48));
        panel.TryAddChild(CreateButton("Down", down, preferredWidth: 56));
        panel.TryAddChild(CreateButton("Remove", remove));
        return panel;
    }

    private MGButton CreateButton(string label, Action onClick, int? preferredWidth = 84)
        => EditorPanelControls.CreateTextButton(_window, label, onClick, preferredWidth);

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
        Status = EditorPanelControls.ShowStatus(_statusText, status ?? string.Empty);
    }
}
