#nullable enable

using CasaEngine.Core.Serialization;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Editor.Styling;
using CasaEngine.Editor.ViewportHandles.Cutscenes;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using MGUI.Shared.Input.Keyboard;
using MonoGame.Extended;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The cutscene document: every property of every action of the tree is a text field (ADR-0134). A field commits on Enter
/// or when it loses the focus, as a <see cref="SetCutsceneActionPropertyCommand"/> in the history of the document; undo and
/// redo, global or not, rebuild the fields from the asset, which stays the only source of truth.
/// </summary>
internal sealed class CutsceneAssetInspectorPanel : IDisposable
{
    private const string PreviewLimitText = "Gameplay scripts are not updated in the preview.";

    private readonly MGWindow _window;
    private readonly EditorDirtyStateService _dirtyState = EditorDirtyStateService.Current;

    private MGDockPanel? _root;
    private MGTextBlock? _headerText;
    private MGTextBlock? _sourceText;
    private MGTextBlock? _statusText;

    private readonly GraphicsDevice? _graphicsDevice;
    private readonly HostedEditorGameAdapter? _editorRuntime;
    private readonly IWindowInputSource? _windowInputSource;
    private readonly CutscenePreviewSession? _preview;
    private CutsceneClipDurationLookup? _timelineClipDurationsForTests;
    private bool _hasPreviewWorldForTests;
    private readonly List<EditorJointHighlight> _highlightedJoints = [];
    private CasaEngine.Framework.Scene.World.World? _previewWorldForTests;
    private CutscenePreviewBinding _previewBindingForTests = CutscenePreviewBinding.None;
    private WorldViewportPanel? _previewViewport;
    private CutsceneViewportHandles? _previewHandles;
    private double? _previewSecondsForTests;
    private CutsceneScreenFadeOverlay? _screenFadeOverlay;
    private MGComboBox<string>? _worldCombo;
    private MGTextBlock? _previewStatusText;
    private MGTextBlock? _viewModeText;
    private MGTextBlock? _worldCameraText;
    private bool _previewLookThrough;

    // True while a play that frames its world again is launched; a seek and a step keep the camera.
    private bool _framesNextLaunch;
    private float _previewSpeed = CutscenePreviewTransport.NormalSpeed;
    private bool _previewLoop;
    private MGTextBlock? _noPreviewWorldText;
    private MGElement? _previewViewportContent;
    private CutscenePreviewSettings? _previewSettings;
    private readonly List<CutscenePreviewWorldCandidate> _previewWorlds = [];
    private readonly List<string> _previewWorldLabels = [];
    private Guid _automaticPreviewWorldId;
    private Guid _manualPreviewWorldId;
    private PreviewStatusKey _lastPreviewStatusKey;

    private readonly Func<string, DialogueAsset?> _findDialogue;
    private CutsceneClipboard _clipboard = new();
    private CutsceneEditSession? _session;
    private CutsceneReadOnlyDocument? _document;
    private CutsceneActionData? _selectedAction;
    private CutsceneMovementKey? _selectedKey;
    private CutsceneDebugSnapshot? _runtimeSnapshot;
    private string? _loadedRelativePath;
    private Guid _loadedCatalogId;
    private string? _historyContextId;
    private string _message = string.Empty;
    private bool _lastDirty;
    private bool _suppressControlCallbacks;
    private bool _disposed;

    public CutsceneAssetInspectorPanel(MGWindow window)
    {
        _window = window;
        _findDialogue = new CutsceneDialogueFiles().Find;
    }

    /// <summary>Creates a panel with a world preview and its transport controls (ADR-0135).</summary>
    public CutsceneAssetInspectorPanel(
        MGWindow window,
        GraphicsDevice graphicsDevice,
        HostedEditorGameAdapter editorRuntime,
        IWindowInputSource windowInputSource)
        : this(window)
    {
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _preview = new CutscenePreviewSession(editorRuntime) { InterfaceView = () => _previewViewport?.MainView?.UIView };
        _preview.PrerollStarting += ShowPreviewWorldForPreroll;
    }

    /// <summary>The preview session, or null when the panel has no runtime.</summary>
    internal CutscenePreviewSession? Preview => _preview;

    /// <summary>
    /// The clip lengths every projection of this document reads (ADR-0314): those of the preview, whose lookup reads a role
    /// through the binding of the preview world, so that the timeline and the placement compute the same starts. A test may give
    /// its own (<see cref="SetTimelineClipDurationsForTests"/>).
    /// </summary>
    internal CutsceneClipDurationLookup? TimelineClipDurations => _timelineClipDurationsForTests ?? _preview?.ClipDurations;

    /// <summary>Tests: the clip lengths of <see cref="TimelineClipDurations"/> without a preview world; null gives back the preview's.</summary>
    internal void SetTimelineClipDurationsForTests(CutsceneClipDurationLookup? lookup)
    {
        _timelineClipDurationsForTests = lookup;
    }

    /// <summary>The dialogue asset of a name or id, read from its file, or null (ADR-0569).</summary>
    internal DialogueAsset? FindDialogue(string nameOrId) => _findDialogue(nameOrId);

    /// <summary>
    /// What gives the length of the ShowDialogue bars to every projection of this document (ADR-0569): the lines of the dialogue
    /// assets, and the default speed of the preview world, 0 without one.
    /// </summary>
    internal CutsceneDialogueTiming TimelineDialogues
        => new(_findDialogue, PreviewWorld?.DialogueBoxes.DefaultOptions.CharactersPerSecond ?? 0f);

    /// <summary>The world the preview plays in, or null; a test may give its own (<see cref="SetPreviewWorldForTests"/>).</summary>
    internal CasaEngine.Framework.Scene.World.World? PreviewWorld => _hasPreviewWorldForTests ? _previewWorldForTests : _preview?.World;

    /// <summary>The binding of the cutscene in <see cref="PreviewWorld"/> (ADR-0313), or <see cref="CutscenePreviewBinding.None"/>.</summary>
    internal CutscenePreviewBinding PreviewBinding => _hasPreviewWorldForTests ? _previewBindingForTests : _preview?.Binding ?? CutscenePreviewBinding.None;

    /// <summary>
    /// Raised each time the preview world is put again in the view: another world was chosen, or the world was loaded again for a
    /// play, so its entities, and the joints a bone can name (ADR-0381), may have changed.
    /// </summary>
    internal event Action<CutsceneAssetInspectorPanel>? PreviewWorldChanged;

    /// <summary>Tests: the world and the binding of <see cref="PreviewWorld"/> and <see cref="PreviewBinding"/>, without a preview session.</summary>
    internal void SetPreviewWorldForTests(CasaEngine.Framework.Scene.World.World? world, CutscenePreviewBinding binding)
    {
        _hasPreviewWorldForTests = true;
        _previewWorldForTests = world;
        _previewBindingForTests = binding;
        PreviewWorldChanged?.Invoke(this);
        RefreshHighlightedJoints();
    }

    /// <summary>
    /// The joints the selected action cites through its <see cref="CutsceneActionPropertySemantic.Joint"/> properties, in the
    /// preview world (ADR-0381), as given to the preview view to draw highlighted.
    /// </summary>
    internal IReadOnlyList<EditorJointHighlight> HighlightedJoints => _highlightedJoints;

    // Resolved again when the selection, the document or the preview world changes: a joint of a replaced world is never kept.
    private void RefreshHighlightedJoints()
    {
        _highlightedJoints.Clear();
        var action = _selectedAction;
        var world = PreviewWorld;
        if (action != null && world != null)
        {
            var binding = PreviewBinding;
            foreach (var property in CutsceneActionPropertyEditor.GetProperties(action))
            {
                if (property.Semantic == CutsceneActionPropertySemantic.Joint
                    && CutsceneJointChoices.TryFindCited(world, binding, action, property, out var mesh, out int index))
                {
                    _highlightedJoints.Add(new EditorJointHighlight(mesh!, index));
                }
            }
        }

        _previewViewport?.SetHighlightedJoints(_highlightedJoints);
    }

    /// <summary>
    /// Adds the joints <paramref name="property"/> of <paramref name="action"/> can name in the preview world
    /// (<see cref="CutsceneJointChoices"/>, ADR-0381); nothing without a preview world.
    /// </summary>
    internal void CollectJointChoices(CutsceneActionData action, CutsceneActionProperty property, List<PreviewJoint> joints)
        => CutsceneJointChoices.Collect(PreviewWorld, PreviewBinding, action, property, joints);

    /// <summary>The flipbook names <paramref name="property"/> can take in the preview world (ADR-0648).</summary>
    internal void CollectTextureFlipbookChoices(CutsceneActionData action, CutsceneActionProperty property, List<string> names)
        => CutsceneTextureFlipbookChoices.Collect(PreviewWorld, PreviewBinding, action, property, names);

    public CutsceneAsset? LoadedCutsceneAsset => _session?.Asset;

    public string? LoadedRelativePath => _loadedRelativePath;

    /// <summary>True when the history of the document holds a change that has not been saved.</summary>
    public bool IsDirty => TryGetHistoryContext(out var historyContext) && _dirtyState.IsDirty(historyContext);

    public event Action<CutsceneAssetInspectorPanel>? DirtyStateChanged;

    /// <summary>The action the editing operations aim at, or null. It is always an action of the tree of the document.</summary>
    public CutsceneActionData? SelectedAction => _selectedAction;

    /// <summary>Raised when <see cref="SelectedAction"/> changes, including when a change of the document empties it.</summary>
    public event Action<CutsceneAssetInspectorPanel>? SelectionChanged;

    /// <summary>
    /// Raised once after every command, undo, redo, reload and save of the document. When it is raised the selection is
    /// valid again and a running preview has been restarted on the edited asset.
    /// </summary>
    public event Action<CutsceneAssetInspectorPanel>? DocumentChanged;

    /// <summary>The edit session of the document, or null before <see cref="LoadAsset"/>.</summary>
    internal CutsceneEditSession? Session => _session;

    /// <summary>The validation messages and the runtime state of the document as last built, or null before <see cref="LoadAsset"/>.</summary>
    internal CutsceneReadOnlyDocument? ReadOnlyDocument => _document;

    /// <summary>Raised when the runtime state shown by the document changed (the editor world started, stopped or moved to another action).</summary>
    internal event Action<CutsceneAssetInspectorPanel>? RuntimeDisplayChanged;

    /// <summary>
    /// Raised by <see cref="LoadAsset"/> before the session is replaced: a view that holds a value typed and not validated writes it
    /// now, to the session it was typed for, instead of to the next one (ADR-0318, D3).
    /// </summary>
    internal event Action<CutsceneAssetInspectorPanel>? SessionReplacing;

    /// <summary>
    /// The names of the entities of the preview world; empty without a preview. The list is reused by every call:
    /// see <see cref="CutscenePreviewSession.GetEntityNames"/>.
    /// </summary>
    internal IReadOnlyList<string> GetPreviewEntityNames()
        => _preview?.GetEntityNames() ?? (IReadOnlyList<string>)Array.Empty<string>();

    /// <summary>
    /// Selects an action of the tree, or clears the selection with null. False, and no change, when the action is not in the
    /// tree of the document.
    /// </summary>
    public bool SelectAction(CutsceneActionData? action)
    {
        if (action != null)
        {
            var root = _session?.Asset.RootAction;
            if (root == null || !CutsceneActionTree.Contains(root, action))
            {
                return false;
            }
        }

        SetSelection(action);
        return true;
    }

    private void SetSelection(CutsceneActionData? action)
    {
        if (ReferenceEquals(_selectedAction, action))
        {
            return;
        }

        _selectedAction = action;
        if (_selectedKey is { } key && !ReferenceEquals(key.Action, action))
        {
            SetSelectedKey(null);
        }

        RefreshHighlightedJoints();
        SelectionChanged?.Invoke(this);
    }

    /// <summary>
    /// The chosen key of a movement action (ADR-0638), a state of the document read by the Inspector, the timeline and the
    /// preview; null for none. It is always a key of <see cref="SelectedAction"/>.
    /// </summary>
    public CutsceneMovementKey? SelectedKey => _selectedKey;

    /// <summary>Raised when <see cref="SelectedKey"/> changes, including when a change of the document empties it.</summary>
    public event Action<CutsceneAssetInspectorPanel>? SelectedKeyChanged;

    /// <summary>
    /// Chooses a key and its action, or no key with null. False, and no change, when the action is not in the cutscene or has no
    /// such key.
    /// </summary>
    public bool SelectKey(CutsceneMovementKey? key)
    {
        if (key is { } chosen && (!chosen.Exists || !SelectAction(chosen.Action)))
        {
            return false;
        }

        SetSelectedKey(key);
        return true;
    }

