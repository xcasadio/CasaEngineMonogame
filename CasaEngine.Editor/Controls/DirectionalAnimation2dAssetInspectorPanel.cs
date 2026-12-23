using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Input;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Document for a <c>.directionalAnim2d</c> asset (ADR-0307): the tab shows the set playing, seen from the angle of a slider, or what
/// the runtime refuses in the set (<see cref="CreateContent"/>); the list of directions is in the editor's Inspector while the tab is the active document
/// (<see cref="CreateInspectorContent"/>), with the buttons to add, order and remove them, Save and Reload.
/// </summary>
/// <remarks>
/// A set that the runtime refuses (no direction, two equal angles, an animation that is not in the catalog) opens and saves here,
/// so that it can be built step by step and repaired; <see cref="Errors"/> says why it cannot be played.
/// </remarks>
public sealed class DirectionalAnimation2dAssetInspectorPanel : IDisposable
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "directional-animation2d";

    /// <summary>Editor key of an animation selector, limited to the <c>.anim2d</c> assets.</summary>
    internal const string AnimationEditorKey = "directional-animation2d-animation";

    /// <summary>Tag of the slider that sets the angle of the preview, for finding it in the visual tree.</summary>
    internal const string AngleSliderTag = "directional-animation2d-angle";

    /// <summary>Tag of the text that names the direction shown, for finding it in the visual tree.</summary>
    internal const string DirectionTextTag = "directional-animation2d-direction";

    private const string NoErrorText = "The set has no error.";

    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly IWindowInputSource _windowInputSource;
    private readonly PreviewWorldDriver _previewWorldDriver;
    private readonly DirectionalAnimation2dPreview _preview = new();
    private readonly DocumentInspectorHistory _history;
    private readonly List<string> _errors = new();

    private MGElement _root;
    private MGElement _inspectorRoot;
    private WorldViewportPanel _previewViewport;
    private MGTextBlock _previewText;
    private MGButton _playButton;
    private MGButton _pauseButton;
    private int _shownDirection = -1;
    private string _previewError;
    private bool _disposed;
    private MGTextBlock _errorText;
    private MGTextBlock _headerText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGTextBlock _inspectorErrorText;
    private MGInspector _inspector;
    private string _statusMessage = "Open a .directionalAnim2d asset from the Content Browser.";

    private DirectionalAnimation2dData _data;
    private string _loadedRelativePath;
    private bool _isDirty;

    /// <summary>The document without a preview: only the list, its errors and the file. For tests.</summary>
    internal DirectionalAnimation2dAssetInspectorPanel(MGWindow window)
        : this(window, null, null, null)
    {
    }

    internal DirectionalAnimation2dAssetInspectorPanel(
        MGWindow window,
        GraphicsDevice graphicsDevice,
        HostedEditorGameAdapter editorRuntime,
        IWindowInputSource windowInputSource)
    {
        ArgumentNullException.ThrowIfNull(window);
        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        if (editorRuntime != null)
        {
            _previewWorldDriver = new PreviewWorldDriver(
                editorRuntime,
                new PreviewWorldDriverOptions
                {
                    WorldName = "Directional Animation Preview",
                    UpdateMode = PreviewWorldUpdateMode.Continuous,
                });
        }

        _history = new DocumentInspectorHistory(EditorHistoryContextKind.DirectionalAnimation2d, OnDocumentChanged, CaptureSnapshot, RestoreSnapshot);
    }

    public DirectionalAnimation2dData LoadedData => _data;

    public string LoadedRelativePath => _loadedRelativePath;

    /// <summary>The panel's own flag: changes made without a history. <see cref="IsModified"/> also asks the history.</summary>
    public bool IsDirty => _isDirty;

    /// <summary>True when the document is modified: its history says so, or a change that no history holds marked the panel.</summary>
    public bool IsModified => _isDirty || _history.IsModified;

    /// <summary>Why the runtime refuses the set, empty when it accepts it.</summary>
    public IReadOnlyList<string> Errors => _errors;

    /// <summary>The inspector control of the panel, created by <see cref="CreateInspectorContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    public event Action<DirectionalAnimation2dAssetInspectorPanel> DirtyStateChanged;

    /// <summary>Gives the panel the id of its history context (the id of its tab): from then on every change is an entry of the editor history.</summary>
    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _history.ContextId = historyContextId;
    }

    public static bool TryLoadAsset(string fullPath, out DirectionalAnimation2dData data)
    {
        data = new DirectionalAnimation2dData();

        if (!File.Exists(fullPath)
            || !Path.GetExtension(fullPath).Equals(Constants.FileNameExtensions.DirectionalAnimation2d, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            data.Load(JObject.Parse(File.ReadAllText(fullPath)));
            data.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(data.FileName)
                            ?? AssetCatalog.GetByFileName(data.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                data.AssetId = assetInfo.Id;
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"Cannot load directional animation asset '{fullPath}'", exception));
            return false;
        }
    }

    /// <summary>The tab. Built on first call and returned afterwards.</summary>
    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _errorText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(8, 6, 8, 6),
            WrapText = true,
        };

        var root = new MGDockPanel(_window);
        root.TryAddChild(CreatePreviewBar(), Dock.Top);
        root.TryAddChild(_errorText, Dock.Top);
        if (_previewWorldDriver != null)
        {
            _previewViewport = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
            {
                EnablePreviewSelection = false,
                EnablePreviewGizmo = false,
                ShowEditorOverlays = false,
                UseFront2dCamera = true,
            };
            root.TryAddChild(_previewViewport.CreateContent(), Dock.Top);
        }

        _root = root;

        ShowErrors();
        ShowPreviewWorld();
        ShowPreviewState();
        return _root;
    }

    /// <summary>
    /// The Inspector content of the tab: the name and file of the set, the status line, its errors, Save and Reload and, in an
    /// <see cref="MGInspector"/>, the directions. Built on first call and returned afterwards.
    /// </summary>
    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _headerText = new MGTextBlock(_window, string.Empty)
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
        _statusText = new MGTextBlock(_window, _statusMessage)
        {
            Margin = new Thickness(8, 0, 8, 4),
            Opacity = 0.7f,
            WrapText = true,
        };
        _inspectorErrorText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(8, 0, 8, 8),
            WrapText = true,
        };

        var toolbar = CreateButtonRow();
        toolbar.Margin = new Thickness(8, 0, 8, 8);
        toolbar.TryAddChild(CreateButton("Save", () => TrySaveLoadedAsset(out _)));
        toolbar.TryAddChild(CreateButton("Reload", () => ReloadFromDisk()));

        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        var root = new MGDockPanel(_window);
        root.TryAddChild(_headerText, Dock.Top);
        root.TryAddChild(_sourceText, Dock.Top);
        root.TryAddChild(_statusText, Dock.Top);
        root.TryAddChild(_inspectorErrorText, Dock.Top);
        root.TryAddChild(toolbar, Dock.Top);
        root.TryAddChild(_inspector, Dock.Top);
        _inspectorRoot = root;

        RefreshInspector();
        ShowErrors();
        return _inspectorRoot;
    }

    public void LoadAsset(DirectionalAnimation2dData data, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        // Text typed but not committed yet belongs to the document it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _data = data;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        SetDirty(false);
        _history.MarkSaved();
        SetStatus($"Loaded {_loadedRelativePath}");
        OnDocumentChanged(rebuildInspector: true);
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out var data))
        {
            SetStatus($"Cannot reload {_loadedRelativePath}");
            return false;
        }

        // The file replaces the document: what the history holds no longer applies to it, a text being typed included.
        _inspector?.CommitPendingEdit();
        _history.Clear();
        LoadAsset(data, fullPath);
        SetStatus($"Reloaded {_loadedRelativePath}");
        return true;
    }

    public bool TrySaveLoadedAsset(out string errorMessage)
    {
        errorMessage = null;

        if (_data == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No directional animation asset is loaded.";
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _data, EditorAssetSaveSource.DirectionalAnimation2dEditorPanel);
            SetDirty(false);
            _history.MarkSaved();
            SetStatus(_errors.Count == 0
                ? $"Saved {_loadedRelativePath}"
                : $"Saved {_loadedRelativePath}, but the game cannot play it yet");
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

    /// <summary>
    /// Checks the set and builds its preview again, for instance when its tab becomes active or when an animation or a sprite is
    /// saved: what the set refers to may have changed since. The preview goes on from the same time and angle.
    /// </summary>
    public void RefreshReferences()
    {
        RefreshErrors();
        RebuildPreview();
    }

    public void Update(GameTime gameTime)
    {
        if (_disposed || _previewWorldDriver?.World == null)
        {
            return;
        }

        _previewWorldDriver.Tick(gameTime);
        bool wasPlaying = _preview.IsPlaying;
        _preview.Advance((float)gameTime.ElapsedGameTime.TotalSeconds);
        if (wasPlaying != _preview.IsPlaying)
        {
            ShowPreviewState();
        }
    }

    public void DrawViewport(GameTime gameTime)
    {
        _previewViewport?.DrawViewport(gameTime);
    }

    private void RefreshErrors()
    {
        _errors.Clear();
        _data?.CollectErrors(static id => DirectionalAnimation2dDataLoader.IsAnimation(AssetCatalog.Get(id)), _errors);
        ShowErrors();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _preview.Detach();
        _previewViewport?.Dispose();
        _previewWorldDriver?.Dispose();
        _previewViewport = null;
    }

    private MGElement CreatePreviewBar()
    {
        var bar = CreateButtonRow();
        bar.Margin = new Thickness(8, 6, 8, 0);
        _playButton = CreateButton("Play", () => ControlPreview(_preview.Play), preferredWidth: null);
        _pauseButton = CreateButton("Pause", () => ControlPreview(_preview.Pause), preferredWidth: null);
        bar.TryAddChild(_playButton);
        bar.TryAddChild(_pauseButton);
        bar.TryAddChild(CreateButton("Stop", () => ControlPreview(_preview.Stop), preferredWidth: null));
        bar.TryAddChild(new MGTextBlock(_window, "Angle") { VerticalAlignment = VerticalAlignment.Center });

        var slider = new MGSlider(_window, 0f, 360f, _preview.AngleDegrees)
        {
            MinWidth = 220,
            ShowValueLabel = true,
            ValueLabelFormat = "0",
            Tag = AngleSliderTag,
        };
        slider.ValueChangedNonAlloc += (_, args) =>
        {
            _preview.AngleDegrees = args.NewValue;
            ShowDirection();
        };
        bar.TryAddChild(slider);

        _previewText = new MGTextBlock(_window, string.Empty)
        {
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.8f,
            Tag = DirectionTextTag,
        };
        bar.TryAddChild(_previewText);
        return bar;
    }

    private void ControlPreview(Action control)
    {
        control();
        ShowPreviewState();
    }

    /// <summary>Loads the animations of the set and plays them, or empties the preview when the runtime would refuse the set.</summary>
    private void RebuildPreview()
    {
        _previewError = null;
        _preview.Detach();
        if (_previewWorldDriver != null)
        {
            _previewWorldDriver.Clear();
            if (_data != null && _errors.Count == 0)
            {
                try
                {
                    var animations = new List<Animation2dData>(_data.Directions.Count);
                    foreach (var direction in _data.Directions)
                    {
                        // A fresh copy each time: the shared instance may be older than the file.
                        animations.Add(_editorRuntime.AssetContentManager.LoadCopy<Animation2dData>(direction.AnimationId));
                    }

                    var animation = new DirectionalAnimation2d(_data, animations);
                    _previewWorldDriver.Rebuild(world => _preview.Attach(world, animation));
                }
                catch (Exception exception)
                {
                    Logs.WriteException(exception);
                    _previewError = exception.Message;
                    _preview.Detach();
                    _previewWorldDriver.Clear();
                }
            }

            ShowPreviewWorld();
        }

        _shownDirection = -1;
        ShowErrors();
        ShowPreviewState();
    }

    private void ShowPreviewWorld()
    {
        if (_previewViewport == null)
        {
            return;
        }

        _previewViewport.SetWorldOverride(_previewWorldDriver.World);
        if (_preview.Entity != null)
        {
            _previewViewport.FocusEntity(_preview.Entity);
        }
    }

    private void ShowPreviewState()
    {
        if (_playButton == null)
        {
            return;
        }

        _playButton.IsEnabled = _preview.CanPlay && !_preview.IsPlaying;
        _pauseButton.IsEnabled = _preview.CanPlay && _preview.IsPlaying;
        ShowDirection();
    }

    /// <summary>Names the direction shown at the current angle. The text is made again only when the direction changes.</summary>
    private void ShowDirection()
    {
        if (_previewText == null)
        {
            return;
        }

        int index = _data == null || _errors.Count > 0
            ? -1
            : DirectionalAnimation2dAngles.FindNearest(_data.Directions, _preview.AngleDegrees);
        if (index < 0)
        {
            _shownDirection = -1;
            _previewText.Text = string.Empty;
        }
        else if (index != _shownDirection)
        {
            _shownDirection = index;
            var direction = _data.Directions[index];
            _previewText.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Direction {index + 1} ({direction.AngleDegrees}°){(direction.FlipX ? ", mirrored" : string.Empty)}");
        }
    }

    /// <summary>Appends a direction without an animation, in the middle of the widest gap between the angles.</summary>
    internal void AddDirection()
    {
        if (_data == null)
        {
            return;
        }

        Edit(
            "Add direction",
            () => _data.Directions.Add(new DirectionalAnimation2dDirection { AngleDegrees = FindFreeAngle(_data.Directions) }),
            rebuildInspector: true);
    }

    /// <summary>Removes the direction at <paramref name="index"/> (ignored when out of range).</summary>
    internal void RemoveDirection(int index)
    {
        if (IsDirection(index))
        {
            Edit("Remove direction", () => _data.Directions.RemoveAt(index), rebuildInspector: true);
        }
    }

    /// <summary>Moves a direction by <paramref name="offset"/> places in the list (ignored when it would leave the list).</summary>
    internal void MoveDirection(int index, int offset)
    {
        if (!IsDirection(index) || !IsDirection(index + offset))
        {
            return;
        }

        Edit(
            "Direction order",
            () =>
            {
                var direction = _data.Directions[index];
                _data.Directions.RemoveAt(index);
                _data.Directions.Insert(index + offset, direction);
            },
            rebuildInspector: true);
    }

    /// <summary>The middle of the widest gap between the angles, the first one from 0 when several are as wide; 0 for an empty list.</summary>
    internal static float FindFreeAngle(IReadOnlyList<DirectionalAnimation2dDirection> directions)
    {
        var angles = new List<float>(directions.Count);
        foreach (var direction in directions)
        {
            angles.Add(DirectionalAnimation2dAngles.Normalize(direction.AngleDegrees));
        }

        if (angles.Count == 0)
        {
            return 0f;
        }

        angles.Sort();
        var widestGap = 0f;
        var freeAngle = 0f;
        for (var index = 0; index < angles.Count; index++)
        {
            var next = index + 1 < angles.Count ? angles[index + 1] : angles[0] + 360f;
            var gap = next - angles[index];
            if (gap > widestGap + DirectionalAnimation2dData.AngleToleranceDegrees)
            {
                widestGap = gap;
                freeAngle = angles[index] + gap * 0.5f;
            }
        }

        return RoundAngle(DirectionalAnimation2dAngles.Normalize(freeAngle));
    }

    private bool IsDirection(int index) => _data != null && index >= 0 && index < _data.Directions.Count;

    /// <summary>Runs a change of the set as an entry of the editor history; marks the panel modified when no history holds it.</summary>
    private void Edit(string label, Action change, bool rebuildInspector = false)
    {
        if (_history.Apply(label, change, rebuildInspector) == DocumentChangeOutcome.Untracked)
        {
            SetDirty(true);
        }
    }

    /// <summary>After a load, a change, an undo or a redo: the errors and, when asked, the rows follow the set.</summary>
    private void OnDocumentChanged(bool rebuildInspector)
    {
        RefreshReferences();
        if (rebuildInspector)
        {
            RefreshInspector();
        }
    }

    private string CaptureSnapshot()
    {
        return EditorAssetWriterService.TrySerializeAsset(_data, out JObject document)
            ? document.ToString(Newtonsoft.Json.Formatting.None)
            : string.Empty;
    }

    /// <summary>Replaces the set by a snapshot of itself, keeping what the file does not hold (its catalog id and file name).</summary>
    private void RestoreSnapshot(string snapshot)
    {
        var restored = new DirectionalAnimation2dData();
        restored.Load(JObject.Parse(snapshot));
        restored.FileName = _data.FileName;
        restored.AssetId = _data.AssetId;
        _data = restored;
    }

    private void RefreshInspector()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_data == null)
        {
            _headerText.Text = "[b]Directional Animation[/b]";
            _sourceText.Text = "No directional animation loaded.";
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        _headerText.Text = $"[b]{_data.Name}[/b]";
        _sourceText.Text = _loadedRelativePath ?? string.Empty;

        var builder = new InspectorBuilder();
        var directions = builder.Category("directions", "Directions");
        directions.CustomRow("help", CreateHelpText(
            "Angle around the entity, from its forward to the camera: 0 = camera in front, 90 = camera on its left. The first direction gives the time, the events and the collisions."));
        for (var index = 0; index < _data.Directions.Count; index++)
        {
            BuildDirection(directions, index);
        }

        directions.CustomRow("add", CreateButton("Add direction", AddDirection, preferredWidth: null), spansRow: true);

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    private void BuildDirection(InspectorNodeBuilder parent, int index)
    {
        string title = $"Direction {index + 1}";
        var group = parent.Group($"direction{index}", title);
        group.Property(
            "angle",
            new InspectorProperty<float>(
                    () => IsDirection(index) ? _data.Directions[index].AngleDegrees : 0f,
                    value => TryEditDirection($"{title} angle", index, direction => direction.AngleDegrees = RoundAngle(value)))
                .WithMetadata(new InspectorPropertyMetadata { Step = 1d }),
            "Angle");
        group.Property(
            "animation",
            new InspectorProperty<Guid>(
                    () => IsDirection(index) ? _data.Directions[index].AnimationId : Guid.Empty,
                    value => TryEditDirection($"{title} animation", index, direction => direction.AnimationId = value))
                .WithEditorKey(AnimationEditorKey)
                .WithDefaultValue(Guid.Empty),
            "Animation");
        group.Property(
            "flipx",
            new InspectorProperty<bool>(
                    () => IsDirection(index) && _data.Directions[index].FlipX,
                    value => TryEditDirection($"{title} mirror", index, direction => direction.FlipX = value))
                .WithDefaultValue(false),
            "Mirror");

        var buttons = CreateButtonRow();
        var moveUp = CreateButton("Move up", () => MoveDirection(index, -1));
        moveUp.IsEnabled = index > 0;
        var moveDown = CreateButton("Move down", () => MoveDirection(index, 1));
        moveDown.IsEnabled = index + 1 < _data.Directions.Count;
        buttons.TryAddChild(moveUp);
        buttons.TryAddChild(moveDown);
        buttons.TryAddChild(CreateButton("Remove", () => RemoveDirection(index)));
        group.CustomRow("actions", buttons, spansRow: true);
    }

    private bool TryEditDirection(string label, int index, Action<DirectionalAnimation2dDirection> change)
    {
        if (!IsDirection(index))
        {
            return false;
        }

        Edit(label, () => change(_data.Directions[index]));
        return true;
    }

    // The float editor drifts (0.35 becomes 0.35000002). The tolerance of an angle is a thousandth of a degree.
    private static float RoundAngle(float angleDegrees) => MathF.Round(angleDegrees, 3);

    private static InspectorEditorRegistry CreateEditorRegistry()
    {
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<Guid>(AnimationEditorKey, CreateAnimationEditor);
        return registry;
    }

    private static IInspectorValueEditor CreateAnimationEditor(MGWindow window)
    {
        var editor = new EditorAssetValueEditor(window);
        editor.Selector.Filter = DirectionalAnimation2dDataLoader.IsAnimation;
        return editor;
    }

    private void ShowErrors()
    {
        string text = _data == null
            ? string.Empty
            : _errors.Count == 0
                ? _previewError == null ? NoErrorText : $"The preview cannot be shown: {_previewError}"
                : string.Create(CultureInfo.InvariantCulture, $"{_errors.Count} error(s): the game refuses this set.\n{string.Join("\n", _errors)}");
        if (_errorText != null)
        {
            _errorText.Text = text;
        }

        if (_inspectorErrorText != null)
        {
            _inspectorErrorText.Text = text;
        }
    }

    private MGStackPanel CreateButtonRow() => new(_window, Orientation.Horizontal) { Spacing = 4 };

    private MGTextBlock CreateHelpText(string text)
    {
        return new MGTextBlock(_window, text)
        {
            Opacity = 0.7f,
            WrapText = true,
        };
    }

    private MGButton CreateButton(string label, Action onClick, int? preferredWidth = 84)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = preferredWidth,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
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
            _statusText.Text = _statusMessage;
        }
    }
}
