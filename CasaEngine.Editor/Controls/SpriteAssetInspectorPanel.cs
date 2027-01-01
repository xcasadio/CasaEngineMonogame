#nullable enable

using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Input;
using CasaEngine.Engine.Geometry;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

internal sealed class SpriteAssetInspectorPanel : IDisposable
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "sprite";

    private readonly MGWindow _window;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly IWindowInputSource? _windowInputSource;

    private MGDockPanel? _inspectorRoot;
    private MGInspector? _inspector;
    private SpritePreviewViewport? _previewViewport;

    private SpriteData? _spriteData;
    private string? _loadedRelativePath;
    private Guid _loadedCatalogId;
    private string? _historyContextId;
    private bool _isDirty;
    private bool _disposed;
    private readonly DocumentInspectorHistory _history;

    public SpriteAssetInspectorPanel(
        MGWindow window,
        GraphicsDevice graphicsDevice,
        HostedEditorGameAdapter editorRuntime,
        IWindowInputSource? windowInputSource = null)
    {
        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _history = new DocumentInspectorHistory(EditorHistoryContextKind.Sprite, OnDocumentChanged, CaptureSnapshot, RestoreSnapshot);
    }

    public SpriteData? LoadedSpriteData => _spriteData;

    public string? LoadedRelativePath => _loadedRelativePath;

    public bool IsDirty => _isDirty;

    /// <summary>True when the document is modified: its history says so (ADR-0315, D2), or a change that no history holds marked the panel.</summary>
    public bool IsModified => _isDirty || _history.IsModified;

    public event Action<SpriteAssetInspectorPanel>? DirtyStateChanged;

    /// <summary>The inspector control of the panel, created by <see cref="CreateContent"/>. For tests.</summary>
    internal MGInspector? Inspector => _inspector;

    public MGElement CreateContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        // The sprite fields: one inspector, kept for the panel's lifetime, with its own scrolling and search.
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = EditorInspectorOptions.CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        _inspectorRoot = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _inspectorRoot.TryAddChild(_inspector, Dock.Top);

        RefreshInspector();
        return _inspectorRoot;
    }

    public MGElement CreateDocumentContent()
    {
        if (_previewViewport != null)
        {
            return _previewViewport.CreateContent();
        }

        _previewViewport = new SpritePreviewViewport(_window, _graphicsDevice, _editorRuntime, _windowInputSource);

        if (_spriteData != null)
        {
            _previewViewport.LoadAsset(_spriteData);
        }

        return _previewViewport.CreateContent();
    }

    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _historyContextId = historyContextId;
        _history.ContextId = historyContextId;
    }

    public void LoadAsset(SpriteData spriteData, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(spriteData);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        // Text typed but not committed yet belongs to the document it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _spriteData = spriteData;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        CacheLoadedSpriteAsset();
        RefreshPreviewState();
        SetDirty(false);

        if (TryGetHistoryContext(out var historyContext))
        {
            EditorDirtyStateService.Current.MarkSaved(historyContext);
        }

        RefreshInspector();
    }

    /// <summary>Reads the file again unless the document is modified (its changes are kept).</summary>
    public bool ReloadFromDisk() => ReloadFromDisk(discardChanges: false);

    /// <summary>Reads the file again; with <paramref name="discardChanges"/> a modified document is replaced too, and its
    /// history is forgotten.</summary>
    public bool ReloadFromDisk(bool discardChanges)
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        if (IsModified && !discardChanges)
        {
            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out _))
        {
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out var spriteData))
        {
            return false;
        }

        // The file replaces the document: what the history holds no longer applies to it.
        _history.Clear();
        LoadAsset(spriteData, fullPath);
        return true;
    }

    public bool TrySaveLoadedAsset(out string? errorMessage)
        => TrySaveLoadedAsset(out errorMessage, force: false);

    /// <summary>Writes the asset to its file. False, with a message, when it cannot be saved. With <paramref name="force"/>
    /// false, an unmodified panel is left alone and reported saved; with true, the file is always written (the caller
    /// has decided the document is modified by a source other than this panel's own flag).</summary>
    public bool TrySaveLoadedAsset(out string? errorMessage, bool force)
    {
        errorMessage = null;

        if (_spriteData == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No sprite asset is loaded.";
            return false;
        }

        if (!force && !IsModified)
        {
            return true;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _spriteData, EditorAssetSaveSource.SpriteEditorPanel);
            CacheLoadedSpriteAsset();
            SetDirty(false);

            if (TryGetHistoryContext(out var historyContext))
            {
                EditorDirtyStateService.Current.MarkSaved(historyContext);
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            return false;
        }
    }

    public void Update(GameTime gameTime)
    {
    }

    /// <summary>Routes the input of the frame to the standard viewport; no-op while the view is not built.</summary>
    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard = false, bool editorShellBlocksPointer = false)
    {
        _previewViewport?.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksPointer);
    }

    /// <summary>Releases the input of the standard viewport when a press lands outside it; no-op while the view is not built.</summary>
    public void ReleaseInputIfOutside(Point position)
    {
        _previewViewport?.ReleaseInputIfOutside(position);
    }

    /// <summary>Binds the standard viewport before the hosted runtime draws; no-op while the view is not built.</summary>
    public void DrawViewport(GameTime gameTime)
    {
        _previewViewport?.DrawViewport(gameTime);
    }

    public IReadOnlyList<string> GetAutomationStateSnapshot()
    {
        if (_spriteData == null)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>
        {
            $"Name: {_spriteData.Name}",
            $"Path: {_loadedRelativePath ?? "<none>"}",
            $"Dirty: {IsModified}",
            $"Sprite sheet: {FormatAssetReference(_spriteData.SpriteSheetAssetId)}",
            $"Location: {_spriteData.PositionInTexture.X},{_spriteData.PositionInTexture.Y},{_spriteData.PositionInTexture.Width},{_spriteData.PositionInTexture.Height}",
            $"Origin: {_spriteData.Origin.X},{_spriteData.Origin.Y}",
            $"Sockets: {_spriteData.Sockets.Count}",
            $"Collisions: {_spriteData.CollisionShapes.Count}",
        };

        var previewStates = _previewViewport?.GetAutomationStateSnapshot() ?? Array.Empty<string>();
        for (int index = 0; index < previewStates.Count; index++)
        {
            result.Add($"Preview {previewStates[index]}");
        }

        return result;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _previewViewport?.Dispose();
    }

    public static bool TryLoadAsset(string fullPath, out SpriteData spriteData)
    {
        spriteData = new SpriteData();

        if (!File.Exists(fullPath)
            || !string.Equals(Path.GetExtension(fullPath), Constants.FileNameExtensions.Sprite, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            foreach (string key in new[] { "sprite_sheet_asset_id", "location", "hotspot" })
            {
                if (document[key] == null)
                {
                    Logs.WriteWarning($"Sprite '{fullPath}' cannot be opened: the key '{key}' is missing.");
                    return false;
                }
            }

            spriteData.Load(document);
            spriteData.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(spriteData.FileName)
                            ?? AssetCatalog.GetByFileName(spriteData.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                spriteData.Name = assetInfo.Name;
                spriteData.AssetId = assetInfo.Id;
                spriteData.FileName = assetInfo.FileName;
            }
            else
            {
                spriteData.AssetId = spriteData.Id;
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteWarning($"Sprite '{fullPath}' cannot be opened: {exception.Message}");
            return false;
        }
    }

    private void SaveLoadedAsset()
    {
        if (TrySaveLoadedAsset(out string? errorMessage) && !string.IsNullOrWhiteSpace(errorMessage))
        {
            Logs.WriteError(errorMessage);
        }
    }

    private void ReloadLoadedAsset()
    {
        ReloadFromDisk();
    }

    private void RefreshInspector()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_spriteData == null)
        {
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        var builder = new InspectorBuilder();
        BuildTextureRectangleCategory(builder);
        BuildOriginCategory(builder);
        BuildSocketsCategory(builder);
        BuildCollisionsCategory(builder);

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    private void BuildTextureRectangleCategory(InspectorBuilder builder)
    {
        var rectangle = builder.Category("rectangle", "Texture Rectangle");
        rectangle.Property(
            "x",
            CreateIntProperty("Location X", () => _spriteData!.PositionInTexture.X, -32768, 32768,
                value => _spriteData!.PositionInTexture = new Rectangle(value, _spriteData.PositionInTexture.Y, _spriteData.PositionInTexture.Width, _spriteData.PositionInTexture.Height)),
            "X");
        rectangle.Property(
            "y",
            CreateIntProperty("Location Y", () => _spriteData!.PositionInTexture.Y, -32768, 32768,
                value => _spriteData!.PositionInTexture = new Rectangle(_spriteData.PositionInTexture.X, value, _spriteData.PositionInTexture.Width, _spriteData.PositionInTexture.Height)),
            "Y");
        rectangle.Property(
            "width",
            CreateIntProperty("Location Width", () => _spriteData!.PositionInTexture.Width, 1, 32768,
                value => _spriteData!.PositionInTexture = new Rectangle(_spriteData.PositionInTexture.X, _spriteData.PositionInTexture.Y, value, _spriteData.PositionInTexture.Height)),
            "Width");
        rectangle.Property(
            "height",
            CreateIntProperty("Location Height", () => _spriteData!.PositionInTexture.Height, 1, 32768,
                value => _spriteData!.PositionInTexture = new Rectangle(_spriteData.PositionInTexture.X, _spriteData.PositionInTexture.Y, _spriteData.PositionInTexture.Width, value)),
            "Height");
    }

    private void BuildOriginCategory(InspectorBuilder builder)
    {
        var origin = builder.Category("origin", "Origin");
        origin.Property(
            "x",
            CreateIntProperty("X", () => _spriteData!.Origin.X, -32768, 32768,
                value => _spriteData!.Origin = new Point(value, _spriteData.Origin.Y)),
            "X");
        origin.Property(
            "y",
            CreateIntProperty("Y", () => _spriteData!.Origin.Y, -32768, 32768,
                value => _spriteData!.Origin = new Point(_spriteData.Origin.X, value)),
            "Y");
    }

    /// <summary>One group per socket (name and position, Remove at its end), and Add Socket at the top of the category.</summary>
    private void BuildSocketsCategory(InspectorBuilder builder)
    {
        var sockets = builder.Category("sockets", $"Sockets ({_spriteData!.Sockets.Count})");
        sockets.CustomRow("add", CreateButton("Add Socket", AddSocket), spansRow: true);
        if (_spriteData.Sockets.Count == 0)
        {
            sockets.Header("none", "No sockets in asset.");
        }

        for (int index = 0; index < _spriteData.Sockets.Count; index++)
        {
            Socket socket = _spriteData.Sockets[index];
            var group = sockets.Group($"socket{index}", $"Socket {index + 1}");
            group.Property(
                "name",
                CreateProperty("Socket Name", () => socket.Name ?? string.Empty, value => socket.Name = value).WithDefaultValue(string.Empty),
                "Name");
            group.Property(
                "x",
                CreateIntProperty("Socket X", () => socket.Position.X, -32768, 32768, value => socket.Position = new Point(value, socket.Position.Y)),
                "X");
            group.Property(
                "y",
                CreateIntProperty("Socket Y", () => socket.Position.Y, -32768, 32768, value => socket.Position = new Point(socket.Position.X, value)),
                "Y");
            group.CustomRow("remove", CreateButton("Remove Socket", () => RemoveSocket(socket)), spansRow: true);
        }
    }

    /// <summary>One group per collision shape (profile, tag, position, size or radius, rotation, Remove at its end), and the tools
    /// that add one at the top of the category.</summary>
    private void BuildCollisionsCategory(InspectorBuilder builder)
    {
        var collisions = builder.Category("collisions", $"Collisions ({_spriteData!.CollisionShapes.Count})");
        // Wraps: a narrow Inspector puts the second button under the first.
        var tools = new MGWrapPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        tools.TryAddChild(CreateButton("Add Rectangle", AddRectangleCollision));
        tools.TryAddChild(CreateButton("Add Circle", AddCircleCollision));
        collisions.CustomRow("tools", tools, "Collision Tools", spansRow: true);
        if (_spriteData.CollisionShapes.Count == 0)
        {
            collisions.Header("none", "No collision shapes in asset.");
        }

        for (int index = 0; index < _spriteData.CollisionShapes.Count; index++)
        {
            Collision2d collision = _spriteData.CollisionShapes[index];
            var group = collisions.Group($"collision{index}", $"Collision {index + 1}");
            group.Property(
                "profile",
                CreateProperty("Collision Profile", () => collision.ProfileName ?? string.Empty, value => collision.ProfileName = value).WithDefaultValue(string.Empty),
                "Profile");
            group.Property(
                "tag",
                CreateProperty("Collision Tag", () => collision.Tag ?? string.Empty, value => collision.Tag = value).WithDefaultValue(string.Empty),
                "Tag");
            group.Property(
                "x",
                CreateFloatProperty("Collision X", () => collision.LocalPosition.X, -32768f, 32768f, value => collision.LocalPosition = new Vector2(value, collision.LocalPosition.Y)),
                "X");
            group.Property(
                "y",
                CreateFloatProperty("Collision Y", () => collision.LocalPosition.Y, -32768f, 32768f, value => collision.LocalPosition = new Vector2(collision.LocalPosition.X, value)),
                "Y");

            switch (collision.Shape)
            {
                case ShapeRectangle rectangle:
                    group.Property(
                        "width",
                        CreateFloatProperty("Collision Width", () => rectangle.Width, 0.01f, 32768f, value => rectangle.Width = value),
                        "Width");
                    group.Property(
                        "height",
                        CreateFloatProperty("Collision Height", () => rectangle.Height, 0.01f, 32768f, value => rectangle.Height = value),
                        "Height");
                    group.Property("shape", new InspectorProperty<string>(() => "Rectangle"), "Shape");
                    break;

                case ShapeCircle circle:
                    group.Property(
                        "radius",
                        CreateFloatProperty("Collision Radius", () => circle.Radius, 0.01f, 32768f, value => circle.Radius = value),
                        "Radius");
                    group.Property("shape", new InspectorProperty<string>(() => "Circle"), "Shape");
                    break;

                default:
                    string unsupported = $"Unsupported collision shape: {collision.Shape.GetType().Name}";
                    group.Header("unsupported", unsupported);
                    break;
            }

            group.Property(
                "rotation",
                CreateFloatProperty("Collision Rotation", () => collision.Rotation, -360f, 360f, value => collision.Rotation = value).WithDefaultValue(0f),
                "Rotation");
            group.CustomRow("remove", CreateButton("Remove Collision", () => RemoveCollision(collision)), spansRow: true);
        }
    }

    /// <summary>A property written as one entry of the editor history, labelled <paramref name="label"/>.</summary>
    private InspectorProperty<T> CreateProperty<T>(string label, Func<T> read, Action<T> write)
    {
        return new InspectorProperty<T>(
                read,
                value =>
                {
                    ApplyChange(() => write(value), label);
                    return true;
                });
    }

    /// <summary>A whole number inside <paramref name="minimum"/> and <paramref name="maximum"/> (a value outside is brought back to
    /// them).</summary>
    private InspectorProperty<int> CreateIntProperty(string label, Func<int> read, int minimum, int maximum, Action<int> write)
    {
        return CreateProperty(label, read, value => write(Math.Clamp(value, minimum, maximum)))
            .WithMetadata(new InspectorPropertyMetadata { Minimum = minimum, Maximum = maximum, Step = 1d });
    }

    private InspectorProperty<float> CreateFloatProperty(string label, Func<float> read, float minimum, float maximum, Action<float> write)
    {
        return CreateProperty(label, read, value => write(Math.Clamp(value, minimum, maximum)))
            .WithMetadata(new InspectorPropertyMetadata { Minimum = minimum, Maximum = maximum, Step = 1d });
    }

    private void AddSocket()
    {
        if (_spriteData == null)
        {
            return;
        }

        ApplyChange(() => _spriteData.Sockets.Add(new Socket
        {
            Name = $"Socket{_spriteData.Sockets.Count + 1}",
            Position = Point.Zero,
        }), "Add Socket", rebuildInspector: true);
    }

    private void RemoveSocket(Socket socket)
    {
        if (_spriteData == null)
        {
            return;
        }

        ApplyChange(() => _spriteData.Sockets.Remove(socket), "Remove Socket", rebuildInspector: true);
    }

    private void AddRectangleCollision()
    {
        if (_spriteData == null)
        {
            return;
        }

        ApplyChange(() => _spriteData.CollisionShapes.Add(new Collision2d
        {
            Shape = new ShapeRectangle(16f, 16f),
        }), "Add Rectangle Collision", rebuildInspector: true);
    }

    private void AddCircleCollision()
    {
        if (_spriteData == null)
        {
            return;
        }

        ApplyChange(() => _spriteData.CollisionShapes.Add(new Collision2d
        {
            Shape = new ShapeCircle { Radius = 8f },
        }), "Add Circle Collision", rebuildInspector: true);
    }

    private void RemoveCollision(Collision2d collision)
    {
        if (_spriteData == null)
        {
            return;
        }

        ApplyChange(() => _spriteData.CollisionShapes.Remove(collision), "Remove Collision", rebuildInspector: true);
    }

    private void RefreshPreviewState()
    {
        if (_spriteData == null)
        {
            _previewViewport?.ClearAsset();
            return;
        }

        CacheLoadedSpriteAsset();
        _previewViewport?.LoadAsset(_spriteData);
    }

    private void CacheLoadedSpriteAsset()
    {
        if (_spriteData == null)
        {
            return;
        }

        Guid spriteAssetId = GetLoadedSpriteAssetId();
        var assetInfo = !string.IsNullOrWhiteSpace(_loadedRelativePath)
            ? AssetCatalog.GetByFileName(_loadedRelativePath)
              ?? AssetCatalog.GetByFileName(_loadedRelativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            : null;

        if (assetInfo != null)
        {
            _spriteData.AssetId = assetInfo.Id;
            _spriteData.Name = assetInfo.Name;
            _spriteData.FileName = assetInfo.FileName;
            _editorRuntime?.AssetContentManager.Replace(assetInfo.Id, _spriteData);
            return;
        }

        _editorRuntime?.AssetContentManager.Replace(spriteAssetId, _spriteData);
    }

    private Guid GetLoadedSpriteAssetId()
        => _spriteData?.AssetId != Guid.Empty ? _spriteData.AssetId : _spriteData?.Id ?? Guid.Empty;

    private void ApplyChange(Action applyChange, string label, bool rebuildInspector = false)
    {
        if (_spriteData == null)
        {
            return;
        }

        // One entry of the editor history (nothing when the sprite ends up the same); the panel flag only marks a change no history holds.
        if (_history.Apply(label, applyChange, rebuildInspector) == DocumentChangeOutcome.Untracked)
        {
            SetDirty(true);
        }
    }

    /// <summary>After a change, an undo or a redo: the preview shows the sprite again, and the rows are rebuilt when asked.</summary>
    private void OnDocumentChanged(bool rebuildInspector)
    {
        RefreshPreviewState();
        if (rebuildInspector)
        {
            RefreshInspector();
        }
    }

    private string CaptureSnapshot()
    {
        return EditorAssetWriterService.TrySerializeAsset(_spriteData, out JObject document)
            ? document.ToString(Newtonsoft.Json.Formatting.None)
            : string.Empty;
    }

    /// <summary>Replaces the sprite by a snapshot of itself, keeping what the file does not hold (its catalog id, name and file name).</summary>
    private void RestoreSnapshot(string snapshot)
    {
        if (_spriteData == null)
        {
            return;
        }

        var restored = new SpriteData();
        restored.Load(JsonHelper.ParseObject(snapshot));
        restored.FileName = _spriteData.FileName;
        restored.AssetId = _spriteData.AssetId;
        restored.Name = _spriteData.Name;
        _spriteData = restored;
    }

    /// <summary>Moves the origin along X by <paramref name="delta"/>, as the origin X field does (automation, <c>--document-undo-smoke</c>).
    /// False when no sprite is loaded.</summary>
    internal bool TryMoveOriginX(int delta)
    {
        if (_spriteData == null)
        {
            return false;
        }

        ApplyChange(() => _spriteData.Origin = new Point(_spriteData.Origin.X + delta, _spriteData.Origin.Y), "Origin X");
        return true;
    }

    /// <summary>The origin of the loaded sprite, for automation.</summary>
    internal Point? OriginForAutomation => _spriteData?.Origin;

    private bool TryGetHistoryContext(out EditorHistoryContext historyContext)
    {
        if (string.IsNullOrWhiteSpace(_historyContextId))
        {
            historyContext = EditorHistoryContext.Empty;
            return false;
        }

        historyContext = new EditorHistoryContext(EditorHistoryContextKind.Sprite, _historyContextId);
        return true;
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

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = 120,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private static string FormatAssetReference(Guid assetId)
    {
        if (assetId == Guid.Empty)
        {
            return "<none>";
        }

        var assetInfo = AssetCatalog.Get(assetId);
        return assetInfo == null ? assetId.ToString() : assetInfo.Name;
    }
}