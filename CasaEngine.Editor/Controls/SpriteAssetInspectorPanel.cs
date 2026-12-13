#nullable enable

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
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

internal sealed class SpriteAssetInspectorPanel : IDisposable
{
    private readonly MGWindow _window;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly IWindowInputSource? _windowInputSource;

    private MGDockPanel? _inspectorRoot;
    private MGStackPanel? _contentStack;
    private SpritePreviewViewport? _previewViewport;

    private SpriteData? _spriteData;
    private string? _loadedRelativePath;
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

    /// <summary>True when the document is modified: its history says so (ADR-0314, D2), or a change that no history holds marked the panel.</summary>
    public bool IsModified => _isDirty || _history.IsModified;

    public event Action<SpriteAssetInspectorPanel>? DirtyStateChanged;

    public MGElement CreateContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _contentStack = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 6,
            Margin = new Thickness(8, 0, 8, 8),
        };

        var scrollViewer = new MGScrollViewer(_window, ScrollBarVisibility.Auto, ScrollBarVisibility.Auto);
        scrollViewer.SetContent(_contentStack);

        _inspectorRoot = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _inspectorRoot.TryAddChild(scrollViewer, Dock.Top);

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

        _spriteData = spriteData;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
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
            var document = JObject.Parse(File.ReadAllText(fullPath));
            if (document["sprite_sheet_asset_id"] == null
                || document["location"] == null
                || document["hotspot"] == null)
            {
                return false;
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
        catch
        {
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
        if (_contentStack == null)
        {
            return;
        }

        _contentStack.TryRemoveAll();
        if (_spriteData == null)
        {
            return;
        }

        _contentStack.TryAddChild(BuildSectionHeader("Texture Rectangle"));
        var textureRectanglePanel = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        textureRectanglePanel.TryAddChild(BuildPropertyRow("X", CreateIntField(_spriteData.PositionInTexture.X, -32768, 32768, value => ApplyChange(() =>
                _spriteData.PositionInTexture = new Rectangle(value, _spriteData.PositionInTexture.Y, _spriteData.PositionInTexture.Width, _spriteData.PositionInTexture.Height),
            "Location X"))));
        textureRectanglePanel.TryAddChild(BuildPropertyRow("Y", CreateIntField(_spriteData.PositionInTexture.Y, -32768, 32768, value => ApplyChange(() =>
                _spriteData.PositionInTexture = new Rectangle(_spriteData.PositionInTexture.X, value, _spriteData.PositionInTexture.Width, _spriteData.PositionInTexture.Height),
            "Location Y"))));
        textureRectanglePanel.TryAddChild(BuildPropertyRow("W", CreateIntField(_spriteData.PositionInTexture.Width, 1, 32768, value => ApplyChange(() =>
                _spriteData.PositionInTexture = new Rectangle(_spriteData.PositionInTexture.X, _spriteData.PositionInTexture.Y, value, _spriteData.PositionInTexture.Height),
            "Location Width"))));
        textureRectanglePanel.TryAddChild(BuildPropertyRow("H", CreateIntField(_spriteData.PositionInTexture.Height, 1, 32768, value => ApplyChange(() =>
                _spriteData.PositionInTexture = new Rectangle(_spriteData.PositionInTexture.X, _spriteData.PositionInTexture.Y, _spriteData.PositionInTexture.Width, value),
            "Location Height"))));

        _contentStack.TryAddChild(BuildPropertyRow("", textureRectanglePanel));

        _contentStack.TryAddChild(BuildSectionHeader("Origin"));
        var originPanel = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        originPanel.TryAddChild(BuildPropertyRow("X", CreateIntField(_spriteData.Origin.X, -32768, 32768, value => ApplyChange(() =>
                _spriteData.Origin = new Point(value, _spriteData.Origin.Y),
            "X"))));
        originPanel.TryAddChild(BuildPropertyRow("Y", CreateIntField(_spriteData.Origin.Y, -32768, 32768, value => ApplyChange(() =>
                _spriteData.Origin = new Point(_spriteData.Origin.X, value),
            "Y"))));
        _contentStack.TryAddChild(BuildPropertyRow("", originPanel));

        _contentStack.TryAddChild(BuildSectionHeader($"Sockets ({_spriteData.Sockets.Count})"));
        _contentStack.TryAddChild(BuildPropertyRow("Sockets", CreateButton("Add Socket", AddSocket)));
        if (_spriteData.Sockets.Count == 0)
        {
            _contentStack.TryAddChild(BuildText("No sockets in asset."));
        }
        else
        {
            for (int socketIndex = 0; socketIndex < _spriteData.Sockets.Count; socketIndex++)
            {
                BuildSocketEditor(_spriteData.Sockets[socketIndex], socketIndex);
            }
        }

        _contentStack.TryAddChild(BuildSectionHeader($"Collisions ({_spriteData.CollisionShapes.Count})"));
        var collisionButtons = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        collisionButtons.TryAddChild(CreateButton("Add Rectangle", AddRectangleCollision));
        collisionButtons.TryAddChild(CreateButton("Add Circle", AddCircleCollision));
        _contentStack.TryAddChild(BuildPropertyRow("Collision Tools", collisionButtons));
        if (_spriteData.CollisionShapes.Count == 0)
        {
            _contentStack.TryAddChild(BuildText("No collision shapes in asset."));
        }
        else
        {
            for (int collisionIndex = 0; collisionIndex < _spriteData.CollisionShapes.Count; collisionIndex++)
            {
                BuildCollisionEditor(_spriteData.CollisionShapes[collisionIndex], collisionIndex);
            }
        }
    }

    private void BuildSocketEditor(Socket socket, int socketIndex)
    {
        if (_contentStack == null)
        {
            return;
        }

        _contentStack.TryAddChild(BuildSectionHeader($"Socket {socketIndex + 1}"));
        _contentStack.TryAddChild(BuildPropertyRow("Name", CreateTextBox(socket.Name, value => ApplyChange(() => socket.Name = value, "Socket Name"))));
        _contentStack.TryAddChild(BuildPropertyRow("X", CreateIntField(socket.Position.X, -32768, 32768, value => ApplyChange(() => socket.Position = new Point(value, socket.Position.Y), "Socket X"))));
        _contentStack.TryAddChild(BuildPropertyRow("Y", CreateIntField(socket.Position.Y, -32768, 32768, value => ApplyChange(() => socket.Position = new Point(socket.Position.X, value), "Socket Y"))));
        _contentStack.TryAddChild(BuildPropertyRow("Actions", CreateButton("Remove Socket", () => RemoveSocket(socket))));
    }

    private void BuildCollisionEditor(Collision2d collision, int collisionIndex)
    {
        if (_contentStack == null)
        {
            return;
        }

        _contentStack.TryAddChild(BuildSectionHeader($"Collision {collisionIndex + 1}"));
        _contentStack.TryAddChild(BuildPropertyRow("Profile", CreateTextBox(collision.ProfileName, value => ApplyChange(() => collision.ProfileName = value, "Collision Profile"))));
        _contentStack.TryAddChild(BuildPropertyRow("Tag", CreateTextBox(collision.Tag, value => ApplyChange(() => collision.Tag = value, "Collision Tag"))));
        var shapePanel = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        _contentStack.TryAddChild(BuildPropertyRow("", shapePanel));

        switch (collision.Shape)
        {
            case ShapeRectangle rectangle:
                shapePanel.TryAddChild(BuildPropertyRow("X", CreateFloatField(collision.LocalPosition.X, -32768f, 32768f, 1f, value => ApplyChange(() => collision.LocalPosition = new Vector2(value, collision.LocalPosition.Y), "Collision X"))));
                shapePanel.TryAddChild(BuildPropertyRow("Y", CreateFloatField(collision.LocalPosition.Y, -32768f, 32768f, 1f, value => ApplyChange(() => collision.LocalPosition = new Vector2(collision.LocalPosition.X, value), "Collision Y"))));
                shapePanel.TryAddChild(BuildPropertyRow("W", CreateFloatField(rectangle.Width, 0.01f, 32768f, 1f, value => ApplyChange(() => rectangle.Width = value, "Collision Width"))));
                shapePanel.TryAddChild(BuildPropertyRow("H", CreateFloatField(rectangle.Height, 0.01f, 32768f, 1f, value => ApplyChange(() => rectangle.Height = value, "Collision Height"))));
                _contentStack.TryAddChild(BuildPropertyRow("", BuildText("Rectangle")));
                _contentStack.TryAddChild(BuildPropertyRow("Rotation", CreateFloatField(collision.Rotation, -360f, 360f, 1f, value => ApplyChange(() => collision.Rotation = value, "Collision Rotation"))));

                break;

            case ShapeCircle circle:
                shapePanel.TryAddChild(BuildPropertyRow("X", CreateFloatField(collision.LocalPosition.X, -32768f, 32768f, 1f, value => ApplyChange(() => collision.LocalPosition = new Vector2(value, collision.LocalPosition.Y), "Collision X"))));
                shapePanel.TryAddChild(BuildPropertyRow("Y", CreateFloatField(collision.LocalPosition.Y, -32768f, 32768f, 1f, value => ApplyChange(() => collision.LocalPosition = new Vector2(collision.LocalPosition.X, value), "Collision Y"))));
                _contentStack.TryAddChild(BuildPropertyRow("Radius", CreateFloatField(circle.Radius, 0.01f, 32768f, 1f, value => ApplyChange(() => circle.Radius = value, "Collision Radius"))));
                _contentStack.TryAddChild(BuildPropertyRow("Rotation", CreateFloatField(collision.Rotation, -360f, 360f, 1f, value => ApplyChange(() => collision.Rotation = value, "Collision Rotation"))));
                _contentStack.TryAddChild(BuildPropertyRow("", BuildText("Circle")));
                break;

            default:
                _contentStack.TryAddChild(BuildText($"Unsupported collision shape: {collision.Shape.GetType().Name}"));
                break;
        }

        _contentStack.TryAddChild(BuildPropertyRow("Actions", CreateButton("Remove Collision", () => RemoveCollision(collision))));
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
            _editorRuntime.AssetContentManager.Replace(assetInfo.Id, _spriteData);
            return;
        }

        _editorRuntime.AssetContentManager.Replace(spriteAssetId, _spriteData);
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
        restored.Load(JObject.Parse(snapshot));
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

    private MGElement BuildSectionHeader(string text)
    {
        return new MGTextBlock(_window, $"[b]{EscapeMarkup(text)}[/b]")
        {
            Margin = new Thickness(0, 6, 0, 2),
            WrapText = true,
        };
    }

    private MGElement BuildText(string text)
    {
        return new MGTextBlock(_window, EscapeMarkup(text))
        {
            Opacity = 0.85f,
            WrapText = true,
        };
    }

    private MGElement BuildPropertyRow(string label, MGElement editor)
    {
        var row = new MGDockPanel(_window)
        {
            Margin = new Thickness(0, 0, 0, 2),
        };
        row.TryAddChild(new MGTextBlock(_window, EscapeMarkup(label))
        {
            PreferredWidth = 140,
            VerticalAlignment = VerticalAlignment.Center,
        }, Dock.Left);
        row.TryAddChild(editor, Dock.Left);
        return row;
    }

    private MGElement CreateTextBox(string value, Action<string> onChanged)
    {
        var textBox = new MGTextBox(_window)
        {
            MinWidth = 180,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        textBox.SetText(value ?? string.Empty);
        textBox.TextChanged += (_, args) => onChanged(args.NewValue);
        return textBox;
    }

    private MGElement CreateFloatField(float value, float min, float max, float step, Action<float> onChanged)
    {
        var field = new NumericField(_window, min: min, max: max, step: step)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        field.Value = value;
        field.ValueChanged += (_, nextValue) => onChanged(nextValue);
        return field;
    }

    private MGElement CreateIntField(int value, int min, int max, Action<int> onChanged)
    {
        var field = new NumericField(_window, min: min, max: max, step: 1.0f)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        field.Value = value;
        field.ValueChanged += (_, nextValue) => onChanged((int)MathF.Round(nextValue));
        return field;
    }

    private MGElement CreateEnumCombo<TEnum>(TEnum selectedValue, Action<TEnum> onChanged)
        where TEnum : struct, Enum
    {
        var combo = new MGComboBox<string>(_window)
        {
            MinWidth = 160,
        };
        combo.DropdownItemTemplate = item =>
        {
            var button = combo.CreateDefaultDropdownButton();
            button.SetContent(item);
            return button;
        };
        combo.SelectedItemTemplate = item => new MGTextBlock(_window, item)
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var names = new List<string>(Enum.GetNames(typeof(TEnum)));
        combo.SetItemsSource(names);
        combo.SelectedItem = selectedValue.ToString();
        combo.SelectedItemChanged += (_, args) =>
        {
            if (!string.IsNullOrWhiteSpace(args.NewValue)
                && Enum.TryParse(args.NewValue, out TEnum parsedValue))
            {
                onChanged(parsedValue);
            }
        };
        return combo;
    }

    private bool IsTextureAsset(AssetInfo assetInfo)
        => assetInfo != null
        && string.Equals(Path.GetExtension(assetInfo.FileName), Constants.FileNameExtensions.Texture, StringComparison.OrdinalIgnoreCase);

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

    private static string EscapeMarkup(string value)
        => value.Replace("[", "\\[").Replace("]", "\\]");
}