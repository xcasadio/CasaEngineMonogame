using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using MGUI.Shared.Helpers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Document for a <c>.skeletonAnim</c> asset: the animated character in the standard viewport (ADR-0307), on the preview world
/// this panel builds, with the Mode command and the preview settings (Root Motion, Blend Weight, ADR-0558) in a toolbar
/// above the view. The source, status, metrics and events of the clip are in the Inspector (<see cref="CreateInspectorContent"/>) while the tab is the active document. Playback itself is driven
/// by the shared bar of its timeline (<see cref="AnimationClipTimelinePanel"/>, ADR-0550).
/// </summary>
internal sealed class AnimationClipPreviewPanel : ITimelineTransport, IDisposable
{
    private enum PreviewMode
    {
        Clip,
        Blend,
    }

    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "animationclip";

    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly IWindowInputSource _windowInputSource;
    private readonly WorldEnvironmentSettings _environmentOverride = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor);
    private readonly PreviewWorldDriver _previewWorldDriver;

    private MGElement _documentRoot;
    private MGElement _inspectorRoot;
    private WorldViewportPanel _viewportPanel;
    private MGTextBlock _titleText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGTextBlock _metricsText;
    private MGButton _modeButton;
    private MGCheckBox _rootMotionCheckBox;
    private MGElement _blendGroup;
    private MGSlider _blendSlider;
    private MGTextBlock _blendValueText;
    private int _shownBlendHundredths = int.MinValue;
    private MGInspector _inspector;
    private readonly DocumentInspectorHistory _history;

    private Entity _previewEntity;
    private SkinnedMeshComponent _skinnedMeshComponent;

    private AnimationClipAsset _animationClipAsset;
    private string _loadedRelativePath;

    // Changes the editor history could not record (no history context, or a Play session): they also mark the document.
    private bool _hasUnrecordedChanges;
    private AssetInfo _resolvedPreviewMeshAssetInfo;
    private AnimationClip _selectedClip;
    private AnimationClip _blendReferenceClip;
    private AssetHandle<AnimationClip> _selectedClipHandle;
    private AssetHandle<AnimationClip> _blendReferenceClipHandle;
    private AssetHandle<SkinnedMesh> _previewSkinnedMeshHandle;
    private AnimationClipNode _selectedClipNode;
    private AnimationClipNode _blendReferenceClipNode;
    private LinearBlendAnimationNode _linearBlendNode;
    private IAnimationGraphNode _playingGraphRoot;
    private PreviewMode _previewMode;
    private bool _isPlaying = true;
    private bool _isLooping = true;
    private bool _applyRootMotion;
    private float _playbackSpeed = 1f;
    private float _blendWeight = 0.5f;
    private float _lastRootMotionMagnitude;
    private string _lastEventName = string.Empty;

    // ADR-0557: the document owns the working list of the events of the clip and the selected ones. What the timeline, the
    // Inspector and the playback read is derived from that list when it changes, never per frame.
    private IReadOnlyList<EditableAnimationEvent> _events = Array.Empty<EditableAnimationEvent>();
    private IReadOnlyList<EditableAnimationEvent> _derivedEvents;
    private IReadOnlyList<int> _selectedEventIds = Array.Empty<int>();
    private IReadOnlyList<AnimationEventAsset> _clipEvents = Array.Empty<AnimationEventAsset>();
    private AnimationEventTrack _playbackEvents = new(Array.Empty<AnimationEventKeyframe>());
    private int _shownRootMotionThousandths = int.MinValue;
    private string _shownEventName;
    private string _statusMessage = "Open a .skeletonAnim asset from the Content Browser.";
    private bool _disposed;

    /// <param name="windowInputSource">The window input of the editor, needed by the standard viewport; null shows no viewport.</param>
    public AnimationClipPreviewPanel(MGWindow window, GraphicsDevice graphicsDevice, HostedEditorGameAdapter editorRuntime, IWindowInputSource windowInputSource = null)
    {
        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _history = new DocumentInspectorHistory(EditorHistoryContextKind.AnimationClip, OnHistoryApplied);
        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "AnimationClipPreviewWorld",
            UpdateMode = PreviewWorldUpdateMode.Continuous,
        });
    }

    public string LoadedRelativePath => _loadedRelativePath;

    public AnimationClipAsset LoadedAnimationClipAsset => _animationClipAsset;

    /// <summary>The inspector control of the panel, created by <see cref="CreateInspectorContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    /// <summary>
    /// Gives the panel the id of its history context (the id of its tab). The preview settings (Root Motion, Blend Weight)
    /// are view settings and never enter that history (ADR-0558).
    /// </summary>
    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _history.ContextId = historyContextId;
    }

    /// <summary>True when the events hold a change that the editor history does not know about.</summary>
    internal bool HasUnrecordedChanges => _hasUnrecordedChanges;

    /// <summary>Raised when <see cref="HasUnrecordedChanges"/> changes.</summary>
    internal event Action<AnimationClipPreviewPanel> DirtyStateChanged;

    /// <summary>The Save button of the Inspector: the editor saves the document, as File &gt; Save does.</summary>
    internal event Action<AnimationClipPreviewPanel> SaveRequested;

    /// <summary>
    /// Writes the events of the working list to the file of the clip (ADR-0557), and nothing else. The file is the one the
    /// catalogue names now, so a renamed asset is followed and a deleted one is not written back.
    /// </summary>
    internal bool TrySaveDocument(out string errorMessage)
    {
        _inspector?.CommitPendingEdit();
        if (_animationClipAsset == null || _selectedClip == null)
        {
            errorMessage = "No animation clip is loaded.";
            return false;
        }

        if (!AnimationClipEventsWriter.TrySave(GetClipFullPath(), _clipEvents, _selectedClip.Skeleton, _animationClipAsset.Name, out errorMessage))
        {
            SetStatusMessage(errorMessage);
            return false;
        }

        _animationClipAsset.Events.Clear();
        _animationClipAsset.Events.AddRange(_clipEvents);
        SetUnrecordedChanges(false);
        SetStatusMessage($"Saved {_loadedRelativePath}");
        return true;
    }

    /// <summary>Reads the events of the file again, dropping the changes of the document and its history.</summary>
    internal bool ReloadFromDisk()
    {
        if (!TryReadFileEvents(out IReadOnlyList<AnimationEventAsset> events))
        {
            SetStatusMessage($"Cannot reload {_loadedRelativePath}");
            return false;
        }

        ReplaceEventsFromFile(events);
        SetStatusMessage($"Reloaded {_loadedRelativePath}");
        return true;
    }

    private Guid ClipAssetId => _animationClipAsset.AssetId != Guid.Empty ? _animationClipAsset.AssetId : _animationClipAsset.Id;

    private string GetClipFullPath()
    {
        string relativePath = AssetCatalog.Get(ClipAssetId)?.FileName;
        return Path.Combine(EngineEnvironment.ProjectPath,
            string.IsNullOrWhiteSpace(relativePath) ? _loadedRelativePath : relativePath);
    }

    private bool TryReadFileEvents(out IReadOnlyList<AnimationEventAsset> events)
    {
        events = null;
        if (_animationClipAsset == null)
        {
            return false;
        }

        try
        {
            var asset = new AnimationClipAsset();
            asset.Load(JsonHelper.ParseObject(File.ReadAllText(GetClipFullPath())));
            events = asset.Events;
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            return false;
        }
    }

    private void ReplaceEventsFromFile(IReadOnlyList<AnimationEventAsset> events)
    {
        _animationClipAsset.Events.Clear();
        _animationClipAsset.Events.AddRange(events);
        ShowClipEvents(_animationClipAsset.Events);
        _history.ClearAndMarkSaved();
        SetUnrecordedChanges(false);
    }

    private void SetUnrecordedChanges(bool value)
    {
        _hasUnrecordedChanges = value;
        DirtyStateChanged?.Invoke(this);
    }

    /// <summary>The Root Motion check box of the toolbar, created by <see cref="CreateContent"/>. For tests.</summary>
    internal MGCheckBox RootMotionCheckBox => _rootMotionCheckBox;

    /// <summary>The Blend Weight label, slider and value of the toolbar, shown in the blend mode only. For tests.</summary>
    internal MGElement BlendWeightGroup => _blendGroup;

    internal MGSlider BlendWeightSlider => _blendSlider;

    /// <summary>
    /// Builds the content of the tab on first call; returns the same element afterwards: the toolbar (Mode, Root Motion,
    /// Blend Weight) above the standard viewport. The toolbar wraps when it lacks room.
    /// </summary>
    public MGElement CreateContent()
    {
        if (_documentRoot != null)
        {
            return _documentRoot;
        }

        var toolbar = new MGWrapPanel(_window, Orientation.Horizontal)
        {
            Spacing = 8,
            Margin = new Thickness(4, 4, 4, 4),
        };
        _modeButton = CreateButton("Mode: Clip", TogglePreviewMode);
        toolbar.TryAddChild(_modeButton);
        toolbar.TryAddChild(CreateRootMotionCheckBox());
        toolbar.TryAddChild(CreateBlendWeightGroup());

        var root = new MGDockPanel(_window);
        root.TryAddChild(toolbar, Dock.Top);

        if (_windowInputSource != null && _graphicsDevice != null && _editorRuntime != null)
        {
            EnsurePreviewSceneCreated();

            // ADR-0307: the preview world of the clip is shown in the standard viewport, which frames the character when it opens.
            // A click selects the character, so F frames it again as in the entity document; it cannot be moved.
            _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
            {
                EnablePreviewSelection = true,
                EnablePreviewGizmo = false,
                PlayPauseKey = () => TimelineTransportCommands.PlayPauseFromKey(this),
                PreviewSubject = () => _previewEntity,
                FocusBoundsOverride = TryGetCharacterFocusBounds,
            };
            root.TryAddChild(_viewportPanel.CreateContent(), Dock.Top);
            _viewportPanel.SetWorldOverride(_previewWorldDriver.World);
            _viewportPanel.SetEnvironmentOverride(_environmentOverride);
            FrameCharacter();
        }
        else
        {
            SetStatusMessage("The 3D preview needs the editor window input, which is not available.");
        }

        _documentRoot = root;
        UpdateModeButton();
        RefreshPreviewSettings();
        return _documentRoot;
    }

    /// <summary>
    /// The Inspector content of the tab: title, source, status, the metrics of the playback and the events of the clip.
    /// Shown by the editor's Inspector while the tab is the active document; built on first call.
    /// </summary>
    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _titleText = new MGTextBlock(_window, "[b]Animation Clip Preview[/b]")
        {
            Margin = new Thickness(4, 4, 4, 0),
            Opacity = EditorThemePalette.PrimaryHeaderOpacity,
            WrapText = true,
        };

        _sourceText = new MGTextBlock(_window, "No animation clip loaded.")
        {
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = EditorThemePalette.SecondaryHeadingOpacity,
            WrapText = true,
        };

        _statusText = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(_statusMessage))
        {
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            FontSize = 10,
            WrapText = true,
        };

        _metricsText = new MGTextBlock(_window, "Root Motion Δ: --")
        {
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            FontSize = 10,
            WrapText = true,
            MinLines = 1,
            HasStableTextFootprint = true,
        };

        // The events of the clip: one inspector, kept for the panel's lifetime, with its own scrolling and search.
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = EditorInspectorOptions.CreateEditorRegistry(),
            Margin = new Thickness(4, 4, 4, 4),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);
        BuildInspectorTree();

        var root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        root.TryAddChild(_titleText, Dock.Top);
        var documentBar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(4, 4, 4, 4),
        };
        documentBar.TryAddChild(CreateButton("Save", () => SaveRequested?.Invoke(this)));
        documentBar.TryAddChild(CreateButton("Reload", () => ReloadFromDisk()));
        root.TryAddChild(documentBar, Dock.Top);
        root.TryAddChild(_sourceText, Dock.Top);
        root.TryAddChild(_statusText, Dock.Top);
        root.TryAddChild(_metricsText, Dock.Top);
        root.TryAddChild(_inspector, Dock.Top);
        _inspectorRoot = root;

        RefreshHeaderText();
        _shownRootMotionThousandths = int.MinValue;
        RefreshMetricsText();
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

    private void BuildInspectorTree()
    {
        var builder = new InspectorBuilder();
        AddEventsCategory(builder);

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    /// <summary>
    /// Takes <paramref name="events"/> as the working list of the document, with nothing selected. Called by <see cref="LoadAsset"/>.
    /// </summary>
    internal void ShowClipEvents(IReadOnlyList<AnimationEventAsset> events)
    {
        _events = AnimationEventListEdits.FromAssets(events ?? Array.Empty<AnimationEventAsset>());
        _selectedEventIds = Array.Empty<int>();
        _derivedEvents = null;
        RefreshEvents();
    }

    /// <summary>The working list of the events, sorted by time.</summary>
    internal IReadOnlyList<EditableAnimationEvent> EditableEvents => _events;

    internal IReadOnlyList<int> SelectedEventIds => _selectedEventIds;

    /// <summary>The events the playback of the preview crosses: those of the working list that have a name.</summary>
    internal AnimationEventTrack PlaybackEvents => _playbackEvents;

    /// <summary>Selects events; a selection is not an entry of the history. Identifiers that are not in the list are ignored.</summary>
    internal void SelectEvents(IReadOnlyCollection<int> ids)
    {
        _selectedEventIds = _events.Where(item => ids.Contains(item.Id)).Select(item => item.Id).ToArray();
    }

    /// <summary>
    /// Takes the list and the selection of one edit as one entry of the editor history, which puts both back on undo. An edit
    /// that leaves the list as it was adds no entry; its selection and its message still apply.
    /// </summary>
    internal DocumentChangeOutcome ApplyEventEdit(string label, AnimationEventListEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);

        DocumentChangeOutcome outcome = _history.ApplySnapshot(
            label,
            () => RestoreEvents(new EventsSnapshot(edit.Events, edit.SelectedIds)),
            () => new EventsSnapshot(_events, _selectedEventIds),
            RestoreEvents,
            EventsSnapshotComparer.Instance,
            false);
        if (outcome == DocumentChangeOutcome.Untracked)
        {
            SetUnrecordedChanges(true);
        }

        if (edit.Message != null)
        {
            SetStatusMessage(edit.Message);
        }

        RefreshEvents();
        return outcome;
    }

    private void RestoreEvents(EventsSnapshot snapshot)
    {
        _events = snapshot.Events;
        _selectedEventIds = snapshot.SelectedIds;
    }

    private void RefreshEvents()
    {
        if (ReferenceEquals(_derivedEvents, _events))
        {
            return;
        }

        _derivedEvents = _events;
        _clipEvents = _events.Select(item => item.Event).ToArray();
        _playbackEvents = new AnimationEventTrack(_clipEvents
            .Where(item => !string.IsNullOrWhiteSpace(item.EventName) && item.TimeSeconds >= 0f)
            .OrderBy(item => item.TimeSeconds)
            .Select(item => new AnimationEventKeyframe(item.TimeSeconds, item.EventName))
            .ToArray());
        if (_inspector != null)
        {
            BuildInspectorTree();
        }
    }

    /// <summary>The Events category, present when the clip has events (ADR-0444, D12).</summary>
    private void AddEventsCategory(InspectorBuilder builder)
    {
        if (_clipEvents.Count == 0)
        {
            return;
        }

        var events = builder.Category("events", "Events");
        for (int index = 0; index < _clipEvents.Count; index++)
        {
            AnimationEventAsset animationEvent = _clipEvents[index];
            string label = string.Create(CultureInfo.InvariantCulture, $"{animationEvent.TimeSeconds:F2} s  {animationEvent.EventName}");
            string value = DescribeEventSound(animationEvent.Sound);
            InspectorNodeBuilder eventRow = events.Property($"event{index}", new InspectorProperty<string>(() => value), label);
            AddSurfaceRows(eventRow, animationEvent.Sound?.Surfaces);
        }
    }

    /// <summary>One row per surface under the event (ADR-0545), in the order of the file: "on &lt;surface&gt;" and its sound.</summary>
    private static void AddSurfaceRows(InspectorNodeBuilder eventRow, IReadOnlyList<AnimationEventSurfaceSoundAsset> surfaces)
    {
        for (int index = 0; index < (surfaces?.Count ?? 0); index++)
        {
            string soundName = DescribeSoundAsset(surfaces[index].SoundAssetId);
            eventRow.Property($"surface{index}", new InspectorProperty<string>(() => soundName), $"on {surfaces[index].Surface}");
        }
    }

    /// <summary>The name of a <c>.sound</c> in the catalog, or its id when the catalog does not have it.</summary>
    private static string DescribeSoundAsset(Guid soundAssetId)
    {
        string name = AssetCatalog.Get(soundAssetId)?.Name;
        return string.IsNullOrWhiteSpace(name) ? soundAssetId.ToString("D") : name;
    }

    /// <summary>
    /// The sound of an event as the Inspector shows it: "No sound", or its asset, then bone, follow and group when set. Its
    /// surfaces have their own rows.
    /// </summary>
    internal static string DescribeEventSound(AnimationEventSoundAsset sound)
    {
        if (sound == null)
        {
            return "No sound";
        }

        string text = DescribeSoundAsset(sound.SoundAssetId);
        if (sound.Volume != 1f)
        {
            text += string.Create(CultureInfo.InvariantCulture, $", volume {sound.Volume:0.##}");
        }

        text += string.IsNullOrEmpty(sound.BoneName) ? ", at the root" : $", bone {sound.BoneName}";
        if (sound.Follow)
        {
            text += ", follow";
        }

        if (!string.IsNullOrEmpty(sound.Group))
        {
            text += $", group {sound.Group}";
        }

        return text;
    }

    private MGElement CreateRootMotionCheckBox()
    {
        _rootMotionCheckBox = new MGCheckBox(_window)
        {
            VerticalAlignment = VerticalAlignment.Center,
        };
        _rootMotionCheckBox.SetContent(new MGTextBlock(_window, "Root Motion")
        {
            VerticalAlignment = VerticalAlignment.Center,
        });
        _rootMotionCheckBox.OnCheckStateChanged += (_, args) => SetApplyRootMotion(args.NewValue == true);
        return _rootMotionCheckBox;
    }

    private MGElement CreateBlendWeightGroup()
    {
        var group = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };
        group.TryAddChild(new MGTextBlock(_window, "Blend Weight") { VerticalAlignment = VerticalAlignment.Center });
        _blendSlider = new MGSlider(_window, 0f, 1f, _blendWeight)
        {
            PreferredWidth = 120,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _blendSlider.ValueChangedNonAlloc += (_, args) => SetBlendWeight(args.NewValue);
        group.TryAddChild(_blendSlider);
        _blendValueText = new MGTextBlock(_window, string.Empty)
        {
            MinWidth = 30,
            VerticalAlignment = VerticalAlignment.Center,
        };
        group.TryAddChild(_blendValueText);

        var toolTip = new MGToolTip(_window, group, 0, 0);
        toolTip.SetContent(new MGTextBlock(toolTip, "0 shows the blend clip, 1 shows the open clip."));
        group.ToolTip = toolTip;
        _blendGroup = group;
        return group;
    }

    /// <summary>Puts the toolbar controls on the state of the preview: Blend Weight is shown in the blend mode only.</summary>
    private void RefreshPreviewSettings()
    {
        if (_blendGroup == null)
        {
            return;
        }

        _rootMotionCheckBox.IsChecked = _applyRootMotion;
        _blendSlider.Value = _blendWeight;
        _blendGroup.Visibility = _previewMode == PreviewMode.Blend && _blendReferenceClip != null
            ? Visibility.Visible
            : Visibility.Collapsed;
        RefreshBlendValueText();
    }

    private void RefreshBlendValueText()
    {
        int hundredths = (int)MathF.Round(_blendWeight * 100f);
        if (_blendValueText == null || hundredths == _shownBlendHundredths)
        {
            return;
        }

        _shownBlendHundredths = hundredths;
        _blendValueText.Text = (hundredths / 100f).ToString("0.00", CultureInfo.InvariantCulture);
    }

    private void SetApplyRootMotion(bool value)
    {
        if (value == _applyRootMotion)
        {
            return;
        }

        _applyRootMotion = value;
        ApplyPreviewPlaybackConfiguration(resetTime: true);
        ResetPreviewTransform();
    }

    private void SetBlendWeight(float value)
    {
        _blendWeight = value;
        if (_linearBlendNode != null)
        {
            _linearBlendNode.Weight = value;
        }

        RefreshBlendValueText();
    }

    /// <summary>After a change of the document, an undo or a redo: the rows show the state again.</summary>
    private void OnHistoryApplied(bool rebuildInspector)
    {
        RefreshEvents();
        _inspector?.RefreshValues();
    }

    private void FrameCharacter()
    {
        if (_viewportPanel == null)
        {
            return;
        }

        // The first refresh materialises the entity and poses its skeleton, which gives the bounds to frame.
        _previewWorldDriver.RefreshNow();
        if (TryGetSkeletonBounds(out BoundingBox skeletonBounds))
        {
            _viewportPanel.FocusBounds(skeletonBounds);
        }
        else
        {
            _viewportPanel.FocusEntity(_previewEntity);
        }
    }

    private bool TryGetCharacterFocusBounds(Entity entity, out BoundingBox bounds)
    {
        if (!ReferenceEquals(entity, _previewEntity))
        {
            bounds = default;
            return false;
        }

        return TryGetSkeletonBounds(out bounds);
    }

    /// <summary>
    /// The bounds of the posed joints in the world, widened by a margin for the skin around them. The bounds of the component
    /// come from the unskinned vertices and ignore the scale a skeleton can carry (an armature in centimetres), so they can be
    /// far larger than the character; the joints are where the skin is drawn.
    /// </summary>
    private bool TryGetSkeletonBounds(out BoundingBox bounds)
    {
        bounds = default;
        SkeletonPoseModel pose = _skinnedMeshComponent?.CurrentModelPose;
        if (pose == null || pose.Count == 0)
        {
            return false;
        }

        Matrix world = _skinnedMeshComponent.WorldMatrixWithScale;
        Vector3 min = new(float.MaxValue);
        Vector3 max = new(float.MinValue);
        for (int jointIndex = 0; jointIndex < pose.Count; jointIndex++)
        {
            Vector3 position = Vector3.Transform(pose.GetTransform(jointIndex).Translation, world);
            min = Vector3.Min(min, position);
            max = Vector3.Max(max, position);
        }

        Vector3 extent = max - min;
        float margin = MathF.Max(MathF.Max(extent.X, extent.Y), extent.Z) * 0.15f;
        if (margin <= 0f)
        {
            margin = 0.5f;
        }

        bounds = new BoundingBox(min - new Vector3(margin), max + new Vector3(margin));
        return true;
    }

    public void LoadAsset(AnimationClipAsset animationClipAsset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(animationClipAsset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        // A value typed but not validated belongs to the clip being replaced.
        _inspector?.CommitPendingEdit();
        _animationClipAsset = animationClipAsset;
        _hasUnrecordedChanges = false;
        ShowClipEvents(animationClipAsset.Events);
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _resolvedPreviewMeshAssetInfo = null;
        ReleaseClipHandles();
        _selectedClipNode = null;
        _blendReferenceClipNode = null;
        _linearBlendNode = null;
        _playingGraphRoot = null;
        _previewMode = PreviewMode.Clip;
        _isPlaying = true;
        _isLooping = true;
        _applyRootMotion = false;
        _playbackSpeed = 1f;
        _blendWeight = 0.5f;
        _history.ClearAndMarkSaved();
        _lastRootMotionMagnitude = 0f;
        _lastEventName = string.Empty;

        EnsurePreviewSceneCreated();
        ClearPreviewMesh();

        try
        {
            Guid clipAssetId = animationClipAsset.AssetId != Guid.Empty ? animationClipAsset.AssetId : animationClipAsset.Id;
            _selectedClipHandle = _editorRuntime.AssetContentManager.Acquire<AnimationClip>(clipAssetId);
            _selectedClip = _selectedClipHandle.Asset;
            _resolvedPreviewMeshAssetInfo = ResolvePreviewMeshAsset(animationClipAsset);
            if (_resolvedPreviewMeshAssetInfo == null)
            {
                SetStatusMessage("No compatible skinned mesh asset was found for this clip skeleton.");
            }
            else
            {
                LoadCompatibleSkinnedMesh(_resolvedPreviewMeshAssetInfo);
                _blendReferenceClip = ResolveBlendReferenceClip(clipAssetId);
                SetStatusMessage(_blendReferenceClip != null
                    ? $"Blend partner: {_blendReferenceClip.Name}."
                    : "No secondary clip available for blend preview.");
            }
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            ReleaseClipHandles();
            SetStatusMessage($"Preview load failed: {exception.Message}");
        }

        ApplyPreviewPlaybackConfiguration(resetTime: true);
        ResetPreviewTransform();
        RefreshHeaderText();
        _inspector?.RefreshValues();
        RefreshPreviewSettings();
        RefreshMetricsText();
        FrameCharacter();
    }

    /// <summary>
    /// Takes the current instances of the previewed mesh and clips again when one of <paramref name="assetIds"/> is part of
    /// them (ADR-0515); the edited clip asset and its history stay.
    /// </summary>
    public void ReloadModel(IReadOnlyCollection<Guid> assetIds)
    {
        if (_animationClipAsset == null || _resolvedPreviewMeshAssetInfo == null || _previewWorldDriver.World == null
            || !IsPreviewMadeOf(assetIds))
        {
            return;
        }

        float time = _selectedClipNode?.TimeSeconds ?? 0f;
        ClearPreviewMesh();
        ReleaseClipHandles();
        _selectedClipNode = null;
        _blendReferenceClipNode = null;
        _linearBlendNode = null;
        _playingGraphRoot = null;

        try
        {
            Guid clipAssetId = _animationClipAsset.AssetId != Guid.Empty ? _animationClipAsset.AssetId : _animationClipAsset.Id;
            _selectedClipHandle = _editorRuntime.AssetContentManager.Acquire<AnimationClip>(clipAssetId);
            _selectedClip = _selectedClipHandle.Asset;
            LoadCompatibleSkinnedMesh(_resolvedPreviewMeshAssetInfo);
            _blendReferenceClip = ResolveBlendReferenceClip(clipAssetId);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            ReleaseClipHandles();
            SetStatusMessage($"Preview reload failed: {exception.Message}");
        }

        // The preview keeps its time, its playback and its mode over the reload.
        ApplyPreviewPlaybackConfiguration(resetTime: true);
        SetClipTime(time);

        // A document without changes follows its file; a saved one finds there what it already shows and keeps its history.
        if (!_hasUnrecordedChanges && !_history.IsModified && TryReadFileEvents(out IReadOnlyList<AnimationEventAsset> events)
            && !events.SequenceEqual(_clipEvents))
        {
            ReplaceEventsFromFile(events);
        }
    }

    private bool IsPreviewMadeOf(IReadOnlyCollection<Guid> assetIds)
    {
        if (assetIds.Contains(_resolvedPreviewMeshAssetInfo.Id)
            || assetIds.Contains(_animationClipAsset.AssetId != Guid.Empty ? _animationClipAsset.AssetId : _animationClipAsset.Id))
        {
            return true;
        }

        return _skinnedMeshComponent?.SkinnedMesh is { } mesh
            && (assetIds.Contains(mesh.RiggedModelAssetId) || assetIds.Contains(mesh.SkeletonAssetId)
                || assetIds.Contains(mesh.DefaultAnimationClipAssetId) || mesh.AnimationClipAssetIds.Any(assetIds.Contains));
    }

    public void Update(GameTime gameTime)
    {
        if (_previewWorldDriver.World == null || _skinnedMeshComponent == null)
        {
            return;
        }

        float previousClipTime = _selectedClipNode?.TimeSeconds ?? 0f;
        _previewWorldDriver.Tick(gameTime);
        RecordCrossedEvent(previousClipTime);
        if (_isPlaying && !_isLooping && _selectedClipNode != null && _selectedClip != null
            && _selectedClipNode.TimeSeconds >= _selectedClip.DurationSeconds)
        {
            _isPlaying = false;
            _skinnedMeshComponent.PauseAnimation();
        }

        var rootMotionDelta = _skinnedMeshComponent.ConsumeRootMotionDelta();
        _lastRootMotionMagnitude = rootMotionDelta.Translation.Length();
        if (_applyRootMotion)
        {
            Quaternion orientation = _skinnedMeshComponent.LocalOrientation;
            _skinnedMeshComponent.LocalPosition += GetRootMotionTranslation(rootMotionDelta.Translation, _skinnedMeshComponent.LocalScale, orientation);
            _skinnedMeshComponent.LocalOrientation = Quaternion.Normalize(orientation * rootMotionDelta.Rotation);
        }

        RefreshMetricsText();
    }

    /// <summary>The move of the character for a root motion translation: scaled, then turned the way the character faces.</summary>
    internal static Vector3 GetRootMotionTranslation(Vector3 translation, Vector3 scale, Quaternion orientation)
    {
        return Vector3.Transform(translation * scale, orientation);
    }

    internal static string FindLastCrossedEvent(AnimationEventTrack events, float previousTimeSeconds, float currentTimeSeconds)
    {
        if (events == null)
        {
            return null;
        }

        // Same interval as the controller: open at the previous time, closed at the current one. A current time lower
        // than the previous one means the loop started again. The keyframes are sorted by time.
        bool wrapped = currentTimeSeconds < previousTimeSeconds;
        string beforeWrap = null;
        string afterWrap = null;
        for (int index = 0; index < events.Count; index++)
        {
            AnimationEventKeyframe keyframe = events.GetKeyframe(index);
            if (wrapped && keyframe.TimeSeconds > 0f && keyframe.TimeSeconds <= currentTimeSeconds)
            {
                afterWrap = keyframe.EventName;
            }
            else if (keyframe.TimeSeconds > previousTimeSeconds && (wrapped || keyframe.TimeSeconds <= currentTimeSeconds))
            {
                beforeWrap = keyframe.EventName;
            }
        }

        return afterWrap ?? beforeWrap;
    }

    /// <summary>The last event the step of the clip node crossed. A graph raises no event (ADR-0444), so the preview finds it itself.</summary>
    private void RecordCrossedEvent(float previousTimeSeconds)
    {
        if (_selectedClipNode == null)
        {
            return;
        }

        string eventName = FindLastCrossedEvent(_playbackEvents, previousTimeSeconds, _selectedClipNode.TimeSeconds);
        if (eventName != null)
        {
            _lastEventName = eventName;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // The viewport goes first: it stops showing the preview world before the world is released.
        _viewportPanel?.Dispose();
        _viewportPanel = null;

        ReleaseSkinnedMeshHandle();
        ReleaseClipHandles();
        _previewWorldDriver.Dispose();

        _previewEntity = null;
        _skinnedMeshComponent = null;
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = 90,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private void EnsurePreviewSceneCreated()
    {
        if (_previewWorldDriver.World != null)
        {
            return;
        }

        _previewWorldDriver.Rebuild(world =>
        {
            PreviewWorldLightRig.AddDefaultLights(world);

            _previewEntity = new Entity
            {
                Name = "AnimationClipPreviewEntity",
            };

            _skinnedMeshComponent = new SkinnedMeshComponent();
            _previewEntity.RootComponent = _skinnedMeshComponent;
            world.AddEntity(_previewEntity);
        });
        ResetPreviewTransform();
    }

    private void LoadCompatibleSkinnedMesh(AssetInfo previewMeshAssetInfo)
    {
        if (_skinnedMeshComponent == null)
        {
            return;
        }

        // The mesh is assigned directly on the component, without going through SkinnedMeshAssetId: the
        // component takes no handle of its own for it (SkinnedMeshComponent), so this panel keeps the hold
        // and gives it back in ReleaseSkinnedMeshHandle.
        _previewSkinnedMeshHandle = _editorRuntime.AssetContentManager.Acquire<SkinnedMesh>(previewMeshAssetInfo.Id);
        var skinnedMesh = _previewSkinnedMeshHandle.Asset;
        skinnedMesh.Initialize(_editorRuntime.AssetContentManager);
        _skinnedMeshComponent.SkinnedMesh = skinnedMesh;
    }

    private void ClearPreviewMesh()
    {
        ReleaseSkinnedMeshHandle();

        if (_skinnedMeshComponent == null)
        {
            return;
        }

        _skinnedMeshComponent.ClearTwoBoneIkConstraints();
        _skinnedMeshComponent.StopAnimation();
        _skinnedMeshComponent.SkinnedMesh = null;
    }

    /// <summary>Gives back the clip and blend-reference clip holds taken by <see cref="LoadAsset"/>.</summary>
    private void ReleaseClipHandles()
    {
        _selectedClipHandle?.Dispose();
        _selectedClipHandle = null;
        _selectedClip = null;

        _blendReferenceClipHandle?.Dispose();
        _blendReferenceClipHandle = null;
        _blendReferenceClip = null;
    }

    /// <summary>Gives back the preview mesh hold taken by <see cref="LoadCompatibleSkinnedMesh"/>.</summary>
    private void ReleaseSkinnedMeshHandle()
    {
        _previewSkinnedMeshHandle?.Dispose();
        _previewSkinnedMeshHandle = null;
    }

    internal AssetInfo ResolvePreviewMeshAsset(AnimationClipAsset animationClipAsset)
    {
        AssetInfo bestMatch = null;
        Guid currentClipId = animationClipAsset.AssetId != Guid.Empty ? animationClipAsset.AssetId : animationClipAsset.Id;

        foreach (var assetInfo in AssetCatalog.AssetInfos)
        {
            if (!assetInfo.FileName.EndsWith(Constants.FileNameExtensions.Model, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string fullPath = Path.Combine(EngineEnvironment.ProjectPath, assetInfo.FileName);
            if (!TryLoadSkinnedMeshAsset(fullPath, out var skinnedMeshAsset))
            {
                continue;
            }

            if (skinnedMeshAsset.SkeletonAssetId != animationClipAsset.SkeletonAssetId)
            {
                continue;
            }

            if (skinnedMeshAsset.DefaultAnimationClipAssetId == currentClipId)
            {
                return assetInfo;
            }

            for (int clipIndex = 0; clipIndex < skinnedMeshAsset.AnimationClipAssetIds.Count; clipIndex++)
            {
                if (skinnedMeshAsset.AnimationClipAssetIds[clipIndex] == currentClipId)
                {
                    return assetInfo;
                }
            }

            bestMatch ??= assetInfo;
        }

        return bestMatch;
    }

    private AnimationClip ResolveBlendReferenceClip(Guid selectedClipAssetId)
    {
        if (_skinnedMeshComponent?.SkinnedMesh == null)
        {
            return null;
        }

        var skinnedMesh = _skinnedMeshComponent.SkinnedMesh;
        if (skinnedMesh.DefaultAnimationClipAssetId != Guid.Empty && skinnedMesh.DefaultAnimationClipAssetId != selectedClipAssetId)
        {
            _blendReferenceClipHandle = _editorRuntime.AssetContentManager.Acquire<AnimationClip>(skinnedMesh.DefaultAnimationClipAssetId);
            return _blendReferenceClipHandle.Asset;
        }

        for (int clipIndex = 0; clipIndex < skinnedMesh.AnimationClipAssetIds.Count; clipIndex++)
        {
            Guid clipAssetId = skinnedMesh.AnimationClipAssetIds[clipIndex];
            if (clipAssetId == selectedClipAssetId)
            {
                continue;
            }

            _blendReferenceClipHandle = _editorRuntime.AssetContentManager.Acquire<AnimationClip>(clipAssetId);
            return _blendReferenceClipHandle.Asset;
        }

        return null;
    }

    /// <summary>The clip the preview plays, or null.</summary>
    internal AnimationClip PreviewClip => _selectedClip;

    /// <summary>The events of the working list, as the Inspector and the timeline list them.</summary>
    internal IReadOnlyList<AnimationEventAsset> ClipEvents => _clipEvents;

    string ITimelineTransport.UnavailableReason
        => _selectedClip != null && _selectedClipNode != null ? null : "No preview is available for this clip.";

    TimelineTransportStatus ITimelineTransport.Status => _isPlaying ? TimelineTransportStatus.Playing : TimelineTransportStatus.Paused;

    double ITimelineTransport.TimeSeconds => GetTransportTimeSeconds();

    double? ITimelineTransport.DurationSeconds => _selectedClip?.DurationSeconds;

    double ITimelineTransport.FrameSeconds => 1d / 60d;

    float ITimelineTransport.SeekProgress => 0f;

    bool ITimelineTransport.Loop => _isLooping;

    float ITimelineTransport.Speed => _playbackSpeed;

    void ITimelineTransport.TogglePlayPause() => SetPlaying(!_isPlaying);

    void ITimelineTransport.GoToStart()
    {
        SetPlaying(false);
        SetClipTime(0f);
        ResetPreviewTransform();
    }

    void ITimelineTransport.SeekTo(double seconds)
    {
        SetPlaying(false);
        SetClipTime((float)seconds);
    }

    void ITimelineTransport.StepFrame(int direction)
    {
        SetPlaying(false);
        float time = GetTransportTimeSeconds() + (direction / 60f);
        float period = _selectedClip?.LoopPeriodSeconds ?? 0f;
        if (_isLooping && period > 0f)
        {
            time = ((time % period) + period) % period;
        }

        SetClipTime(time);
    }

    void ITimelineTransport.CancelSeek()
    {
    }

    // A view setting of the open document, like the speed: not saved and not in the history (ADR-0550).
    void ITimelineTransport.SetLoop(bool loop)
    {
        _isLooping = loop;
        ApplyPreviewPlaybackConfiguration(resetTime: false);
    }

    void ITimelineTransport.SetSpeed(float speed)
    {
        _playbackSpeed = speed;
        ApplyPreviewPlaybackConfiguration(resetTime: false);
    }

    private float GetTransportTimeSeconds()
    {
        if (_selectedClipNode == null || _selectedClip == null)
        {
            return 0f;
        }

        return Math.Min(_selectedClipNode.TimeSeconds, _selectedClip.DurationSeconds);
    }

    private void SetPlaying(bool playing)
    {
        if (_selectedClipNode == null)
        {
            return;
        }

        _isPlaying = playing;
        if (playing)
        {
            _skinnedMeshComponent.ResumeAnimation();
        }
        else
        {
            _skinnedMeshComponent.PauseAnimation();
        }
    }

    /// <summary>Puts both clips of the graph at a time, the blend partner following the previewed clip, and poses the character.</summary>
    private void SetClipTime(float seconds)
    {
        if (_selectedClipNode == null || _selectedClip == null)
        {
            return;
        }

        _selectedClipNode.TimeSeconds = Math.Clamp(seconds, 0f, Math.Max(_selectedClip.DurationSeconds, _selectedClip.LoopPeriodSeconds));
        if (_blendReferenceClipNode != null)
        {
            _blendReferenceClipNode.TimeSeconds = _selectedClipNode.TimeSeconds;
        }

        _previewWorldDriver.RefreshNow();

        // A jump in time is not a move of the character.
        _skinnedMeshComponent.ConsumeRootMotionDelta();
        RefreshMetricsText();
    }

    /// <summary>
    /// Puts the preview in the blend mode or back in the clip mode, as the Mode button does. False when the blend mode is asked
    /// and the mesh has no second clip to mix with.
    /// </summary>
    internal bool SetBlendMode(bool blend)
    {
        if ((_previewMode == PreviewMode.Blend) != blend)
        {
            TogglePreviewMode();
        }

        return (_previewMode == PreviewMode.Blend) == blend;
    }

    private void TogglePreviewMode()
    {
        if (_previewMode == PreviewMode.Clip)
        {
            if (_blendReferenceClip == null)
            {
                SetStatusMessage("Blend preview unavailable because no second clip was found on the compatible mesh.");
                return;
            }

            _previewMode = PreviewMode.Blend;
        }
        else
        {
            _previewMode = PreviewMode.Clip;
        }

        ApplyPreviewPlaybackConfiguration(resetTime: true);
        ResetPreviewTransform();
        UpdateModeButton();
        RefreshPreviewSettings();
    }

    private void ApplyPreviewPlaybackConfiguration(bool resetTime)
    {
        if (_skinnedMeshComponent?.SkinnedMesh?.RiggedModel == null || _selectedClip == null)
        {
            UpdateModeButton();
            RefreshPreviewSettings();
            return;
        }

        // The component animates through its own runtime (SkinnedMeshAnimationRuntime), not through the controller of the
        // rigged model: the clip is played as a graph on the component, so the pose it draws is the one of the clip.
        _skinnedMeshComponent.RootMotionMode = _applyRootMotion ? RootMotionMode.Apply : RootMotionMode.Observe;

        _selectedClipNode ??= new AnimationClipNode(_selectedClip, _isLooping);
        _selectedClipNode.Loop = _isLooping;
        _selectedClipNode.Speed = _playbackSpeed;
        if (resetTime)
        {
            _selectedClipNode.TimeSeconds = 0f;
        }

        IAnimationGraphNode graphRoot = _selectedClipNode;
        if (_previewMode == PreviewMode.Blend && _blendReferenceClip != null)
        {
            _blendReferenceClipNode ??= new AnimationClipNode(_blendReferenceClip, _isLooping);
            _linearBlendNode ??= new LinearBlendAnimationNode(_blendReferenceClipNode, _selectedClipNode, _blendWeight);

            _blendReferenceClipNode.Loop = _isLooping;
            _blendReferenceClipNode.Speed = _playbackSpeed;
            _linearBlendNode.Weight = _blendWeight;
            if (resetTime)
            {
                _blendReferenceClipNode.TimeSeconds = 0f;
            }

            graphRoot = _linearBlendNode;
        }

        if (resetTime || !ReferenceEquals(_playingGraphRoot, graphRoot))
        {
            _skinnedMeshComponent.PlayAnimationGraph(graphRoot);
            _playingGraphRoot = graphRoot;
        }

        if (_isPlaying)
        {
            _skinnedMeshComponent!.ResumeAnimation();
        }
        else
        {
            _skinnedMeshComponent!.PauseAnimation();
        }

        UpdateModeButton();
        RefreshPreviewSettings();
    }

    private void ResetPreviewTransform()
    {
        if (_skinnedMeshComponent == null)
        {
            return;
        }

        _skinnedMeshComponent.LocalPosition = Vector3.Zero;
        _skinnedMeshComponent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.Pi);
        _skinnedMeshComponent.LocalScale = Vector3.One;
    }

    private void RefreshHeaderText()
    {
        if (_titleText != null)
        {
            string title = _animationClipAsset?.Name;
            _titleText.Text = string.IsNullOrWhiteSpace(title)
                ? "[b]Animation Clip Preview[/b]"
                : $"[b]Animation Clip Preview[/b]  [opacity=0.7]{FTTokenizer.EscapeMarkdown(title)}";
        }

        if (_sourceText != null)
        {
            string meshLabel = _resolvedPreviewMeshAssetInfo?.Name ?? "<no compatible mesh>";
            string clipSource = string.IsNullOrWhiteSpace(_loadedRelativePath) ? "No asset loaded." : FTTokenizer.EscapeMarkdown(_loadedRelativePath);
            _sourceText.Text = $"{clipSource}\nPreview mesh: {FTTokenizer.EscapeMarkdown(meshLabel)}";
        }
    }

    /// <summary>
    /// Updates the metrics line: what the playback bar does not show. It runs every frame while the clip plays, so the text is
    /// rebuilt only when a displayed value (the rounded root motion or the last event) changes.
    /// </summary>
    private void RefreshMetricsText()
    {
        if (_metricsText == null)
        {
            return;
        }

        int rootMotionThousandths = (int)MathF.Round(_lastRootMotionMagnitude * 1000f);
        if (rootMotionThousandths == _shownRootMotionThousandths
            && string.Equals(_lastEventName, _shownEventName, StringComparison.Ordinal))
        {
            return;
        }

        _shownRootMotionThousandths = rootMotionThousandths;
        _shownEventName = _lastEventName;

        string lastEvent = string.IsNullOrWhiteSpace(_lastEventName) ? "<none>" : _lastEventName;
        string metricsText =
            $"Root Motion Δ: {_lastRootMotionMagnitude:F3}  Last Event: {FTTokenizer.EscapeMarkdown(lastEvent)}";
        _metricsText.SetText(metricsText, MGTextInvalidationMode.ReflowLocal);
    }

    private void UpdateModeButton()
    {
        if (_modeButton == null)
        {
            return;
        }

        _modeButton.SetContent(new MGTextBlock(_window, _previewMode == PreviewMode.Blend ? "Mode: Blend" : "Mode: Clip")
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        _modeButton.IsEnabled = _selectedClip != null && (_blendReferenceClip != null || _previewMode == PreviewMode.Blend);
    }

    private void SetStatusMessage(string message)
    {
        _statusMessage = message;
        if (_statusText != null)
        {
            _statusText.Text = FTTokenizer.EscapeMarkdown(message);
        }
    }

    private static bool TryLoadSkinnedMeshAsset(string fullPath, out SkinnedMeshAsset skinnedMeshAsset)
    {
        skinnedMeshAsset = new SkinnedMeshAsset();
        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            if (document["skeleton_asset_id"] == null && document["geometry_asset_id"] == null && document["rigged_model_asset_id"] == null)
            {
                return false;
            }

            skinnedMeshAsset.Load(document);
            return true;
        }
        catch (Exception exception)
        {
            // Each load of a clip reads each model once, so a bad model is named once per opening.
            Logs.WriteWarning($"Animation clip preview: the model '{fullPath}' cannot be read and is skipped. {exception.Message}");
            return false;
        }
    }

    private readonly record struct EventsSnapshot(IReadOnlyList<EditableAnimationEvent> Events, IReadOnlyList<int> SelectedIds);

    // Only the list says whether something changed: a new selection alone is not an entry of the history.
    private sealed class EventsSnapshotComparer : IEqualityComparer<EventsSnapshot>
    {
        public static readonly EventsSnapshotComparer Instance = new();

        public bool Equals(EventsSnapshot x, EventsSnapshot y) => x.Events.SequenceEqual(y.Events);

        public int GetHashCode(EventsSnapshot snapshot) => snapshot.Events.Count;
    }
}