    private void SetSelectedKey(CutsceneMovementKey? key)
    {
        if (_selectedKey == key)
        {
            return;
        }

        _selectedKey = key;
        SelectedKeyChanged?.Invoke(this);
    }

    /// <summary>
    /// Moves a key to <paramref name="seconds"/> after the start of its action, as one entry of the history (ADR-0638). A point is
    /// held between its neighbours. Returns a message when the change is refused, and null when it is done or changes nothing.
    /// </summary>
    public string? MoveKey(CutsceneMovementKey key, double seconds)
    {
        if (!key.Exists)
        {
            return "The key is no longer in the cutscene.";
        }

        if (key.Action is FollowPathCutsceneActionData path)
        {
            float time = FollowPathEditing.ClampTime(path.Points, key.Index, (float)Math.Round(seconds, 6));
            if (path.Points[key.Index].Time == time)
            {
                return null;
            }

            var points = FollowPathEditing.TrySetTime(path.Points, key.Index, time, out string error);
            return points == null ? error : SetFollowPathPoints(path, points, "Move a point of FollowPath");
        }

        var animate = (AnimateTransformCutsceneActionData)key.Action;
        var property = GetTrackProperty(key.Kind);
        double target = Math.Max(0d, Math.Round(seconds, 6));
        if (animate.FindTrack(property)!.Keys[key.Index].Time == target)
        {
            return null;
        }

        return EditTracks(animate, $"Move a key of AnimateTransform.{VisualEffectProperties.GetName(property)}",
            tracks => EffectTrackEditing.TrySetKeyTime(tracks, property, key.Index, target, out _, out string error) ? null : error);
    }

    /// <summary>
    /// Removes a point or a key as one entry of the history (ADR-0638). The key that takes its place, or the one before it at the
    /// end, is chosen afterwards: the next delete removes another key, never the action.
    /// </summary>
    public string? RemoveKey(CutsceneMovementKey key)
    {
        if (!key.Exists)
        {
            return "The key is no longer in the cutscene.";
        }

        // No longer chosen before the edit: its index names another key afterwards.
        var chosen = _selectedKey;
        SetSelectedKey(null);

        string? refusal;
        if (key.Action is FollowPathCutsceneActionData path)
        {
            var points = FollowPathEditing.TryRemove(path.Points, key.Index, out string error);
            refusal = points == null ? error : SetFollowPathPoints(path, points, "Remove a point of FollowPath");
        }
        else
        {
            var property = GetTrackProperty(key.Kind);
            refusal = EditTracks((AnimateTransformCutsceneActionData)key.Action, $"Remove a key of AnimateTransform.{VisualEffectProperties.GetName(property)}",
                tracks => EffectTrackEditing.TryRemoveKey(tracks, property, key.Index, out string error) ? null : error);
        }

        if (refusal != null)
        {
            SetSelectedKey(chosen);
        }
        else
        {
            SelectKey(key.Exists ? key : key with { Index = key.Index - 1 });
        }

        return refusal;
    }

    /// <summary>The track a key of an <c>AnimateTransform</c> belongs to.</summary>
    internal static VisualEffectProperty GetTrackProperty(CutsceneMovementKeyKind kind) => kind switch
    {
        CutsceneMovementKeyKind.Position => VisualEffectProperty.Position,
        CutsceneMovementKeyKind.Rotation => VisualEffectProperty.Rotation,
        _ => VisualEffectProperty.Scale,
    };

    /// <summary>
    /// Replaces the points of a <c>FollowPath</c> as one entry of the history of the document (ADR-0638). The list comes from
    /// <see cref="FollowPathEditing"/>. Returns a message when the change is refused, and null when it is done.
    /// </summary>
    public string? SetFollowPathPoints(FollowPathCutsceneActionData action, IReadOnlyList<FollowPathPoint> points, string description)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(points);

        string? refusal = GetEditRefusal(action, out var historyContext) ?? FollowPathEditing.GetEditRefusal(action);
        if (refusal != null)
        {
            return refusal;
        }

        ExecuteCommand(historyContext, new SetFollowPathPointsCommand(_session!, action, points, description));
        return null;
    }

    /// <summary>
    /// Writes one property of an action as one entry of the history of the document. Returns a message when the change is
    /// refused, and null when it is done or when the value is already the one of the action (no entry then).
    /// </summary>
    public string? SetProperty(CutsceneActionData action, CutsceneActionProperty property, object? value)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(property);

        string? refusal = GetEditRefusal(action, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        if (!HasFieldProblem(action, property.Key) && property.AreEqual(property.GetValue(action), value))
        {
            return null;
        }

        ExecuteCommand(historyContext, new SetCutsceneActionPropertyCommand(_session!, action, property, value));
        return null;
    }

    /// <summary>
    /// Writes several properties of an action as a single entry of the history. Properties that already hold their value
    /// are skipped; no entry is made when none changes. Returns a message when the change is refused.
    /// </summary>
    internal string? SetProperties(CutsceneActionData action, string description, IReadOnlyList<CutscenePropertyChange> changes)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(changes);

        string? refusal = GetEditRefusal(action, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        var commands = new List<IEditorCommand>(changes.Count);
        for (int index = 0; index < changes.Count; index++)
        {
            var change = changes[index];
            if (!HasFieldProblem(action, change.Property.Key) && change.Property.AreEqual(change.Property.GetValue(action), change.Value))
            {
                continue;
            }

            commands.Add(new SetCutsceneActionPropertyCommand(_session!, action, change.Property, change.Value));
        }

        if (commands.Count > 0)
        {
            ExecuteCommand(historyContext, new EditorCompositeCommand(description, commands));
        }

        return null;
    }

    /// <summary>
    /// Edits the keyed tracks of an <c>AnimateTransform</c> action as a single entry of the history (ADR-0437).
    /// <paramref name="change"/> edits a copy of the list and returns the reason it refuses, or null; a refusal writes nothing.
    /// Returns a message when the change is refused.
    /// </summary>
    internal string? EditTracks(AnimateTransformCutsceneActionData action, string description, Func<List<VisualEffectPropertyTrack>, string?> change)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(change);

        string? refusal = GetEditRefusal(action, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        var tracks = new List<VisualEffectPropertyTrack>(action.Tracks);
        refusal = change(tracks);
        if (refusal != null)
        {
            return refusal;
        }

        ExecuteCommand(historyContext, new SetCutsceneActionTracksCommand(action, tracks, description));
        return null;
    }

    /// <summary>The roles the cutscene declares, in order; empty before <see cref="LoadAsset"/>.</summary>
    internal IReadOnlyList<string> Roles => _session?.Asset.Roles ?? (IReadOnlyList<string>)Array.Empty<string>();

    /// <summary>
    /// What an action can target: a <c>$role</c> for each declared role, then the entities of the preview world (ADR-0302).
    /// A new list at each call.
    /// </summary>
    internal List<string> GetEntityChoices()
        => _session == null ? new List<string>(GetPreviewEntityNames()) : CutsceneRoleEditing.GetEntityChoices(_session.Asset, GetPreviewEntityNames());

    /// <summary>Declares a role as one entry of the history. Returns the reason when it is refused, otherwise null.</summary>
    internal string? AddRole(string roleName)
    {
        string? refusal = GetEditRefusal(null, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        var command = CutsceneRoleEditing.TryCreateAdd(_session!, roleName, out string error);
        if (command == null)
        {
            return error;
        }

        ExecuteCommand(historyContext, command);
        return null;
    }

    /// <summary>Renames the role at an index, with the <c>$</c> references of the actions, as one entry of the history.</summary>
    internal string? RenameRole(int index, string newName)
    {
        string? refusal = GetEditRefusal(null, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        var command = CutsceneRoleEditing.TryCreateRename(_session!, index, newName, out string error);
        if (command == null)
        {
            return error;
        }

        ExecuteCommand(historyContext, command);
        return null;
    }

    /// <summary>Removes the role at an index, unless an action targets it, as one entry of the history.</summary>
    internal string? RemoveRole(int index)
    {
        string? refusal = GetEditRefusal(null, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        var command = CutsceneRoleEditing.TryCreateRemove(_session!, index, out string error);
        if (command == null)
        {
            return error;
        }

        ExecuteCommand(historyContext, command);
        return null;
    }

    private const string WaitBeforeActionRefusal = "A Wait only holds an end. To delay the next action, select it and use Wrap in > At.";

    /// <summary>Adds an action of a catalogue type where the insertion rule says (ADR-0136), and selects it.</summary>
    public string? AddAction(string type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);

        string? refusal = GetEditRefusal(null, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        if (!CutsceneActionTree.TryGetInsertionTarget(_session!.Asset.RootAction, _selectedAction, out var parent, out int index, out string error))
        {
            return error;
        }

        var action = CutsceneActionCatalog.Create(type);
        if (action is WaitCutsceneActionData && CutsceneWaitPlacement.HasActionFrom(parent, index))
        {
            return WaitBeforeActionRefusal;
        }

        ExecuteCommand(historyContext, new InsertCutsceneActionCommand(_session, parent, index, action));
        SetSelection(action);
        return null;
    }

    /// <summary>The message that refuses <see cref="AddAction"/>, or null when an action can be added. Changes nothing.</summary>
    public string? GetAddRefusal()
    {
        string? refusal = GetEditRefusal(null, out _);
        if (refusal != null)
        {
            return refusal;
        }

        return CutsceneActionTree.TryGetInsertionTarget(_session!.Asset.RootAction, _selectedAction, out _, out _, out string error)
            ? null
            : error;
    }

    /// <summary>
    /// The message that refuses <see cref="AddAction"/> for this type, or null when it is allowed: the refusals of every
    /// type, and a Wait that would come before an action (ADR-0542). Changes nothing.
    /// </summary>
    public string? GetAddRefusal(string type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);

        string? refusal = GetAddRefusal();
        if (refusal != null || !string.Equals(type, CutsceneActionTypes.Wait, StringComparison.Ordinal))
        {
            return refusal;
        }

        CutsceneActionTree.TryGetInsertionTarget(_session!.Asset.RootAction, _selectedAction, out var parent, out int index, out _);
        return CutsceneWaitPlacement.HasActionFrom(parent, index) ? WaitBeforeActionRefusal : null;
    }

    /// <summary>The message that refuses <see cref="DuplicateSelectedAction"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetDuplicateRefusal()
    {
        var selected = _selectedAction;
        if (selected == null)
        {
            return "No action is selected.";
        }

        return GetEditRefusal(selected, out _) ?? InsertCutsceneActionCommand.GetDuplicateRefusal(_session!, selected);
    }

    /// <summary>The message that refuses <see cref="RemoveSelectedAction"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetRemoveRefusal()
    {
        var selected = _selectedAction;
        if (selected == null)
        {
            return "No action is selected.";
        }

        return GetEditRefusal(selected, out _) ?? RemoveCutsceneActionCommand.GetRefusal(_session!, selected);
    }

    /// <summary>Inserts a copy of the selected action just after it and selects the copy.</summary>
    public string? DuplicateSelectedAction()
    {
        var selected = _selectedAction;
        if (selected == null)
        {
            return "No action is selected.";
        }

        string? refusal = GetEditRefusal(selected, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        var command = InsertCutsceneActionCommand.TryCreateDuplicate(_session!, selected, out string error);
        if (command == null)
        {
            return error;
        }

        ExecuteCommand(historyContext, command);
        SetSelection(command.Action);
        return null;
    }

    /// <summary>
    /// Moves several actions in time by the same offset, as one entry of the history (ADR-0314, P8): see
    /// <see cref="CutsceneGroupEdit.TryCreateMove"/>, tried on the tree with the measures of the timeline before it is recorded.
    /// Returns the refusal, which names the action, or null when it is done. The selection does not change.
    /// </summary>
    public string? MoveActionsBy(IReadOnlyList<CutsceneActionData> actions, double offsetSeconds)
    {
        ArgumentNullException.ThrowIfNull(actions);
        if (actions.Count == 0)
        {
            return "No action is selected.";
        }

        var historyContext = EditorHistoryContext.Empty;
        foreach (var action in actions)
        {
            string? refusal = GetEditRefusal(action, out historyContext);
            if (refusal != null)
            {
                return refusal;
            }
        }

        var root = _session!.Asset.RootAction!;
        var command = CutsceneGroupEdit.TryCreateMove(
            _session,
            actions,
            offsetSeconds,
            () => BuildTimelineLayout(root),
            out string error);
        if (command == null)
        {
            return error;
        }

        ExecuteCommand(historyContext, command);
        return null;
    }

    /// <summary>
    /// Removes several actions, as one entry of the history (ADR-0314, P8); an action inside another of them goes with it. Returns the
    /// refusal, or null when it is done.
    /// </summary>
    public string? RemoveActions(IReadOnlyList<CutsceneActionData> actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        if (actions.Count == 0)
        {
            return "No action is selected.";
        }

        var historyContext = EditorHistoryContext.Empty;
        foreach (var action in actions)
        {
            string? refusal = GetEditRefusal(action, out historyContext);
            if (refusal != null)
            {
                return refusal;
            }
        }

        var command = CutsceneGroupEdit.TryCreateRemove(_session!, actions, out string error);
        if (command == null)
        {
            return error;
        }

        ExecuteCommand(historyContext, command);
        return null;
    }

    /// <summary>Removes the selected action and its children; the selection is empty afterwards.</summary>
    public string? RemoveSelectedAction()
    {
        var selected = _selectedAction;
        if (selected == null)
        {
            return "No action is selected.";
        }

        string? refusal = GetEditRefusal(selected, out var historyContext)
                          ?? RemoveCutsceneActionCommand.GetRefusal(_session!, selected);
        if (refusal != null)
        {
            return refusal;
        }

        ExecuteCommand(historyContext, new RemoveCutsceneActionCommand(_session!, selected));
        return null;
    }

    /// <summary>
    /// The clipboard of the actions, shared by every cutscene document of the editor when the editor sets it (P3). A document
    /// that was given none has a clipboard of its own.
    /// </summary>
    internal CutsceneClipboard Clipboard
    {
        get => _clipboard;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _clipboard = value;
        }
    }

    /// <summary>
    /// Moves an action, selected or not, to a container and an index among its children before the move (P1), and selects
    /// it. Returns a message when the move is refused, and null when it is done.
    /// </summary>
    public string? MoveAction(CutsceneActionData action, CutsceneActionData destination, int index)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(destination);

        string? refusal = GetMoveRefusal(action, destination, index);
        if (refusal != null)
        {
            return refusal;
        }

        TryGetHistoryContext(out var historyContext);
        ExecuteCommand(historyContext, new MoveCutsceneActionCommand(_session!, action, destination, index));
        SetSelection(action);
        return null;
    }

    /// <summary>The message that refuses <see cref="MoveAction"/>, or null when the move is allowed. Changes nothing.</summary>
    public string? GetMoveRefusal(CutsceneActionData action, CutsceneActionData destination, int index)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(destination);

        return GetEditRefusal(action, out _) ?? MoveCutsceneActionCommand.GetRefusal(_session!, action, destination, index);
    }

    /// <summary>Swaps the selected action with the one before it, in the same container (P9).</summary>
    public string? MoveSelectedActionUp()
    {
        string? refusal = GetMoveUpRefusal(out var action, out var parent, out int index);
        return refusal ?? MoveAction(action!, parent!, index - 1);
    }

    /// <summary>Swaps the selected action with the one after it, in the same container (P9).</summary>
    public string? MoveSelectedActionDown()
    {
        string? refusal = GetMoveDownRefusal(out var action, out var parent, out int index);
        return refusal ?? MoveAction(action!, parent!, index + 2);
    }

    /// <summary>The message that refuses <see cref="MoveSelectedActionUp"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetMoveUpRefusal() => GetMoveUpRefusal(out _, out _, out _);

    /// <summary>The message that refuses <see cref="MoveSelectedActionDown"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetMoveDownRefusal() => GetMoveDownRefusal(out _, out _, out _);

    private string? GetMoveUpRefusal(out CutsceneActionData? action, out CutsceneActionData? parent, out int index)
    {
        string? refusal = GetSiblingMoveRefusal(out action, out parent, out index);
        if (refusal != null)
        {
            return refusal;
        }

        return index == 0
            ? "The action is already the first of its container."
            : GetMoveRefusal(action!, parent!, index - 1);
    }

    private string? GetMoveDownRefusal(out CutsceneActionData? action, out CutsceneActionData? parent, out int index)
    {
        string? refusal = GetSiblingMoveRefusal(out action, out parent, out index);
        if (refusal != null)
        {
            return refusal;
        }

        return index == CutsceneActionCatalog.GetChildren(parent!).Count - 1
            ? "The action is already the last of its container."
            : GetMoveRefusal(action!, parent!, index + 2);
    }

    // The checks that up and down share: a selected action that has a container.
    private string? GetSiblingMoveRefusal(out CutsceneActionData? action, out CutsceneActionData? parent, out int index)
    {
        action = _selectedAction;
        parent = null;
        index = -1;
        if (action == null)
        {
            return "No action is selected.";
        }

        string? refusal = GetEditRefusal(action, out _);
        if (refusal != null)
        {
            return refusal;
        }

        if (!CutsceneActionTree.TryFindParent(_session!.Asset.RootAction!, action, out var found, out index))
        {
            return "The root action cannot be moved.";
        }

        parent = found;
        return null;
    }

    /// <summary>Wraps the selected action in a new container of a type (P2) and selects the container.</summary>
    public string? WrapSelectedAction(string containerType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerType);

        string? refusal = GetWrapRefusal(containerType);
        if (refusal != null)
        {
            return refusal;
        }

        TryGetHistoryContext(out var historyContext);
        var command = new WrapCutsceneActionCommand(_session!, _selectedAction!, containerType);
        ExecuteCommand(historyContext, command);
        SetSelection(command.Container);
        return null;
    }

    /// <summary>The message that refuses <see cref="WrapSelectedAction"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetWrapRefusal(string containerType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerType);

        var selected = _selectedAction;
        if (selected == null)
        {
            return "No action is selected.";
        }

        return GetEditRefusal(selected, out _) ?? WrapCutsceneActionCommand.GetRefusal(_session!, selected, containerType);
    }

    /// <summary>Replaces the selected container by its actions (P2); selects the first of them, or nothing for an empty container.</summary>
    public string? UngroupSelectedAction()
    {
        string? refusal = GetUngroupRefusal();
        if (refusal != null)
        {
            return refusal;
        }

        var container = _selectedAction!;
        var children = CutsceneActionCatalog.GetChildren(container);
        var first = children.Count > 0 ? children[0] : null;

        TryGetHistoryContext(out var historyContext);
        ExecuteCommand(historyContext, new UngroupCutsceneActionCommand(_session!, container));
        SetSelection(first);
        return null;
    }

    /// <summary>The message that refuses <see cref="UngroupSelectedAction"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetUngroupRefusal()
    {
        var selected = _selectedAction;
        if (selected == null)
        {
            return "No action is selected.";
        }

        return GetEditRefusal(selected, out _) ?? UngroupCutsceneActionCommand.GetRefusal(_session!, selected);
    }

    /// <summary>Keeps a copy of the selected action and its children in the clipboard (P3). The document does not change.</summary>
    public string? CopySelectedAction()
    {
        string? refusal = GetCopyRefusal();
        return refusal ?? _clipboard.TryCopy(_session!, _selectedAction!);
    }

    /// <summary>The message that refuses <see cref="CopySelectedAction"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetCopyRefusal()
    {
        var selected = _selectedAction;
        if (selected == null)
        {
            return "No action is selected.";
        }

        return _session == null ? "No cutscene asset is loaded." : CutsceneClipboard.GetCopyRefusal(_session, selected);
    }

    /// <summary>
    /// Copies the selected action, then removes it (P3): one entry of the history. Nothing is copied or removed when either
    /// part is refused. The selection is empty afterwards.
    /// </summary>
    public string? CutSelectedAction()
    {
        string? refusal = GetCutRefusal();
        if (refusal != null)
        {
            return refusal;
        }

        var selected = _selectedAction!;
        _clipboard.TryCopy(_session!, selected);

        TryGetHistoryContext(out var historyContext);
        ExecuteCommand(historyContext, new EditorCompositeCommand($"Cut {selected.Type}", new RemoveCutsceneActionCommand(_session!, selected)));
        return null;
    }

    /// <summary>The message that refuses <see cref="CutSelectedAction"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetCutRefusal()
    {
        var selected = _selectedAction;
        if (selected == null)
        {
            return "No action is selected.";
        }

        return GetEditRefusal(selected, out _)
               ?? RemoveCutsceneActionCommand.GetRefusal(_session!, selected)
               ?? CutsceneClipboard.GetCopyRefusal(_session!, selected);
    }

    /// <summary>Inserts a new copy of the clipboard where the insertion rule says (ADR-0136), and selects the copy.</summary>
    public string? PasteAction()
    {
        string? refusal = GetPasteRefusal();
        if (refusal != null)
        {
            return refusal;
        }

        CutsceneActionTree.TryGetInsertionTarget(_session!.Asset.RootAction, _selectedAction, out var parent, out int index, out _);
        var copy = _clipboard.CreatePaste()!;

        TryGetHistoryContext(out var historyContext);
        ExecuteCommand(historyContext, new InsertCutsceneActionCommand(_session, parent, index, copy));
        SetSelection(copy);
        return null;
    }

    /// <summary>The message that refuses <see cref="PasteAction"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetPasteRefusal()
    {
        string? refusal = GetEditRefusal(null, out _);
        if (refusal != null)
        {
            return refusal;
        }

        if (!_clipboard.HasContent)
        {
            return "The clipboard is empty.";
        }

        return CutsceneActionTree.TryGetInsertionTarget(_session!.Asset.RootAction, _selectedAction, out _, out _, out string error)
            ? null
            : error;
    }

    /// <summary>
    /// Places an action, selected or not, at a time of the timeline (ADR-0141): the projection of the current tree, with the
    /// measured durations like the timeline panel, gives the current start of the action; the dropped time is converted by
    /// difference into the <c>seconds</c> of an At, which is either written or created around the action, as one entry of the
    /// history. The action is selected afterwards. Returns a message when the placement is refused (see
    /// <see cref="GetPlaceActionRefusal"/>), and null when it is done.
    /// </summary>
    public string? PlaceActionAt(CutsceneActionData action, double timelineSeconds)
    {
        ArgumentNullException.ThrowIfNull(action);

        string? refusal = PreparePlace(action, timelineSeconds, out var historyContext, out var command);
        if (refusal != null)
        {
            return refusal;
        }

        ExecuteCommand(historyContext, command!);
        SetSelection(action);
        return null;
    }

    /// <summary>
    /// Changes the entity an action targets from the timeline (ADR-0314, P6): its <c>entity</c> becomes <paramref name="entity"/> (a
    /// <c>$role</c> or an entity name) and its time is placed at <paramref name="timelineSeconds"/> by the same entry of the history,
    /// when the action can be placed and the time changes. The action is selected afterwards. Returns the refusal (see
    /// <see cref="CutsceneRetarget.TryCreate"/>), or null when it is done.
    /// </summary>
    public string? RetargetActionAt(CutsceneActionData action, string entity, double timelineSeconds)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(entity);

        string? refusal = GetEditRefusal(action, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        if (!double.IsFinite(timelineSeconds))
        {
            return "The time must be a number of seconds.";
        }

        // The time converts like a placement; an action that no drag places keeps its time.
        double? seconds = null;
        var root = _session!.Asset.RootAction!;
        var rule = CutscenePlacement.Resolve(root, action);
        if (rule.CanDrag)
        {
            var layout = BuildTimelineLayout(root);
            var item = FindPrimaryItem(layout, action);
            // A drop at the same instant (within half a frame) changes the row only: no wrap in an At(0), no placement.
            if (item != null && Math.Abs(timelineSeconds - item.StartSeconds) >= 0.5 / CutscenePlacement.FramesPerSecond)
            {
                double currentSeconds = rule.Kind == CutscenePlacementKind.ChangeAt ? rule.At!.Seconds : 0;
                seconds = CutscenePlacement.ConvertDrop(currentSeconds, item.StartSeconds, timelineSeconds);
            }
        }

        var command = CutsceneRetarget.TryCreate(_session, action, entity, seconds, out string error);
        if (command == null)
        {
            return error;
        }

        ExecuteCommand(historyContext, command);
        SetSelection(action);
        return null;
    }

    /// <summary>
    /// The message that refuses <see cref="PlaceActionAt"/>, or null when it is allowed. Refused: an action that has no
    /// main bar in the timeline (a container) or that no drag moves, a time that is not a number, and the other refusals of
    /// <see cref="CutscenePlacement.GetPlaceRefusal"/>. Changes nothing.
    /// </summary>
    public string? GetPlaceActionRefusal(CutsceneActionData action, double timelineSeconds)
    {
        ArgumentNullException.ThrowIfNull(action);
        return PreparePlace(action, timelineSeconds, out _, out _);
    }

    /// <summary>
    /// Resizes an action from the timeline (ADR-0280): writes its declared duration in seconds, aligned on 1/60 s and at least
    /// 1/60 s (ADR-0392), as one entry of the history; the action is selected afterwards. Returns a
    /// message when the resize is refused (no asset, a play session of the editor, an action that is not in the cutscene, an
    /// action without a declared duration, a duration that is not a number or that is already the one of the action, see
    /// <see cref="CutsceneActionDuration.GetResizeRefusal"/>), and null when it is done.
    /// </summary>
    public string? ResizeActionTo(CutsceneActionData action, double durationSeconds)
    {
        ArgumentNullException.ThrowIfNull(action);

        string? refusal = GetEditRefusal(action, out var historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        // ADR-0314 (P7): the bar of a PlayClip takes its duration from the clip; resizing it writes its speed, from the length the
        // timeline reads (the preview world, through the binding for a role).
        string error;
        var command = action is PlayClipCutsceneActionData playClip
            ? CutsceneActionDuration.TryCreateClipResize(_session!, playClip, durationSeconds, FindClipSeconds(playClip), out error)
            : CutsceneActionDuration.TryCreateResize(_session!, action, ConvertBarResize(action, durationSeconds), out error);
        if (command == null)
        {
            return error;
        }

        ExecuteCommand(historyContext, command);
        SetSelection(action);
        return null;
    }

    // The bar of a Wait with a random part has the length drawn for the preview, not its declared duration (ADR-0544).
    private double ConvertBarResize(CutsceneActionData action, double barSeconds)
    {
        if (action is not WaitCutsceneActionData { RandomExtraSeconds: > 0f })
        {
            return barSeconds;
        }

        var item = FindPrimaryItem(BuildTimelineLayout(_session!.Asset.RootAction!), action);
        return item == null ? barSeconds : CutsceneActionDuration.ConvertResize(action, item.DurationSeconds, barSeconds);
    }

    // The length of the clip of a PlayClip, as the timeline reads it, or null when it is not known.
    private double? FindClipSeconds(PlayClipCutsceneActionData playClip)
    {
        var lookup = TimelineClipDurations;
        if (lookup == null || string.IsNullOrEmpty(playClip.EntityName) || string.IsNullOrEmpty(playClip.Clip))
        {
            return null;
        }

        return lookup(playClip.EntityName, playClip.Clip);
    }

    private string? PreparePlace(CutsceneActionData action, double timelineSeconds, out EditorHistoryContext historyContext, out IEditorCommand? command)
    {
        command = null;
        string? refusal = GetEditRefusal(action, out historyContext);
        if (refusal != null)
        {
            return refusal;
        }

        if (!double.IsFinite(timelineSeconds))
        {
            return "The time must be a number of seconds.";
        }

        var root = _session!.Asset.RootAction!;
        var layout = BuildTimelineLayout(root);
        var item = FindPrimaryItem(layout, action);
        if (item == null)
        {
            return "This action has no bar in the timeline: it cannot be placed in time.";
        }

        var rule = CutscenePlacement.Resolve(root, action);
        double currentSeconds = rule.Kind == CutscenePlacementKind.ChangeAt ? rule.At!.Seconds : 0;
        double seconds = CutscenePlacement.ConvertDrop(currentSeconds, item.StartSeconds, timelineSeconds);

        command = CutscenePlacement.TryCreatePlace(_session, action, seconds, out string error);
        return command == null ? error : null;
    }

    /// <summary>The times of the actions as the timeline shows them, for the edits that convert a time of the timeline.</summary>
    internal CutsceneTimelineLayout BuildTimelineLayout(CutsceneActionData? root)
        => CutsceneTimelineProjection.Build(root, _preview?.Timings.Durations, TimelineClipDurations, _preview?.SpritePositions, null, null, _preview?.RandomSeed ?? 0, TimelineDialogues);

    private static CutsceneTimelineItem? FindPrimaryItem(CutsceneTimelineLayout layout, CutsceneActionData action)
    {
        var items = layout.Items;
        for (int index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (item.IsPrimary && ReferenceEquals(item.Action, action))
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>
    /// Adds an action of a catalogue type at a time of the timeline (ADR-0141), and selects it. The target is the selected
    /// Parallel, otherwise the nearest Parallel that holds the selection; the action goes in a new At at the end of it, whose
    /// <c>seconds</c> is the time minus the start of the Parallel in the timeline, aligned on 1/60 s and not below 0. One
    /// entry of the history. Returns a message when the addition is refused (see <see cref="GetAddActionAtRefusal(string, double)"/>),
    /// and null when it is done.
    /// </summary>
    /// <param name="entity">
    /// The entity of the row the action is added on (ADR-0314, P9): a role reference or an entity name, written in the <c>entity</c> of
    /// the new action, in the same entry, when its type has that field. Null or empty, or a type without it: the action keeps its
    /// default entity.
    /// </param>
    public string? AddActionAt(string type, double timelineSeconds, string? entity = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);

        string? refusal = PrepareAddAt(type, timelineSeconds, out var historyContext, out var command, out var created);
        if (refusal == null && !string.IsNullOrWhiteSpace(entity) && CutsceneRetarget.FindEntityProperty(created!) is { } entityProperty)
        {
            command = new EditorCompositeCommand(
                command!.Description,
                [command, new SetCutsceneActionPropertyCommand(_session!, created!, entityProperty, entity)]);
        }

        if (refusal != null)
        {
            return refusal;
        }

        ExecuteCommand(historyContext, command!);
        SetSelection(created);
        return null;
    }

    /// <summary>The message that refuses <see cref="AddActionAt"/>, or null when it is allowed. Changes nothing.</summary>
    public string? GetAddActionAtRefusal(string type, double timelineSeconds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        return PrepareAddAt(type, timelineSeconds, out _, out _, out _);
    }

    /// <summary>
    /// The message that refuses adding an action at a time whatever its type, or null when a type could be added: the edit
    /// refusals, a time that is not a number, and a selection with no Parallel to receive the action. Changes nothing.
    /// </summary>
    public string? GetAddActionAtRefusal(double timelineSeconds)
    {
        string? refusal = GetEditRefusal(null, out _);
        return refusal ?? GetAddAtTarget(timelineSeconds, out _, out _);
    }

    private string? PrepareAddAt(string type, double timelineSeconds, out EditorHistoryContext historyContext, out IEditorCommand? command, out CutsceneActionData? created)
    {
        command = null;
        created = null;
        ParallelCutsceneActionData? target = null;
        double seconds = 0;
        string? refusal = GetEditRefusal(null, out historyContext) ?? GetAddAtTarget(timelineSeconds, out target, out seconds);
        if (refusal != null)
        {
            return refusal;
        }

        command = CutscenePlacement.TryCreateAdd(_session!, target!, type, seconds, out created, out string error);
        return command == null ? error : null;
    }

    // The Parallel that receives an action added at a time, and the seconds of the At: the time minus the start of the Parallel.
    private string? GetAddAtTarget(double timelineSeconds, out ParallelCutsceneActionData? target, out double seconds)
    {
        target = null;
        seconds = 0;
        if (!double.IsFinite(timelineSeconds))
        {
            return "The time must be a number of seconds.";
        }

        var root = _session!.Asset.RootAction;
        target = root == null ? null : CutscenePlacement.FindTargetParallel(root, _selectedAction);
        if (target == null)
        {
            return "Select a Parallel, or an action inside one, to add an action at a time.";
        }

        var layout = BuildTimelineLayout(root);
        if (!layout.TryGetContainerStart(target, out double start))
        {
            return "The Parallel is not shown in the timeline.";
        }

        seconds = CutscenePlacement.ConvertDrop(0, start, timelineSeconds);
        return null;
    }

    /// <summary>The message that refuses an edit of <paramref name="action"/> (null: no action to check), or null.</summary>
    private string? GetEditRefusal(CutsceneActionData? action, out EditorHistoryContext historyContext)
    {
        historyContext = EditorHistoryContext.Empty;
        if (_session == null)
        {
            return "No cutscene asset is loaded.";
        }

        if (!TryGetHistoryContext(out historyContext))
        {
            return "This cutscene has no history context: the change is refused.";
        }

        if (EditorHistoryService.Current.IsSuspended)
        {
            return "Cutscene edits are disabled during a play session.";
        }

        if (action == null)
        {
            return null;
        }

        var root = _session.Asset.RootAction;
        return root != null && CutsceneActionTree.Contains(root, action) ? null : "The action is not in the cutscene.";
    }

    private void ExecuteCommand(EditorHistoryContext historyContext, IEditorCommand command)
    {
        _message = command.Description;
        EditorHistoryService.Current.Execute(historyContext, command);
    }

    /// <summary>Keeps the selection inside the tree, restarts a running preview, then tells the listeners.</summary>
    private void RaiseDocumentChanged()
    {
        if (_selectedAction != null)
        {
            var root = _session?.Asset.RootAction;
            if (root == null || !CutsceneActionTree.Contains(root, _selectedAction))
            {
                SetSelection(null);
            }
        }

        if (_selectedKey is { Exists: false })
        {
            SetSelectedKey(null);
        }

        _preview?.ClearTimings();
        RestartPreviewAfterChange();
        RefreshHighlightedJoints();

        DocumentChanged?.Invoke(this);
    }

    /// <summary>
    /// A change of the document replays the preview (ADR-0138): a running play restarts from the beginning, a paused play or
    /// a seek in progress goes to the same time again and stays paused, and nothing is replayed when no play is running.
    /// </summary>
    private void RestartPreviewAfterChange()
    {
        if (_preview == null || _session == null)
        {
            return;
        }

        switch (_preview.Status)
        {
            case CutscenePreviewStatus.Playing:
                PlayPreview();
                break;
            case CutscenePreviewStatus.Seeking:
                SeekPreview(_preview.SeekTargetSeconds);
                break;
            case CutscenePreviewStatus.Paused:
                SeekPreview(_preview.ElapsedSeconds);
                break;
        }
    }

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _headerText = new MGTextBlock(_window, "[b]Cutscene Inspector[/b]")
        {
            Margin = new Thickness(8, 6, 8, 4),
            WrapText = true,
        };

        _sourceText = new MGTextBlock(_window, "No cutscene asset loaded.")
        {
            Margin = new Thickness(8, 0, 8, 4),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            WrapText = true,
        };

        _statusText = new MGTextBlock(_window, "Open a .cutscene asset from the Content Browser.")
        {
            Margin = new Thickness(8, 0, 8, 8),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            WrapText = true,
        };

        RefreshHeader();
        if (_preview != null)
        {
            _root = CreateDocumentWithPreview();
            return _root;
        }

        // Without a preview the document is its header, its path and its status line: the properties are in the Inspector panel.
        _root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _root.TryAddChild(_headerText, Dock.Top);
        _root.TryAddChild(_sourceText, Dock.Top);
        _root.TryAddChild(_statusText, Dock.Top);
        return _root;
    }

    /// <summary>
    /// Sets the history context the edits of this panel belong to (the id of its dock panel) and listens to its history, so that
    /// a global undo or redo rebuilds the fields. Call it before <see cref="LoadAsset"/>; <see cref="Dispose"/> stops listening.
    /// </summary>
    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);

        // The dirty state service listens to the same event and was created before this panel: it is updated first.
        EditorHistoryService.Current.HistoryChanged -= OnHistoryChanged;
        _historyContextId = historyContextId;
        EditorHistoryService.Current.HistoryChanged += OnHistoryChanged;
    }

    /// <summary>
    /// Starts editing a session (see <see cref="TryLoadAsset"/>). Whatever was edited before is replaced; the history of the
    /// context starts again and the document is clean, unless the session was upgraded from an older version of the format
    /// (<see cref="CutsceneEditSession.UpgradeNotice"/>): it is then modified until it is saved, and the status line shows the notice.
    /// </summary>
    public void LoadAsset(CutsceneEditSession session, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        if (_session != null)
        {
            SessionReplacing?.Invoke(this);
        }

        _session = session;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        _message = string.Empty;
        _document = CutsceneReadOnlyDocumentBuilder.Build(session.Asset, _runtimeSnapshot, _findDialogue);

        if (TryGetHistoryContext(out var historyContext))
        {
            // The entries of the previous document would undo into a document nobody shows.
            EditorHistoryService.Current.Clear(historyContext);
            _dirtyState.MarkSaved(historyContext);
            if (session.UpgradeNotice != null)
            {
                // Opened from an older version (ADR-0392): modified until the author saves it in the current version.
                _dirtyState.MarkUnsaved(historyContext);
            }
        }

        RefreshHeader();
        NotifyDirtyStateIfChanged();
        InitializePreviewWorlds();
        SetSelection(null);
        RaiseDocumentChanged();
    }

    /// <summary>
    /// Updates the runtime state shown by the Inspector panel. Listeners are told only when that state shows something other
    /// than an idle cutscene, so that an idle world does not rebuild the details every frame.
    /// </summary>
    public void RefreshRuntimeSnapshot(CutsceneDebugSnapshot? runtimeSnapshot)
    {
        _runtimeSnapshot = runtimeSnapshot;
        if (_session == null)
        {
            return;
        }

        var previous = _document;
        _document = CutsceneReadOnlyDocumentBuilder.Build(_session.Asset, runtimeSnapshot, _findDialogue);
        if (previous != null && HasSameIdleRuntimeDisplay(previous, _document))
        {
            return;
        }

        RuntimeDisplayChanged?.Invoke(this);
    }

    /// <summary>
    /// Writes the asset to its file and marks the history context saved. False, with a message, when the save is refused by
    /// <see cref="CutsceneSaveGuard"/> or the file cannot be written.
    /// </summary>
    public bool TrySaveLoadedAsset(out string? errorMessage)
    {
        errorMessage = null;
        if (_session == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No cutscene asset is loaded.";
            return false;
        }

        if (!IsDirty)
        {
            SetMessage($"Already saved {_loadedRelativePath}");
            return true;
        }

        if (CutsceneSaveGuard.TryGetBlockingReason(_session, out string reason))
        {
            errorMessage = $"Cannot save {_loadedRelativePath}: {reason}";
            SetMessage(errorMessage);
            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            SetMessage(errorMessage);
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _session.Asset, EditorAssetSaveSource.CutsceneEditorPanel);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = $"Failed to save {_loadedRelativePath}: {exception.Message}";
            SetMessage(errorMessage);
            return false;
        }

        if (TryGetHistoryContext(out var historyContext))
        {
            _dirtyState.MarkSaved(historyContext);
        }

        _session.MarkUpgradeSaved();
        _message = $"Saved {_loadedRelativePath}";
        RefreshHeader();
        NotifyDirtyStateIfChanged();
        RaiseDocumentChanged();
        return true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        EditorHistoryService.Current.HistoryChanged -= OnHistoryChanged;
        _previewViewport?.Dispose();
        _previewHandles?.Dispose();
        _screenFadeOverlay?.Dispose();
        _screenFadeOverlay = null;
        _preview?.Dispose();
    }

    /// <summary>Advances the preview. Called every frame by the editor.</summary>
    public void Update(GameTime gameTime)
    {
        if (_disposed || _preview == null)
        {
            return;
        }

        bool wasPlaying = _preview.Status == CutscenePreviewStatus.Playing;
        _preview.Tick(gameTime);

        // A seek or a frame step that reaches the end stays there; a play of no length is not started again on every frame.
        if (_previewLoop && wasPlaying && _preview.State == CutsceneRuntimeState.Completed && _preview.ElapsedSeconds > 0d)
        {
            PlayPreview(keepCamera: true);
        }

        RefreshPreviewStatus();
    }

    /// <summary>The status word and play time of the preview, for the automation diagnostics; empty without a preview.</summary>
    public string TransportText => _preview == null
        ? string.Empty
        : string.Create(
            CultureInfo.InvariantCulture,
            $"{GetStatusWord(_preview.Status)}   {_preview.ElapsedSeconds:0.00} s  ·  {_preview.ElapsedFrames} frames");

    private static string GetStatusWord(CutscenePreviewStatus status)
    {
        return status switch
        {
            CutscenePreviewStatus.Seeking => "Seeking",
            CutscenePreviewStatus.Paused => "Paused",
            CutscenePreviewStatus.Playing => "Playing",
            CutscenePreviewStatus.Ended => "Ended",
            _ => "Stopped",
        };
    }

    /// <summary>The play and pause button pauses while the play advances or seeks, and plays or resumes otherwise.</summary>
    private static string GetPlayPauseLabel(CutscenePreviewStatus status)
    {
        return status is CutscenePreviewStatus.Playing or CutscenePreviewStatus.Seeking ? "Pause" : "Play";
    }

    /// <summary>Routes the input of the frame to the preview: its camera, and the handles of the chosen path (ADR-0638).</summary>
    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard, bool editorShellBlocksPointer)
    {
        _previewViewport?.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksPointer);
    }

    /// <summary>The preview gives the keyboard and the pointer back when a click lands outside it.</summary>
    public void ReleaseInputIfOutside(Point position)
    {
        _previewViewport?.ReleaseInputIfOutside(position);
    }

    public void DrawViewport(GameTime gameTime)
    {
        _previewViewport?.DrawViewport(gameTime);
    }

    private MGDockPanel CreateDocumentWithPreview()
    {
        _previewViewport = new WorldViewportPanel(_window, _graphicsDevice!, _editorRuntime!, _windowInputSource!)
        {
            EnablePreviewSelection = false,
            EnablePreviewGizmo = false,
            ShowEditorOverlays = false,
            ShowsGameView = true,
            UseFront2dCamera = true,
            PlayPauseKey = () => TogglePreviewPlayback(),
        };
        _previewHandles = new CutsceneViewportHandles(this, EditorHistoryService.Current) { PickGround = TryPickPreviewGround, PickEntity = PickPreviewEntity };
        _previewViewport.PreviewHandles = _previewHandles;

        if (_preview != null)
        {
            // The veil of a fade is drawn over the image of the preview, from the screen effect of the play (ADR-0142).
            _screenFadeOverlay = new CutsceneScreenFadeOverlay(_preview.ScreenEffects, _editorRuntime?.Content);
            _previewViewport.SetPostUiOverlay(_screenFadeOverlay);
        }

        var documentRoot = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        documentRoot.TryAddChild(CreatePreviewWorldRow(), Dock.Top);

        var viewRow = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 6,
            Margin = new Thickness(8, 0, 8, 4),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        // ADR-0313: the preview of a cutscene whose world binds its roles opens in 3D; the button switches, per cutscene.
        var viewModeButton = CreateViewButton(View2dLabel, TogglePreviewViewMode);
        viewModeButton.MinWidth = 40;
        _viewModeText = viewModeButton.Content as MGTextBlock;
        viewRow.TryAddChild(viewModeButton);

        // ADR-0313 D1: the preview can be seen through the camera of its world, as the game would show it.
        var worldCameraButton = CreateViewButton(WorldCameraOffLabel, TogglePreviewWorldCamera);
        _worldCameraText = worldCameraButton.Content as MGTextBlock;
        viewRow.TryAddChild(worldCameraButton);
        var addPointsButton = CreateViewButton(AddPointsOffLabel, () => _previewHandles.SetAdding(!_previewHandles.IsAdding));
        var addPointsText = addPointsButton.Content as MGTextBlock;
        _previewHandles.AddingChanged += () =>
        {
            if (addPointsText != null)
            {
                addPointsText.Text = _previewHandles.IsAdding ? AddPointsOnLabel : AddPointsOffLabel;
            }
        };
        viewRow.TryAddChild(addPointsButton);
        viewRow.TryAddChild(CreateViewButton("Add key at playhead", () => _previewHandles.AddKeyAtPlayhead()));
        documentRoot.TryAddChild(viewRow, Dock.Top);
        documentRoot.TryAddChild(_statusText!, Dock.Top);

        _previewStatusText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(8, 0, 8, 4),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            WrapText = true,
        };
        documentRoot.TryAddChild(_previewStatusText, Dock.Top);

        _noPreviewWorldText = new MGTextBlock(_window, "No preview world is loaded: choose a world above to see the cutscene play.")
        {
            Margin = new Thickness(8, 8, 8, 8),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            WrapText = true,
            Visibility = Visibility.Collapsed,
        };
        documentRoot.TryAddChild(_noPreviewWorldText, Dock.Top);

        // The last child of the dock panel fills what is left: the viewport gets the whole area under the status lines.
        _previewViewportContent = _previewViewport.CreateContent();
        documentRoot.TryAddChild(_previewViewportContent, Dock.Left);

        ApplyPreviewWorldToViewport();
        _lastPreviewStatusKey = default;
        RefreshPreviewStatus();
        return documentRoot;
    }

    private MGElement CreatePreviewWorldRow()
    {
        var row = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 6,
            Margin = new Thickness(8, 6, 8, 4),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        row.TryAddChild(new MGTextBlock(_window, "Preview world")
        {
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = EditorThemePalette.SectionLabelOpacity,
        });

        var combo = new MGComboBox<string>(_window)
        {
            MinWidth = 180,
        };
        combo.DropdownItemTemplate = item =>
        {
            var button = combo.CreateDefaultDropdownButton();
            button.SetContent(FTTokenizer.EscapeMarkdown(item));
            return button;
        };
        combo.SelectedItemTemplate = item => new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(item))
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _worldCombo = combo;
        FillWorldCombo();
        combo.SelectedItemChanged += (_, args) => OnWorldComboChanged(args.NewValue);
        row.TryAddChild(combo);

        return row;
    }

    /// <summary>
    /// Simulates the press of an armed input of the play (ADR-0142): the play ends and the status line says which cutscene
    /// the game would play. False, and no change, when the document has no preview or no asset, when no play runs or is
    /// paused, or when <paramref name="inputName"/> is not armed.
    /// </summary>
    public bool SimulatePreviewInput(string inputName)
    {
        if (_preview == null || _session == null)
        {
            return false;
        }

        bool done = _preview.SimulateInput(inputName);
        RefreshPreviewStatus();
        return done;
    }

    /// <summary>
    /// Sends a signal to the play of the preview (ADR-0344). False, and nothing sent, when the document has no preview or no
    /// asset, when no play runs or a seek is in progress.
    /// </summary>
    public bool SendPreviewSignal(string name)
    {
        if (_preview == null || _session == null)
        {
            return false;
        }

        bool done = _preview.SendSignal(name);
        RefreshPreviewStatus();
        return done;
    }

    internal const string SoundOffToolTip = "The sound of the preview is off: click to turn it on";
    internal const string SoundOnToolTip = "The sound of the preview is on: click to turn it off";

    /// <summary>True while the preview lends its sound to the editor.</summary>
    public bool IsPreviewSoundOn => _preview?.IsSoundOn ?? false;

    /// <summary>
    /// Turns the sound of the preview on or off (ADR-0142). Turning it off stops the voices and the music that the preview
    /// started and gives the editor mixer back. False, and no change, when the document has no preview or no asset.
    /// </summary>
    public bool SetPreviewSound(bool on)
    {
        if (_disposed || _preview == null || _session == null)
        {
            return false;
        }

        _preview.SetSound(on);
        return true;
    }

    /// <summary>
    /// The playback speed of the document (ADR-0280): x1 when the document is opened, not remembered. It is kept by the
    /// document, so it can be set with no preview, and it is given to the preview session when there is one.
    /// </summary>
    public float PreviewSpeed => _previewSpeed;

    /// <summary>
    /// Sets the playback speed: one of <see cref="CutscenePreviewTransport.SupportedSpeeds"/>. False, and no change, for any
    /// other value or once the panel is disposed. The sound of the preview is lent to the editor only at x1.
    /// </summary>
    public bool SetPreviewSpeed(float speed)
    {
        if (_disposed || !IsSupportedSpeed(speed))
        {
            return false;
        }

        _previewSpeed = speed;
        _preview?.TrySetSpeed(speed);
        RefreshPreviewStatus();
        return true;
    }

    private static bool IsSupportedSpeed(float speed)
    {
        var speeds = CutscenePreviewTransport.SupportedSpeeds;
        for (int index = 0; index < speeds.Count; index++)
        {
            if (speeds[index] == speed)
            {
                return true;
            }
        }

        return false;
    }

    private MGButton CreateViewButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            Padding = new Thickness(10, 2, 10, 2),
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private void FillWorldCombo()
    {
        if (_worldCombo == null)
        {
            return;
        }

        _suppressControlCallbacks = true;
        _worldCombo.SetItemsSource(_previewWorldLabels.ToArray());
        if (_previewWorldLabels.Count > 0)
        {
            int selected = _previewWorlds.FindIndex(world => world.WorldId == _manualPreviewWorldId);
            _worldCombo.SelectedItem = _previewWorldLabels[selected + 1];
        }

        _suppressControlCallbacks = false;
    }

    /// <summary>Lists the worlds of the project and loads the one chosen by default (or remembered) for this cutscene.</summary>
    private void InitializePreviewWorlds()
    {
        if (_preview == null || _session == null)
        {
            return;
        }

        _previewWorlds.Clear();
        _previewWorldLabels.Clear();
        string projectDirectory = EngineEnvironment.ProjectPath;
        _previewSettings = CutscenePreviewSettings.Load(projectDirectory);

        var candidates = new List<CutscenePreviewWorldCandidate>();
        foreach (AssetInfo info in AssetCatalog.AssetInfos)
        {
            if (!string.Equals(info.AssetType, "world", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            candidates.Add(new CutscenePreviewWorldCandidate(
                info.Id,
                info.FileName,
                ReadStartupCutsceneId(projectDirectory, info.FileName),
                ReadBoundCutsceneIds(projectDirectory, info.FileName)));
        }

        Guid cutsceneId = _session.Asset.AssetId;
        // ADR-0314: the world resolves the binding of this cutscene as soon as it is loaded, for the timeline.
        _preview.BoundCutsceneId = cutsceneId;
        var choice = CutscenePreviewWorldResolver.Resolve(
            candidates,
            cutsceneId,
            _previewSettings.GetWorldId(cutsceneId));
        _automaticPreviewWorldId = choice.AutomaticWorldId;
        _manualPreviewWorldId = choice.RememberedWorldId;
        string automaticWorld = _automaticPreviewWorldId == Guid.Empty
            ? "neutral world"
            : choice.Worlds.First(world => world.WorldId == _automaticPreviewWorldId).FileName;
        _previewWorldLabels.Add($"Automatic ({automaticWorld})");
        foreach (CutscenePreviewWorldCandidate world in choice.Worlds)
        {
            _previewWorlds.Add(world);
            _previewWorldLabels.Add(world.FileName);
        }

        ApplyPreviewWorldSelection();
        FillWorldCombo();
        ApplyPreviewWorldToViewport();
        _lastPreviewStatusKey = default;
        RefreshPreviewStatus();
    }

    private static Guid ReadStartupCutsceneId(string projectDirectory, string worldFileName)
    {
        try
        {
            using var reader = new StreamReader(Path.Combine(projectDirectory, worldFileName));
            return CutscenePreviewWorldResolver.ReadStartupCutsceneAssetId(reader);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            return Guid.Empty;
        }
    }

    /// <summary>The cutscenes a demo world binds (ADR-0313); empty for another world or a file that cannot be read.</summary>
    private static IReadOnlyList<Guid> ReadBoundCutsceneIds(string projectDirectory, string worldFileName)
    {
        try
        {
            using var reader = new StreamReader(Path.Combine(projectDirectory, worldFileName));
            return CutscenePreviewWorldResolver.ReadBoundCutsceneAssetIds(reader);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            return Array.Empty<Guid>();
        }
    }

    private void OnWorldComboChanged(string? label)
    {
        if (_suppressControlCallbacks || _preview == null || _session == null || label == null)
        {
            return;
        }

        int index = _previewWorldLabels.IndexOf(label);
        if (index < 0)
        {
            return;
        }

        _manualPreviewWorldId = index == 0 ? Guid.Empty : _previewWorlds[index - 1].WorldId;
        ApplyPreviewWorldSelection();
        if (_previewSettings != null)
        {
            _previewSettings.SetWorldId(_session.Asset.AssetId, _manualPreviewWorldId);
            try
            {
                _previewSettings.Save(EngineEnvironment.ProjectPath);
            }
            catch (Exception exception)
            {
                Logs.WriteException(exception);
            }
        }

        ApplyPreviewWorldToViewport();
        RefreshPreviewStatus();
    }

    private void ApplyPreviewWorldSelection()
    {
        Guid worldId = _manualPreviewWorldId == Guid.Empty ? _automaticPreviewWorldId : _manualPreviewWorldId;
        if (worldId == Guid.Empty)
        {
            _preview!.SetNeutralWorld();
        }
        else
        {
            _preview!.SetWorld(worldId);
        }
    }

    /// <summary>Starts the preview play as the Play button does. False when the panel has no preview or no asset.</summary>
    public bool TryStartPreviewPlay()
    {
        if (_preview == null || _session == null)
        {
            return false;
        }

        PlayPreview();
        return true;
    }

    /// <summary>True when the document has a preview and an asset to play, as the transport buttons need.</summary>
    public bool HasPreview => _preview != null && _session != null;

    /// <summary>What the status word in the playback bar shows; <see cref="CutscenePreviewStatus.Stopped"/> without a preview.</summary>
    public CutscenePreviewStatus PreviewStatus => _preview?.Status ?? CutscenePreviewStatus.Stopped;

    /// <summary>True while a play runs or is paused in the preview; false without a preview or once the play is over.</summary>
    public bool IsPreviewPlayActive => _preview?.IsPlaying ?? false;

    /// <summary>How many inputs the play has armed: the buttons of the input row. 0 without a preview.</summary>
    public int PreviewArmedInputCount => _preview?.ArmedInputNames.Count ?? 0;

    /// <summary>Steps of any kind the preview made since its last launch. 0 without a preview.</summary>
    public int PreviewStepCount => _preview == null ? 0 : _preview.NormalPlayStepCount + _preview.OtherStepCount;

    /// <summary>Frame steps requested by <see cref="StepPreviewFrames"/> that the preview has not done yet.</summary>
    public int PreviewPendingFrameSteps => _preview?.PendingFrameSteps ?? 0;

    /// <summary>
    /// Lines describing the preview for the automation diagnostics: state, status text, skipped actions, and the
    /// name and position of every entity of the preview world.
    /// </summary>
    public List<string> GetAutomationStateSnapshot()
    {
        var lines = new List<string>();
        if (_preview == null)
        {
            lines.Add("Preview: <none>");
            return lines;
        }

        lines.Add($"Preview state: {_preview.State}, failure='{_preview.FailureReason}', error='{_preview.Error}', endedByWorldChange={_preview.EndedByWorldChange}");
        lines.Add($"Preview world mode: {(_preview.IsNeutralWorld ? "neutral" : _preview.World == null ? "none" : "catalogued")}");
        lines.Add($"Preview status line: {_previewStatusText?.Text}");
        lines.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"Preview transport: status={_preview.Status}, mode={_preview.TransportMode}, playing={_preview.IsPlaying}, seek target={_preview.SeekTargetSeconds:0.000} s, pending frame steps={_preview.PendingFrameSteps}"));
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"Preview speed: x{_previewSpeed}"));
        lines.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"Preview time: {_preview.ElapsedSeconds:0.000} s, {_preview.ElapsedFrames} frames; play/pause button label='{GetPlayPauseLabel(_preview.Status)}'"));
        lines.Add($"Preview play launches: {_preview.LaunchCount}");
        var fade = _preview.ScreenEffects;
        lines.Add($"Preview screen fade: active={fade.Active}, rgba({fade.R},{fade.G},{fade.B},{fade.A}), blend={fade.Blend}, fading={fade.IsFading}");
        var armedNames = _preview.ArmedInputNames;
        lines.Add($"Preview armed input: [{string.Join(", ", armedNames)}] -> '{_preview.ArmedNextCutscene}'");
        lines.Add($"Preview simulated input: '{_preview.SimulatedInput}' -> '{_preview.SimulatedNextCutscene}', endedByInput={_preview.EndedByInput}");
        lines.Add($"Preview sound: button='{(_preview.IsSoundOn ? "speaker" : "muted speaker")}', on={_preview.IsSoundOn}, editor audio service present={_preview.HasEditorAudio}, master bus muted={_preview.IsEditorMasterMuted}, editor audio service lent since the launch={_preview.EditorAudioLent}");
        lines.Add($"Preview steps since the launch: normal play={_preview.NormalPlayStepCount}, other={_preview.OtherStepCount}, last step normal play={_preview.LastStepWasNormalPlay}");
        for (int index = 0; index < _preview.Requests.Count; index++)
        {
            var request = _preview.Requests[index];
            lines.Add($"Preview skipped action: {request.Type} -> {request.Target}");
        }

        var world = _preview.World;
        lines.Add($"Preview world: {world?.Name ?? "<none>"}");
        if (world != null)
        {
            AppendEntityPositions(lines, world.Entities);
        }

        return lines;
    }

    private static void AppendEntityPositions(List<string> lines, IEnumerable<Entity> entities)
    {
        foreach (var entity in entities)
        {
            var position = entity.RootComponent?.Position;
            var line = position.HasValue
                ? string.Create(CultureInfo.InvariantCulture, $"Preview entity '{entity.Name}': x={position.Value.X:0.###} y={position.Value.Y:0.###} z={position.Value.Z:0.###}")
                : $"Preview entity '{entity.Name}': <no root component>";
            lines.Add(line + DescribeLiveComponents(entity));
            AppendEntityPositions(lines, entity.Children);
        }
    }

    // The live state of the preview world, read through public members only: the time of the current animation of
    // each animated sprite and the number of living particles of each particle system. The sprites and the particle
    // systems sit in the scene component tree under the root component, not in the entity's own component list, so the
    // tree is walked. Entities that have neither keep the exact line they had before.
    private static string DescribeLiveComponents(Entity entity)
    {
        return DescribeLiveComponent(entity.RootComponent);
    }

    private static string DescribeLiveComponent(SceneComponent component)
    {
        if (component == null)
        {
            return string.Empty;
        }

        var text = string.Empty;
        if (component is AnimatedSpriteComponent animatedSprite)
        {
            text = string.Create(CultureInfo.InvariantCulture, $" animation '{animatedSprite.Name}' time={animatedSprite.CurrentAnimationTimeSeconds:0.###} s");
        }
        else if (component is ParticleSystemComponent particles)
        {
            text = string.Create(CultureInfo.InvariantCulture, $" particles '{particles.Name}' alive={particles.RuntimeInstance?.AliveCount ?? 0}");
        }

        foreach (var child in component.Children)
        {
            text += DescribeLiveComponent(child);
        }

        return text;
    }

    private void PlayPreview(bool keepCamera = false) => PlayPreview(keepCamera, nextSeed: false);

    // The Restart button draws the random branches and delays again (ADR-0544); every other play keeps them.
    internal void RestartPreview() => PlayPreview(keepCamera: false, nextSeed: true);

    private void PlayPreview(bool keepCamera, bool nextSeed)
    {
        if (_preview == null || _session == null)
        {
            return;
        }

        _framesNextLaunch = !keepCamera;
        try
        {
            if (nextSeed)
            {
                _preview.Restart(_session.Asset);
            }
            else
            {
                _preview.Play(_session.Asset);
            }
        }
        finally
        {
            _framesNextLaunch = false;
        }

        ApplyPreviewWorldToViewport(keepCamera);
        RefreshPreviewStatus();
    }

    /// <summary>
    /// Moves the preview to a play time, in seconds, and leaves it paused there; a negative time counts as 0. The upper
    /// bound, the duration of the timeline, is applied by the caller. The camera is kept when the world is rebuilt.
    /// False, and no change, when the document has no preview or no asset, or when the preview world cannot be rebuilt.
    /// </summary>
    public bool SeekPreview(double seconds)
    {
        if (_preview == null || _session == null)
        {
            return false;
        }

        bool done = _preview.Seek(_session.Asset, Math.Max(0d, seconds));
        ApplyPreviewWorldToViewport(keepCamera: true);
        RefreshPreviewStatus();
        return done;
    }

    /// <summary>
    /// What the Play / Pause button does: pauses a play that advances or seeks, resumes a paused play, and plays from the
    /// beginning when no play runs (never played, ended or stopped). False when the document has no preview or no asset.
    /// </summary>
    public bool TogglePreviewPlayback()
    {
        if (_preview == null || _session == null)
        {
            return false;
        }

        switch (_preview.Status)
        {
            case CutscenePreviewStatus.Playing:
            case CutscenePreviewStatus.Seeking:
                _preview.Pause();
                break;
            case CutscenePreviewStatus.Paused:
                if (_preview.Resume())
                {
                    ApplyPreviewWorldToViewport(keepCamera: true);
                }

                break;
            default:
                PlayPreview();
                break;
        }

        RefreshPreviewStatus();
        return true;
    }

    /// <summary>
    /// Advances the paused preview by <paramref name="count"/> frames of 1/60 s; a running preview is paused first. False
    /// when the document has no preview or no asset, when <paramref name="count"/> is not positive, or when no play runs
    /// (nothing is done then).
    /// </summary>
    public bool StepPreviewFrames(int count)
    {
        if (_preview == null || _session == null || count <= 0 || !_preview.IsPlaying)
        {
            return false;
        }

        if (_preview.StepFrames(count))
        {
            ApplyPreviewWorldToViewport(keepCamera: true);
        }

        return true;
    }

    /// <summary>
    /// Moves the preview one frame back: to the current play time minus 1/60 s, not below 0, even after the play ended.
    /// False when the document has no preview or no asset.
    /// </summary>
    public bool StepPreviewBack()
    {
        if (_preview == null || _session == null)
        {
            return false;
        }

        long frame = (long)Math.Round(_preview.ElapsedSeconds / CutscenePreviewTransport.StepSeconds);
        return SeekPreview(Math.Max(0L, frame - 1) * (double)CutscenePreviewTransport.StepSeconds);
    }

    /// <summary>
    /// Moves the preview one frame forward: a running or paused play steps, otherwise the preview goes to the current play
    /// time plus 1/60 s. False when the document has no preview or no asset.
    /// </summary>
    public bool StepPreviewForward()
    {
        if (_preview == null || _session == null)
        {
            return false;
        }

        // Nothing is after the end: seeking there would replay the whole cutscene to show the same image.
        if (_preview.Status == CutscenePreviewStatus.Ended)
        {
            return true;
        }

        return _preview.IsPlaying
            ? StepPreviewFrames(1)
            : SeekPreview(_preview.ElapsedSeconds + CutscenePreviewTransport.StepSeconds);
    }

    /// <summary>Stops a seek in progress: the preview stays paused at the time it reached.</summary>
    public void CancelPreviewSeek()
    {
        if (_preview?.Status == CutscenePreviewStatus.Seeking)
        {
            _preview.Pause();
            RefreshPreviewStatus();
        }
    }

    /// <summary>Whether a play that reaches its end starts again: off when the document is opened, not saved (ADR-0550).</summary>
    public bool PreviewLoop => _previewLoop;

    public void SetPreviewLoop(bool loop) => _previewLoop = loop;

    /// <summary>
    /// Puts the preview back to its state before any play, with the play time at 0; the camera is kept. False when the
    /// document has no preview or no asset, or when the preview world cannot be rebuilt.
    /// </summary>
    public bool StopPreview()
    {
        if (_preview == null || _session == null)
        {
            return false;
        }

        bool done = _preview.Rewind();
        ApplyPreviewWorldToViewport(keepCamera: true);
        RefreshPreviewStatus();
        return done;
    }

    /// <summary>
    /// Shows the preview world in the viewport and frames its entities, or keeps the camera as it is when
    /// <paramref name="keepCamera"/> is true and the viewport already showed a preview world.
    /// </summary>
    private const string View2dLabel = "View: 2D";
    private const string View3dLabel = "View: 3D";

    /// <summary>
    /// The view of the preview (ADR-0313): the one remembered for the cutscene, otherwise 3D when the world binds the cutscene
    /// and 2D for any other world.
    /// </summary>
    private bool IsPreview3d(CasaEngine.Framework.Scene.World.World? world)
    {
        if (_session == null)
        {
            return false;
        }

        Guid cutsceneId = _session.Asset.AssetId;
        bool? remembered = _previewSettings?.GetView3d(cutsceneId);
        if (remembered.HasValue)
        {
            return remembered.Value;
        }

        return world != null && CutscenePreviewBindings.Resolve(world.Entities, cutsceneId).IsBound;
    }

    private void RefreshViewModeText()
    {
        if (_viewModeText != null && _previewViewport != null)
        {
            _viewModeText.Text = _previewViewport.UseFront2dCamera ? View2dLabel : View3dLabel;
        }
    }

    /// <summary>Switches the preview between 2D and 3D, remembers the choice for the cutscene and frames the world again.</summary>
    private void TogglePreviewViewMode()
    {
        if (_previewViewport == null || _session == null)
        {
            return;
        }

        bool to3d = _previewViewport.UseFront2dCamera;
        if (_previewSettings != null)
        {
            _previewSettings.SetView3d(_session.Asset.AssetId, to3d);
            try
            {
                _previewSettings.Save(EngineEnvironment.ProjectPath);
            }
            catch (Exception exception)
            {
                Logs.WriteException(exception);
            }
        }

        ApplyPreviewWorldToViewport();
    }

    private const string WorldCameraOffLabel = "World camera: off";
    private const string AddPointsOffLabel = "Add points: off";
    private const string AddPointsOnLabel = "Add points: on";

    /// <summary>The time of the playhead of the preview, 0 without a preview.</summary>
    internal double PreviewSeconds => _previewSecondsForTests ?? _preview?.ElapsedSeconds ?? 0d;

    /// <summary>Tests: the time of <see cref="PreviewSeconds"/>, without a preview session.</summary>
    internal void SetPreviewSecondsForTests(double seconds) => _previewSecondsForTests = seconds;

    private readonly CutsceneStartPoses _startPosesWithoutPreview = new();

    /// <summary>The start poses of the movement actions, which the preview measures (ADR-0638).</summary>
    internal CutsceneStartPoses StartPoses => _preview?.StartPoses ?? _startPosesWithoutPreview;

    internal bool IsPreviewSeeking => _preview?.TransportMode == CutscenePreviewTransportMode.Seeking;

    /// <summary>The frame of the position offsets of an action at the displayed time; null while its start pose is unknown.</summary>
    internal AnimateTransformFrame? GetAnimateFrame(AnimateTransformCutsceneActionData action)
    {
        if (!StartPoses.TryGet(action, out CutsceneStartPose pose))
        {
            return null;
        }

        Matrix parent = PreviewWorld is { } world ? CutsceneStartPoses.GetParentWorld(world, pose.EntityName) : Matrix.Identity;
        return new AnimateTransformFrame(parent, pose, action.Axes);
    }

    /// <summary>Brings the preview just after the start of an action, so that its pose is measured. Returns why it cannot.</summary>
    internal string? GoToActionStart(CutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);

        // One step further: the action starts in the step that reaches its time.
        return SeekPreview(GetActionStartSeconds(action) + CutscenePreviewTransport.StepSeconds)
            ? null
            : "The preview cannot go there: choose a preview world.";
    }

    /// <summary>
    /// Moves a whole path so that it starts where the entity is when the action starts, as one entry of the history. Returns
    /// why it is refused, or null.
    /// </summary>
    internal string? StartAtEntity(FollowPathCutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (!StartPoses.TryGet(action, out CutsceneStartPose pose))
        {
            return "The preview has not played the start of this action: use Go to action start first.";
        }

        var points = FollowPathEditing.TryStartAt(action.Points, pose.WorldPosition, out string error);
        return points == null ? error : SetFollowPathPoints(action, points, "Start FollowPath at the entity");
    }

    /// <summary>The vertical axis of the world of the preview, by the rule of the cutscene actions (ADR-0303).</summary>
    internal Vector3 PreviewUp => PreviewWorld?.PhysicsWorld?.SpacePolicy?.Up ?? Vector3.Up;

    /// <summary>
    /// Gives the points between the first and the last one the times of a regular speed, as one entry of the history. Returns
    /// why it is refused, or null.
    /// </summary>
    internal string? DistributeTimes(FollowPathCutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);

        // The curve turns about the vertical axis of the world: without the world of the cutscene, the times would be those of
        // another curve than the one the game plays.
        bool neutral = !_hasPreviewWorldForTests && _preview?.IsNeutralWorld == true;
        if (action.Shape == FollowPathShape.Smooth && (PreviewWorld == null || neutral))
        {
            return "Choose the preview world of the cutscene first: the curve of a smooth path depends on its vertical axis.";
        }

        var points = FollowPathEditing.TryDistributeTimes(action.Points, action.Shape, PreviewUp, out string error);
        if (points == null)
        {
            return error;
        }

        return FollowPathEditing.AreSame(action.Points, points)
            ? null
            : SetFollowPathPoints(action, points, "Distribute the times of FollowPath");
    }

    /// <summary>The time of the timeline at which an action first starts, 0 when it has no bar.</summary>
    internal double GetActionStartSeconds(CutsceneActionData action)
        => FindPrimaryItem(BuildTimelineLayout(_session?.Asset.RootAction), action)?.StartSeconds ?? 0d;

    internal bool IsPreviewPlaying => _preview?.Status == CutscenePreviewStatus.Playing;

    /// <summary>
    /// Chooses the action that moves the entity clicked in the preview, at the time of the playhead (ADR-0638).
    /// <paramref name="entityNames"/> are those of the entity and of its parents, from the entity up. Nothing while it plays.
    /// </summary>
    internal void ChooseMovementOf(IReadOnlyList<string> entityNames)
    {
        ArgumentNullException.ThrowIfNull(entityNames);

        if (IsPreviewPlaying || _session?.Asset.RootAction is not { } root || entityNames.Count == 0)
        {
            return;
        }

        CutsceneTimelineLayout layout = BuildTimelineLayout(root);
        for (int index = 0; index < entityNames.Count; index++)
        {
            string name = entityNames[index];
            var action = CutsceneMovementSearch.Find(layout, PreviewSeconds,
                reference => string.Equals(_preview?.Binding.ResolveEntityName(reference) ?? reference, name, StringComparison.Ordinal));
            if (action != null)
            {
                // The reason why the chosen action draws nothing stays when it is chosen again.
                if (!ReferenceEquals(action, SelectedAction) || _message.StartsWith(NoMovementMessage, StringComparison.Ordinal))
                {
                    ShowMessage(string.Empty);
                }

                SelectAction(action);
                return;
            }
        }

        ShowMessage($"{NoMovementMessage}'{entityNames[0]}'.");
    }

    private const string NoMovementMessage = "No action moves ";

    /// <summary>The last message shown on the status line.</summary>
    internal string Message => _message;

    /// <summary>Shows a message of the preview on the status line.</summary>
    internal void ShowMessage(string message)
    {
        _message = message;
        RefreshHeader();
    }

    private IReadOnlyList<string> PickPreviewEntity(in Ray ray)
    {
        var names = new List<string>();
        if (PreviewWorld is not { } world)
        {
            return names;
        }

        var entities = new List<Entity>();
        ViewportEntityPicker.Pick(world, in ray, false, entities);
        for (Entity? entity = entities.Count > 0 ? entities[0] : null; entity != null; entity = entity.Parent)
        {
            if (!string.IsNullOrEmpty(entity.Name))
            {
                names.Add(entity.Name);
            }
        }

        return names;
    }

    private bool TryPickPreviewGround(in Ray ray, float depth, string entityName, out Vector3 point)
    {
        point = default;
        if (_previewViewport == null || PreviewWorld is not { } world)
        {
            return false;
        }

        string name = PreviewBinding.ResolveEntityName(entityName);
        Entity? standing = null;
        for (int index = 0; index < world.Entities.Count && standing == null; index++)
        {
            if (string.Equals(world.Entities[index].Name, name, StringComparison.Ordinal))
            {
                standing = world.Entities[index];
            }
        }

        return _previewViewport.TryPickGround(in ray, depth, standing, out point);
    }

    /// <summary>Switches the preview between the editor camera and the camera of its world (ADR-0313 D1).</summary>
    private void TogglePreviewWorldCamera()
    {
        _previewLookThrough = !_previewLookThrough;
        ApplyPreviewWorldCamera(_preview?.World);
    }

    /// <summary>
    /// Gives the viewport the camera of the preview world while the button is on: the first camera of the entities of the
    /// world, as the game takes it in play mode. Called whenever the preview world is handed to the viewport, since a rebuilt
    /// world has new cameras.
    /// </summary>
    private void ApplyPreviewWorldCamera(CasaEngine.Framework.Scene.World.World? world)
    {
        if (_previewViewport == null)
        {
            return;
        }

        CameraComponent? camera = null;
        if (_previewLookThrough && world != null)
        {
            for (int index = 0; index < world.Entities.Count && camera == null; index++)
            {
                camera = world.Entities[index].GetComponent<CameraComponent>();
            }
        }

        _previewViewport.SetLookThroughCamera(camera);
        if (_worldCameraText != null)
        {
            _worldCameraText.Text = !_previewLookThrough
                ? WorldCameraOffLabel
                : camera == null
                    ? "World camera: none"
                    : $"World camera: {camera.Owner?.Name}";
        }
    }

    // The steps made before the edited cutscene starts take their images through this view (ADR-0568): it gets the new world, with the
    // camera ApplyPreviewWorldToViewport gives it again after the launch. A view that shows no preview world yet waits for the latter.
    private void ShowPreviewWorldForPreroll()
    {
        if (_previewViewport is not { HasWorldOverride: true } || _preview?.World is not { } world)
        {
            return;
        }

        if (_framesNextLaunch)
        {
            _previewViewport.UseFront2dCamera = !IsPreview3d(world);
            _previewViewport.SetWorldOverride(world);
        }
        else
        {
            _previewViewport.SetWorldOverrideKeepingCamera(world);
        }

        ApplyPreviewWorldCamera(world);
    }

    private void ApplyPreviewWorldToViewport(bool keepCamera = false)
    {
        PreviewWorldChanged?.Invoke(this);
        RefreshHighlightedJoints();
        if (_previewViewport == null || _preview == null)
        {
            return;
        }

        var world = _preview.World;
        if (!keepCamera)
        {
            // The camera is set again when the world is put in the viewport: the view is chosen first.
            _previewViewport.UseFront2dCamera = !IsPreview3d(world);
            RefreshViewModeText();
        }

        keepCamera &= _previewViewport.HasWorldOverride;
        if (keepCamera)
        {
            _previewViewport.SetWorldOverrideKeepingCamera(world);
        }
        else
        {
            _previewViewport.SetWorldOverride(world);
        }

        ApplyPreviewWorldCamera(world);

        // Without a preview world the viewport would show the world of the editor, which is not what the play runs in.
        if (_previewViewportContent != null)
        {
            _previewViewportContent.Visibility = world == null ? Visibility.Collapsed : Visibility.Visible;
        }

        if (_noPreviewWorldText != null)
        {
            _noPreviewWorldText.Visibility = world == null ? Visibility.Visible : Visibility.Collapsed;
        }

        if (world == null || keepCamera)
        {
            return;
        }

        bool hasBounds = false;
        BoundingBox bounds = default;

        // ADR-0313: the entities bound to the roles of the cutscene are framed; without a binding, every entity.
        var binding = _session == null ? CutscenePreviewBinding.None : CutscenePreviewBindings.Resolve(world.Entities, _session.Asset.AssetId);
        foreach (var bound in binding.Roles.Values)
        {
            if (bound.RootComponent == null)
            {
                continue;
            }

            BoundingBox entityBounds = bound.GetBoundingBox();
            bounds = hasBounds ? BoundingBox.CreateMerged(bounds, entityBounds) : entityBounds;
            hasBounds = true;
        }

        if (!hasBounds)
        {
            for (int index = 0; index < world.Entities.Count; index++)
            {
                var entity = world.Entities[index];
                if (entity.RootComponent == null)
                {
                    continue;
                }

                BoundingBox entityBounds = entity.GetBoundingBox();
                bounds = hasBounds ? BoundingBox.CreateMerged(bounds, entityBounds) : entityBounds;
                hasBounds = true;
            }
        }

        if (hasBounds)
        {
            _previewViewport.FocusBounds(bounds);
        }
    }

    /// <summary>
    /// Set by the timeline while a play is in a lap it does not show: the status line says that the play goes on although the
    /// playhead stays (ADR-0544).
    /// </summary>
    internal bool IsPlayPastDrawnLap { get; set; }

    private readonly record struct PreviewStatusKey(
        CutsceneRuntimeState State,
        CutscenePreviewStatus Transport,
        bool EndedByWorldChange,
        bool EndedByInput,
        string SimulatedInput,
        string SimulatedNextCutscene,
        int RequestCount,
        string Error,
        string FailureReason,
        bool FadeActive,
        bool Fading,
        uint FadeColor,
        float FadeCoverage,
        bool FadeMasked,
        ScreenWipeEdge FadeWipeEdge,
        int WorldCount,
        bool SoundSilentAtSpeed,
        string BindingNote,
        string CompanionNote,
        bool PastDrawnLap);

    /// <summary>
    /// The resting overlay of the preview for the status line: its colour, then, when it does not cover the whole view, how it is
    /// cut (through a mask or wiped from an edge) and its coverage. An overlay that a mask or a wipe has fully drawn back covers
    /// nothing, and the line says so rather than only giving an opaque colour.
    /// </summary>
    internal static string DescribeOverlay(ScreenEffectService fade)
    {
        string colour = $" Screen overlay rgba({fade.R},{fade.G},{fade.B},{fade.A})";
        if (fade.Coverage >= 1f)
        {
            return fade.Mask != null ? colour + " through a mask, coverage 1." : colour + ".";
        }

        string cut = fade.Mask != null ? " through a mask" : $" wiped from {fade.WipeEdge}";
        string coverage = fade.Coverage.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        return fade.Coverage <= 0f
            ? $"{colour}{cut}, coverage 0: nothing is covered."
            : $"{colour}{cut}, coverage {coverage}.";
    }

    /// <summary>Rebuilds the status text only when what it shows changes, never every frame.</summary>
    private void RefreshPreviewStatus()
    {
        if (_previewStatusText == null || _preview == null)
        {
            return;
        }

        var fade = _preview.ScreenEffects;
        var key = new PreviewStatusKey(
            _preview.State,
            _preview.Status,
            _preview.EndedByWorldChange,
            _preview.EndedByInput,
            _preview.SimulatedInput,
            _preview.SimulatedNextCutscene,
            _preview.Requests.Count,
            _preview.Error,
            _preview.FailureReason,
            fade.Active,
            fade.IsFading,
            fade.IsFading ? 0u : ((uint)fade.R << 24) | ((uint)fade.G << 16) | ((uint)fade.B << 8) | fade.A,
            fade.IsFading ? 0f : fade.Coverage,
            !fade.IsFading && fade.Mask != null,
            fade.IsFading ? default : fade.WipeEdge,
            _previewWorlds.Count,
            _preview.IsSoundOn && _previewSpeed != CutscenePreviewTransport.NormalSpeed,
            _preview.BindingNote,
            _preview.CompanionNote,
            IsPlayPastDrawnLap);
        if (key.Equals(_lastPreviewStatusKey))
        {
            return;
        }

        _lastPreviewStatusKey = key;
        var text = new System.Text.StringBuilder();
        if (_previewWorlds.Count == 0)
        {
            text.Append("The project has no world to preview the cutscene in.");
        }
        else
        {
            // The playback bar says whether a play runs, is paused or seeks; only how a play ended is written here.
            if (key.Transport is not (CutscenePreviewStatus.Playing or CutscenePreviewStatus.Paused or CutscenePreviewStatus.Seeking)
                && _preview.State is not (CutsceneRuntimeState.Idle or CutsceneRuntimeState.Playing or CutsceneRuntimeState.Stopped))
            {
                text.Append("Preview: ").Append(_preview.State).Append('.');
            }
            if (_preview.FailureReason.Length > 0)
            {
                text.Append(" Failed: ").Append(_preview.FailureReason).Append('.');
            }
        }

        // ADR-0313: which entity of the world binds the roles and parameters, and that the first is used among several.
        if (_preview.BindingNote.Length > 0)
        {
            text.Append(' ').Append(_preview.BindingNote);
        }

        // ADR-0383: the companion cutscenes the binding lists, with their state; nothing without one.
        if (_preview.CompanionNote.Length > 0)
        {
            text.Append(' ').Append(_preview.CompanionNote);
        }

        if (_preview.Error.Length > 0)
        {
            text.Append(' ').Append(_preview.Error);
        }

        for (int index = 0; index < _preview.Requests.Count; index++)
        {
            var request = _preview.Requests[index];
            text.Append(index == 0 ? " Skipped: " : ", ").Append(request.Type);
            if (request.Target.Length > 0)
            {
                text.Append(" -> ").Append(request.Target);
            }
        }

        if (_preview.Requests.Count > 0)
        {
            text.Append('.');
        }

        if (_preview.EndedByWorldChange)
        {
            text.Append(" Would change the world: the play ends here.");
        }

        if (_preview.EndedByInput)
        {
            text.Append(" Input \"").Append(_preview.SimulatedInput).Append("\": the game would play ")
                .Append(_preview.SimulatedNextCutscene.Length > 0 ? _preview.SimulatedNextCutscene : "no cutscene")
                .Append(". The play ends here.");
        }

        if (fade.Active)
        {
            text.Append(fade.IsFading ? " Screen fade in progress." : DescribeOverlay(fade));
        }

        if (key.PastDrawnLap)
        {
            text.Append(" The loop goes on with other draws: the timeline shows its first lap.");
        }

        if (key.SoundSilentAtSpeed)
        {
            text.Append(" The sound is given only at x1.");
        }

        text.Append(' ').Append(PreviewLimitText);
        _previewStatusText.Text = FTTokenizer.EscapeMarkdown(text.ToString().TrimStart());
    }


    public static bool TryLoadAsset(string fullPath, out CutsceneEditSession? session)
    {
        session = null;

        if (!File.Exists(fullPath)
            || !string.Equals(Path.GetExtension(fullPath), Constants.FileNameExtensions.Cutscene, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            var loadedSession = CutsceneEditSession.Load(document);
            var cutsceneAsset = loadedSession.Asset;
            cutsceneAsset.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(cutsceneAsset.FileName)
                            ?? AssetCatalog.GetByFileName(cutsceneAsset.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                cutsceneAsset.Name = assetInfo.Name;
                cutsceneAsset.AssetId = assetInfo.Id;
                cutsceneAsset.FileName = assetInfo.FileName;
            }
            else
            {
                cutsceneAsset.AssetId = cutsceneAsset.Id;
            }

            session = loadedSession;
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            return false;
        }
    }

    internal bool TryGetHistoryContext(out EditorHistoryContext historyContext)
    {
        if (string.IsNullOrWhiteSpace(_historyContextId))
        {
            historyContext = EditorHistoryContext.Empty;
            return false;
        }

        historyContext = new EditorHistoryContext(EditorHistoryContextKind.Cutscene, _historyContextId);
        return true;
    }

    private void OnHistoryChanged(object? sender, EditorHistoryChangedEventArgs e)
    {
        if (_disposed || _session == null || !TryGetHistoryContext(out var historyContext) || !e.Context.Equals(historyContext))
        {
            return;
        }

        switch (e.ChangeKind)
        {
            case EditorHistoryStackChangeKind.Undone:
                _message = "Undid the last change.";
                break;
            case EditorHistoryStackChangeKind.Redone:
                _message = "Redid the last change.";
                break;
        }

        _document = CutsceneReadOnlyDocumentBuilder.Build(_session.Asset, _runtimeSnapshot, _findDialogue);
        RefreshHeader();
        NotifyDirtyStateIfChanged();
        RaiseDocumentChanged();
    }

    private void NotifyDirtyStateIfChanged()
    {
        bool isDirty = IsDirty;
        if (isDirty == _lastDirty)
        {
            return;
        }

        _lastDirty = isDirty;
        DirtyStateChanged?.Invoke(this);
    }

    private static bool HasSameIdleRuntimeDisplay(CutsceneReadOnlyDocument left, CutsceneReadOnlyDocument right)
    {
        return left.RuntimeState == right.RuntimeState
               && left.ActiveCoroutines.Count == 0
               && right.ActiveCoroutines.Count == 0
               && string.Equals(left.ActiveActionType, right.ActiveActionType, StringComparison.Ordinal)
               && string.Equals(left.ActiveActionEntityName, right.ActiveActionEntityName, StringComparison.Ordinal)
               && left.ActiveActionDestination == right.ActiveActionDestination
               && string.Equals(left.ActiveActionState, right.ActiveActionState, StringComparison.Ordinal)
               && string.Equals(left.ActiveActionStopReason, right.ActiveActionStopReason, StringComparison.Ordinal);
    }

    private void RefreshHeader()
    {
        if (_headerText == null || _sourceText == null || _statusText == null)
        {
            return;
        }

        if (_document == null || _session == null)
        {
            _headerText.Text = "[b]Cutscene Inspector[/b]";
            _sourceText.Text = "No cutscene asset loaded.";
            _statusText.Text = "Open a .cutscene asset from the Content Browser.";
            return;
        }

        _headerText.Text = EditorMarkup.Bold(_document.AssetName);
        _sourceText.Text = string.IsNullOrWhiteSpace(_loadedRelativePath)
            ? "No source path."
            : FTTokenizer.EscapeMarkdown(_loadedRelativePath);
        UpdateStatusText();
    }

    /// <summary>The validation messages and the load losses that the status line counts.</summary>
    internal int IssueCount => (_document?.ValidationMessages.Count ?? 0) + (_session?.LoadLosses.Count(loss => loss.IsInForce) ?? 0);

    private void UpdateStatusText()
    {
        if (_statusText == null || _document == null)
        {
            return;
        }

        int issueCount = IssueCount;
        string validity = issueCount == 0
            ? "Validation OK."
            : $"{issueCount.ToString(CultureInfo.InvariantCulture)} validation issue(s).";
        string text = $"{validity} {(IsDirty ? "Modified." : "Not modified.")}";
        if (_session?.UpgradeNotice is { } upgradeNotice)
        {
            text = $"{text} {upgradeNotice}";
        }

        // ADR-0542. This runs when the document is loaded, changed or given a message, never each frame.
        var waits = _session?.Asset.RootAction is { } root ? CutsceneWaitPlacement.CountBeforeAction(root) : 0;
        if (waits > 0)
        {
            var delaying = waits == 1 ? "wait delays" : "waits delay";
            text = $"{text} {waits.ToString(CultureInfo.InvariantCulture)} {delaying} an action: use Wrap in > At on that action instead.";
        }

        _statusText.Text = _message.Length == 0 ? text : $"{text}  |  {FTTokenizer.EscapeMarkdown(_message)}";
    }

    private void SetMessage(string message)
    {
        _message = message;
        UpdateStatusText();
    }

    private bool HasFieldProblem(CutsceneActionData action, string key)
    {
        var formatErrors = CutsceneActionPropertyEditor.GetFormatErrors(action);
        if (formatErrors != null && formatErrors.ContainsKey(key))
        {
            return true;
        }

        var losses = _session?.LoadLosses;
        if (losses != null)
        {
            for (int index = 0; index < losses.Count; index++)
            {
                if (losses[index].IsInForce && ReferenceEquals(losses[index].Action, action) && string.Equals(losses[index].Key, key, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }
}

/// <summary>One property and the value to write in it, for <see cref="CutsceneAssetInspectorPanel.SetProperties"/>.</summary>
internal readonly record struct CutscenePropertyChange(CutsceneActionProperty Property, object? Value);
