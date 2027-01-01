#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CasaEngine.Editor.Controls.Cutscenes;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MonoGame.Extended;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The Inspector view of a cutscene document (ADR-0136, ADR-0315): the properties of the selected action in one
/// <see cref="MGInspector"/>, one property per field of the action by its kind (a choice, a number, a flag, an enumeration, a colour, a
/// vector, a text), each with the reason of its last refusal under it. Without a selection it shows the cutscene: its
/// file, its roles, its validation and the state of the editor play mode. It never edits the asset itself: every write goes through
/// <see cref="CutsceneAssetInspectorPanel.SetProperty"/> or <see cref="CutsceneAssetInspectorPanel.SetProperties"/>.
/// </summary>
/// <remarks>
/// The tree is built when the selection changes and refilled in place when the document changes, so that a field being
/// edited keeps the focus; nothing is rebuilt per frame. The text typed in a field and not yet validated is written before
/// the tree is replaced, for the action it was built for. The title, the path and the notes stay above the control; the roles, the
/// validation and the messages are rows of the host in their category.
/// </remarks>
internal sealed class CutsceneDetailsPanel
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "cutscene";

    private const int ClearSlotWidth = 28;

    private const string NoneLabel = "(none)";
    private const string RgbKey = "r,g,b";

    private static readonly MethodInfo CreateEnumPropertyMethod =
        typeof(CutsceneDetailsPanel).GetMethod(nameof(CreateEnumProperty), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly MGWindow _window;
    private readonly List<RoleRow> _roleRows = new();
    private readonly Dictionary<string, string> _errors = new(StringComparer.Ordinal);

    private MGDockPanel? _root;
    private MGStackPanel? _header;
    private MGInspector? _inspector;
    private MGStackPanel? _messagesStack;
    private MGTextBlock? _pathText;
    private CutsceneAssetInspectorPanel? _document;
    private CutsceneActionData? _builtFor;
    private bool _isFlushing;
    private string _builtRolesKey = string.Empty;
    private string _builtTracksKey = string.Empty;
    private string _builtPointsKey = string.Empty;
    private string? _revealId;
    private int _revealDelayFrames;
    private string? _unfoldedForChoice;
    private string _builtJointsKey = string.Empty;
    private string _builtDialogueKey = string.Empty;
    private bool _builtWaitDelays;
    private RandomChoiceCutsceneActionData? _builtChoice;
    private CasaEngine.Framework.Scene.World.World? _builtJointsWorld;
    private CutscenePreviewBinding? _builtJointsBinding;
    private RoleRow? _newRoleRow;

    public CutsceneDetailsPanel(MGWindow window)
    {
        _window = window;
    }

    /// <summary>The document the details show, or null.</summary>
    internal CutsceneAssetInspectorPanel? Document => _document;

    /// <summary>The action the tree was built for, or null in the cutscene view.</summary>
    internal CutsceneActionData? BuiltFor => _builtFor;

    /// <summary>The inspector control, created by <see cref="CreateContent"/>. For tests.</summary>
    internal MGInspector? Inspector => _inspector;

    /// <summary>The rows of the declared roles of the cutscene view, in the order of the asset.</summary>
    internal IReadOnlyList<RoleRow> RoleRows => _roleRows;

    /// <summary>The row that declares a new role, shown in the cutscene view.</summary>
    internal RoleRow? NewRoleRow => _newRoleRow;

    /// <summary>The whole view: the title above, then the inspector.</summary>
    internal MGElement? Content => _root;

    internal MGStackPanel? MessagesStack => _messagesStack;

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _header = new MGStackPanel(_window, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(10, 8, 10, 4),
            Spacing = 4,
        };

        // The properties of the action and the rows of the cutscene: one inspector, kept for the panel's lifetime, with its own
        // scrolling and search.
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        _root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _root.TryAddChild(_header, Dock.Top);
        _root.TryAddChild(_inspector, Dock.Top);
        _inspector.OnEndUpdate += (_, _) => RevealChosenKey();

        Rebuild();
        return _root;
    }

    private static InspectorEditorRegistry CreateEditorRegistry()
    {
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<CutsceneChoice>(CutsceneChoiceValueEditor.EditorKey, window => new CutsceneChoiceValueEditor(window));
        return registry;
    }

    /// <summary>
    /// Shows the details of a document, or nothing with null. What was typed and not validated is written to the previous
    /// document first, and the panel keeps no subscription on it afterwards.
    /// </summary>
    public void SetEditorPanel(CutsceneAssetInspectorPanel? document)
    {
        if (ReferenceEquals(_document, document))
        {
            return;
        }

        if (_document != null)
        {
            FlushPendingText();
            _document.SessionReplacing -= OnSessionReplacing;
            _document.DocumentChanged -= OnDocumentChanged;
            _document.SelectionChanged -= OnSelectionChanged;
            _document.SelectedKeyChanged -= OnSelectedKeyChanged;
            _document.RuntimeDisplayChanged -= OnRuntimeDisplayChanged;
            _document.PreviewWorldChanged -= OnPreviewWorldChanged;
        }

        _document = document;

        if (_document != null)
        {
            _document.SessionReplacing += OnSessionReplacing;
            _document.DocumentChanged += OnDocumentChanged;
            _document.SelectionChanged += OnSelectionChanged;
            _document.SelectedKeyChanged += OnSelectedKeyChanged;
            _document.RuntimeDisplayChanged += OnRuntimeDisplayChanged;
            _document.PreviewWorldChanged += OnPreviewWorldChanged;
        }

        Rebuild();
    }

    /// <summary>Writes the text typed in the fields and not yet validated, for the action they were built for.</summary>
    internal void FlushPendingText()
    {
        _isFlushing = true;
        try
        {
            _inspector?.CommitPendingEdit();
            for (int index = 0; index < _roleRows.Count; index++)
            {
                _roleRows[index].Flush();
            }
        }
        finally
        {
            _isFlushing = false;
        }
    }

    /// <summary>Writes the text typed and not yet validated, then shows the values the document now holds.</summary>
    internal void CommitPendingText()
    {
        FlushPendingText();
        Rebuild();
    }

    // The tree is rebuilt by the DocumentChanged that ends the load.
    private void OnSessionReplacing(CutsceneAssetInspectorPanel document) => FlushPendingText();

    private void OnSelectionChanged(CutsceneAssetInspectorPanel document)
    {
        CommitPendingText();
    }

    private void OnSelectedKeyChanged(CutsceneAssetInspectorPanel document)
    {
        string? unfoldedBefore = _unfoldedForChoice;
        string? id = ExpandSelectedKey();
        if (id == null)
        {
            return;
        }

        // A group that choosing opened, and that starts folded, folds again when another key is chosen. Those of the user stay.
        if (unfoldedBefore != null && unfoldedBefore != id)
        {
            if (_inspector!.Tree.TryFind(unfoldedBefore, out InspectorNode previous))
            {
                _inspector.SetExpanded(previous, false);
            }

            if (_unfoldedForChoice == unfoldedBefore)
            {
                _unfoldedForChoice = null;
            }
        }

        // The rows are laid out by the next frame: the scroll waits for it. A choice made by a button arrives during an update,
        // whose end must not count, hence two frames.
        _revealId = id;
        _revealDelayFrames = 2;
    }

    // The group of the chosen key is unfolded (ADR-0638), even when the user had folded it. Returns its id, or null without one.
    private string? ExpandSelectedKey()
    {
        if (_inspector == null || _document?.SelectedKey is not { } key || !ReferenceEquals(key.Action, _builtFor))
        {
            return null;
        }

        string id = key.Kind == CutsceneMovementKeyKind.Point
            ? FollowPathPointRows.GroupId(key.Index)
            : string.Create(CultureInfo.InvariantCulture, $"tracks/track_{VisualEffectProperties.GetName(CutsceneAssetInspectorPanel.GetTrackProperty(key.Kind))}/key{key.Index}");
        if (!_inspector.Tree.TryFind(id, out InspectorNode node))
        {
            return null;
        }

        if (!node.IsExpandedByDefault && !_inspector.IsExpanded(node))
        {
            _unfoldedForChoice = id;
        }

        for (InspectorNode? current = node; current != null; current = current.Parent)
        {
            _inspector.SetExpanded(current, true);
        }

        return id;
    }

    // Called on each frame of the Inspector; does nothing until a choice asks for it, and waits for the end of a drag.
    private void RevealChosenKey()
    {
        if (_revealId == null || _window.GetDesktop().InputTracker.Mouse.CurrentState.LeftButton == ButtonState.Pressed)
        {
            return;
        }

        if (_revealDelayFrames-- > 0)
        {
            return;
        }

        string id = _revealId;
        _revealId = null;
        if (_inspector == null || !_inspector.Tree.TryFind(id, out InspectorNode node))
        {
            return;
        }

        // The button at the end of the group, or of its track, is the only element of the group the tree hands out. Coming down to it
        // from the top leaves the whole group above it in view.
        for (InspectorNode? current = node; current != null; current = current.Parent)
        {
            for (int index = current.Children.Count - 1; index >= 0; index--)
            {
                if (current.Children[index].CustomElement is { } element)
                {
                    _inspector.ScrollViewer.ScrollToTop();
                    _inspector.ScrollViewer.EnsureElementVisible(element);
                    return;
                }
            }
        }
    }

    private void OnDocumentChanged(CutsceneAssetInspectorPanel document)
    {
        if (_isFlushing)
        {
            // The caller rebuilds the tree once everything pending is written.
            return;
        }

        // A change of the entity of a bone changes the joints its list offers (ADR-0381): the list is built anew.
        var selected = document.SelectedAction;
        if (selected != null
            && ReferenceEquals(selected, _builtFor)
            && string.Equals(GetRolesKey(document), _builtRolesKey, StringComparison.Ordinal)
            && string.Equals(GetJointsKey(document, selected), _builtJointsKey, StringComparison.Ordinal)
            && string.Equals(GetTracksKey(selected), _builtTracksKey, StringComparison.Ordinal)
            && string.Equals(GetPointsKey(selected), _builtPointsKey, StringComparison.Ordinal)
            && string.Equals(GetDialogueKey(document, selected), _builtDialogueKey, StringComparison.Ordinal)
            && IsDelayingWait(document.Session, selected) == _builtWaitDelays
            && ReferenceEquals(GetChoice(document.Session, selected), _builtChoice))
        {
            RefreshValues(selected);
            return;
        }

        Rebuild();
    }

    private void OnRuntimeDisplayChanged(CutsceneAssetInspectorPanel document)
    {
        if (document.SelectedAction == null)
        {
            Rebuild();
            return;
        }

        RebuildIfJointChoicesChanged(document);
    }

    private void OnPreviewWorldChanged(CutsceneAssetInspectorPanel document)
    {
        if (_isFlushing || document.SelectedAction == null)
        {
            return;
        }

        RebuildIfJointChoicesChanged(document);

        // The orientation refusal depends on the entity of the preview world.
        if (document.SelectedAction is FollowPathCutsceneActionData path && ReferenceEquals(path, _builtFor) && document.Session is { } session)
        {
            FillMessages(session, path);
        }
    }

    /// <summary>
    /// Builds the action view anew when the preview world or its binding is no longer the one its bone lists were built from and
    /// the joints they offer changed (ADR-0381); what was typed and not validated is written first. The world and the binding are
    /// compared by reference first, so that a runtime display that changes every frame costs nothing more.
    /// </summary>
    private void RebuildIfJointChoicesChanged(CutsceneAssetInspectorPanel document)
    {
        var selected = document.SelectedAction;
        if (selected == null
            || !ReferenceEquals(selected, _builtFor)
            || (ReferenceEquals(document.PreviewWorld, _builtJointsWorld) && ReferenceEquals(document.PreviewBinding, _builtJointsBinding)))
        {
            return;
        }

        _builtJointsWorld = document.PreviewWorld;
        _builtJointsBinding = document.PreviewBinding;
        if (!string.Equals(GetJointsKey(document, selected), _builtJointsKey, StringComparison.Ordinal))
        {
            CommitPendingText();
        }
    }

    /// <summary>
    /// What the bone lists of an action offer, as one text: the key of each joint property, then the names and kinds of its
    /// joints. Empty when the action has no joint property. Computed when the document or the preview world changes, not per frame.
    /// </summary>
    private static string GetJointsKey(CutsceneAssetInspectorPanel document, CutsceneActionData action)
    {
        var properties = CutsceneActionPropertyEditor.GetProperties(action);
        System.Text.StringBuilder? key = null;
        List<PreviewJoint>? joints = null;
        for (int index = 0; index < properties.Count; index++)
        {
            var property = properties[index];
            if (property.Semantic is CutsceneActionPropertySemantic.TextureFlipbook or CutsceneActionPropertySemantic.TextureFlipbookImage)
            {
                // The flipbook lists follow the entity and the texture of the action too, so they are part of the same key.
                var flipbookNames = new List<string>();
                document.CollectTextureFlipbookChoices(action, property, flipbookNames);
                key ??= new System.Text.StringBuilder();
                key.Append(property.Key).Append(':').Append(string.Join(",", flipbookNames)).Append('\n');
            }

            if (property.Semantic != CutsceneActionPropertySemantic.Joint)
            {
                continue;
            }

            key ??= new System.Text.StringBuilder();
            joints ??= new List<PreviewJoint>();
            joints.Clear();
            document.CollectJointChoices(action, property, joints);
            key.Append(property.Key).Append(':');
            for (int jointIndex = 0; jointIndex < joints.Count; jointIndex++)
            {
                key.Append(joints[jointIndex].Name).Append(joints[jointIndex].IsSkinBone ? "|b," : "|p,");
            }

            key.Append('\n');
        }

        return key?.ToString() ?? string.Empty;
    }

    /// <summary>
    /// What the list of lines of a ShowDialogue offers, as one text (ADR-0569): the dialogue asset it names, then its lines. Empty
    /// for another action, and for an asset that cannot be read.
    /// </summary>
    private static string GetDialogueKey(CutsceneAssetInspectorPanel document, CutsceneActionData action)
    {
        if (action is not ShowDialogueCutsceneActionData show || document.FindDialogue(show.Dialogue) is not { } dialogue)
        {
            return string.Empty;
        }

        var key = new System.Text.StringBuilder(show.Dialogue);
        foreach (var line in dialogue.LineTexts)
        {
            key.Append('\n').Append(line.Key).Append('|').Append(line.Value);
        }

        return key.ToString();
    }

    /// <summary>
    /// What the rows of the tracks of an action are made of, as one text: the tracks, their kind and the times of their keys. A change
    /// of a value alone leaves it as it is, so the rows are then refilled in place. Empty for an action without tracks.
    /// </summary>
    private static string GetTracksKey(CutsceneActionData action)
    {
        if (action is not AnimateTransformCutsceneActionData { Tracks.Count: > 0 } animate)
        {
            return string.Empty;
        }

        var key = new System.Text.StringBuilder();
        foreach (VisualEffectPropertyTrack track in animate.Tracks)
        {
            key.Append(track.Property).Append(':').Append(track.Track.Kind);
            foreach (EffectTrackKey trackKey in track.Track.Keys)
            {
                key.Append(CultureInfo.InvariantCulture, $"|{trackKey.Time:R}");
            }

            key.Append('\n');
        }

        return key.ToString();
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // Building
    // ---------------------------------------------------------------------------------------------------------------------

    // What the rows of the points are made of: their number and their times, and why they cannot be edited.
    private static string GetPointsKey(CutsceneActionData action)
    {
        if (action is not FollowPathCutsceneActionData path)
        {
            return string.Empty;
        }

        var key = new System.Text.StringBuilder(FollowPathEditing.GetEditRefusal(path));
        foreach (FollowPathPoint point in path.Points)
        {
            key.Append(CultureInfo.InvariantCulture, $"|{point.Time:R}");
        }

        return key.ToString();
    }

    private void Rebuild()
    {
        if (_header == null || _inspector == null)
        {
            return;
        }

        for (int index = 0; index < _roleRows.Count; index++)
        {
            _roleRows[index].Detach();
        }

        _roleRows.Clear();
        _newRoleRow?.Detach();
        _newRoleRow = null;
        _header.TryRemoveAll();
        _messagesStack = null;
        _pathText = null;
        _builtFor = null;
        _errors.Clear();
        _builtRolesKey = _document == null ? string.Empty : GetRolesKey(_document);
        _builtJointsKey = string.Empty;
        _builtDialogueKey = string.Empty;
        _builtTracksKey = string.Empty;
        _builtPointsKey = string.Empty;
        _builtJointsWorld = _document?.PreviewWorld;
        _builtJointsBinding = _document?.PreviewBinding;

        var session = _document?.Session;
        if (_document == null || session == null)
        {
            AddNote("No cutscene is open.");
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        var builder = new InspectorBuilder();
        var selected = _document.SelectedAction;
        if (selected == null)
        {
            BuildCutsceneView(_document, session, builder);
        }
        else
        {
            BuildActionView(session, selected, builder);
        }

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
        ExpandSelectedKey();
    }

    private void BuildCutsceneView(CutsceneAssetInspectorPanel document, CutsceneEditSession session, InspectorBuilder builder)
    {
        var readOnly = document.ReadOnlyDocument;
        AddTitle(readOnly?.AssetName ?? "Cutscene");
        AddSecondary(string.IsNullOrWhiteSpace(document.LoadedRelativePath) ? "No source path." : document.LoadedRelativePath!);
        AddNote("Select an action in the Hierarchy\nto edit its properties.");

        AddRolesCategory(document, builder);

        var validation = builder.Category("validation", "Validation");
        var validationStack = NewStack();
        validation.CustomRow("messages", validationStack, spansRow: true);
        bool any = false;
        if (readOnly != null)
        {
            for (int index = 0; index < readOnly.ValidationMessages.Count; index++)
            {
                var message = readOnly.ValidationMessages[index];
                AddMessage(validationStack, $"{message.Severity}: {message.Path} - {message.Message}");
                any = true;
            }
        }

        for (int index = 0; index < session.LoadLosses.Count; index++)
        {
            var loss = session.LoadLosses[index];
            if (!loss.IsInForce)
            {
                continue;
            }

            AddMessage(validationStack, $"Load loss: {loss.Path} ({loss.Key}) - {loss.Message}");
            any = true;
        }

        if (!any)
        {
            AddMessage(validationStack, "No validation warnings or errors.", isProblem: false);
        }

        // The state of the editor play mode: read-only properties, read again with the values.
        var playMode = builder.Category("playmode", "Editor play mode");
        if (readOnly == null)
        {
            return;
        }

        playMode.Property("state", ReadOnlyText(() => document.ReadOnlyDocument?.RuntimeState.ToString() ?? string.Empty), "Runtime state");
        playMode.Property("coroutines", ReadOnlyText(() => (document.ReadOnlyDocument?.ActiveCoroutines.Count ?? 0).ToString(CultureInfo.InvariantCulture)), "Coroutines");
        if (!string.IsNullOrWhiteSpace(readOnly.ActiveActionType))
        {
            playMode.Property("activeaction", ReadOnlyText(() => document.ReadOnlyDocument?.ActiveActionType ?? string.Empty), "Active action");
            playMode.Property("actionentity", ReadOnlyText(() => OrNone(document.ReadOnlyDocument?.ActiveActionEntityName)), "Action entity");
            playMode.Property("actionstate", ReadOnlyText(() => OrNone(document.ReadOnlyDocument?.ActiveActionState)), "Action state");
            playMode.Property("stopreason", ReadOnlyText(() => OrNone(document.ReadOnlyDocument?.ActiveActionStopReason)), "Stop reason");
        }
    }

    private static string OrNone(string? text) => string.IsNullOrWhiteSpace(text) ? "(none)" : text!;

    private static InspectorProperty<string> ReadOnlyText(Func<string> read) => new(read);

    private static string GetRolesKey(CutsceneAssetInspectorPanel document) => string.Join("\n", document.Roles);

    /// <summary>
    /// The roles of the cutscene (ADR-0302): one editable row per declared role, which renames it, with a button that removes
    /// it, then a row that declares a new one. Their place is the cutscene view, which is the asset-level part of the panel.
    /// </summary>
    private void AddRolesCategory(CutsceneAssetInspectorPanel document, InspectorBuilder builder)
    {
        var category = builder.Category("roles", "Roles");
        AddHint(category, "note", "An action targets a role with $name\nin its entity field.");

        var roles = document.Roles;
        for (int index = 0; index < roles.Count; index++)
        {
            var row = new RoleRow(this, index, roles[index]);
            _roleRows.Add(row);
            category.CustomRow($"role{index}", row.Element, spansRow: true);
        }

        _newRoleRow = new RoleRow(this, -1, string.Empty);
        category.CustomRow("newrole", _newRoleRow.Element, spansRow: true);
    }

    // A neighbour added or removed changes it without changing the Wait itself, so it is one of the keys of the view.
    private static bool IsDelayingWait(CutsceneEditSession? session, CutsceneActionData action)
        => session?.Asset.RootAction is { } root && CutsceneWaitPlacement.IsBeforeAction(root, action);

    // The RandomChoice the action is a branch of (ADR-0544), or null: a move of the action changes it, so it is a key of the view.
    private static RandomChoiceCutsceneActionData? GetChoice(CutsceneEditSession? session, CutsceneActionData action)
        => CutsceneBranch.TryGetChoice(session?.Asset.RootAction, action, out var choice, out _) ? choice : null;

    private void BuildActionView(CutsceneEditSession session, CutsceneActionData action, InspectorBuilder builder)
    {
        _builtFor = action;
        _builtJointsKey = _document == null ? string.Empty : GetJointsKey(_document, action);
        _builtDialogueKey = _document == null ? string.Empty : GetDialogueKey(_document, action);

        AddTitle(action.Type);
        _pathText = AddSecondary(GetPathText(session, action));
        _builtWaitDelays = IsDelayingWait(session, action);
        if (_builtWaitDelays)
        {
            AddNote("This Wait delays an action. Use Wrap in > At on the next action,\ngive the At the Seconds of this Wait, then remove this Wait.");
        }

        if (action is UnknownCutsceneActionData)
        {
            AddNote("Unknown action type: it cannot be edited and a save is refused.");
        }

        // The weight belongs to the place of the action, not to its type: it has a group of its own.
        _builtChoice = GetChoice(session, action);
        if (_builtChoice is { } choice)
        {
            var branch = builder.Category("branch", "Branch");
            branch.Property("weight", CreateActionProperty(action, CutsceneActionPropertyEditor.Weight), "Weight");
            branch.Property("share", ReadOnlyText(() => choice.Actions.IndexOf(action) is >= 0 and var index ? CutsceneBranch.DescribeShare(choice, index) : string.Empty), "Picked");
        }

        var properties = CutsceneActionPropertyEditor.GetProperties(action);
        if (properties.Count == 0 && action is not UnknownCutsceneActionData)
        {
            AddNote("This action has no property of its own.");
        }

        if (properties.Count > 0)
        {
            var category = builder.Category("properties", "Properties");
            for (int index = 0; index < properties.Count; index++)
            {
                var property = properties[index];
                if (action is FadeScreenCutsceneActionData && property.Key == "r")
                {
                    category.Property(RgbKey, CreateRgbProperty(action), "Color");
                }
                else if (action is FadeScreenCutsceneActionData && property.Key is "g" or "b")
                {
                    continue;
                }
                else
                {
                    category.Property(property.Key, CreateActionProperty(action, property), GetLabel(property.Key));
                }
            }
        }

        if (_document != null && (action is FollowPathCutsceneActionData
            || action is AnimateTransformCutsceneActionData moving && moving.FindTrack(VisualEffectProperty.Position) != null))
        {
            var preview = builder.Category("path", "Path");
            preview.CustomRow("go", PathButton("Go to action start", document => document.GoToActionStart(action)), spansRow: true);
            if (action is FollowPathCutsceneActionData started)
            {
                preview.CustomRow("start_at", PathButton("Start at the entity", document => document.StartAtEntity(started)), spansRow: true);
                preview.CustomRow("distribute", PathButton("Distribute times by distance", document => document.DistributeTimes(started)), spansRow: true);
            }
        }

        if (action is AnimateTransformCutsceneActionData animate)
        {
            _builtTracksKey = GetTracksKey(action);
            new EffectTrackRows(_window, new ActionTrackHost(this, animate))
                .Build(builder.Category("tracks", "Tracks"), animate.Tracks, GetAddableTracks(animate));
        }

        if (action is FollowPathCutsceneActionData path && _document != null)
        {
            _builtPointsKey = GetPointsKey(action);
            new FollowPathPointRows(_window, _document, path, ShowRefusal, () => _inspector?.RefreshValues())
                .Build(builder.Category("points", "Points"));
        }

        var messages = builder.Category("messages", "Messages");
        _messagesStack = NewStack();
        messages.CustomRow("list", _messagesStack, spansRow: true);
        FillMessages(session, action);
    }

    private MGButton PathButton(string label, Func<CutsceneAssetInspectorPanel, string?> run)
    {
        var button = new MGButton(_window, _ =>
        {
            if (_document is { } document && run(document) is { } refusal)
            {
                ShowRefusal(refusal);
                document.ShowMessage(refusal);
            }
        });
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    // A button has no row of its own to show the reason under.
    private void ShowRefusal(string refusal)
    {
        if (_messagesStack != null)
        {
            AddMessage(_messagesStack, refusal);
        }
    }

    private static List<VisualEffectProperty> GetAddableTracks(AnimateTransformCutsceneActionData action)
    {
        var addable = new List<VisualEffectProperty>();
        foreach (VisualEffectProperty property in AnimateTransformCutsceneActionData.Properties)
        {
            if (action.FindTrack(property) == null)
            {
                addable.Add(property);
            }
        }

        return addable;
    }

    /// <summary>
    /// The tracks of an <c>AnimateTransform</c> for the rows it shares with the inspector of a <c>.vfx</c> effect (ADR-0437). The keys
    /// start at 0, have no last time, and a scale stays above zero.
    /// </summary>
    private sealed class ActionTrackHost(CutsceneDetailsPanel owner, AnimateTransformCutsceneActionData action) : IEffectTrackEditHost
    {
        public EffectTrack? FindTrack(VisualEffectProperty property) => action.FindTrack(property);

        public string? AddTrack(VisualEffectProperty property)
            => Edit(property, "Animate", tracks => EffectTrackEditing.TryAddTrack(tracks, property) ? null : "This property is already animated.");

        public string? RemoveTrack(VisualEffectProperty property)
            => Edit(property, "Remove the track of", tracks => EffectTrackEditing.TryRemoveTrack(tracks, property) ? null : "There is no such track.");

        public string? AddKey(VisualEffectProperty property)
            => Edit(property, "Add a key to", tracks => EffectTrackEditing.TryAddKey(tracks, property, null, out _, out string error) ? null : error);

        public string? RemoveKey(VisualEffectProperty property, int keyIndex)
            => Edit(property, "Remove a key of", tracks => EffectTrackEditing.TryRemoveKey(tracks, property, keyIndex, out string error) ? null : error);

        public string? SetKeyTime(VisualEffectProperty property, int keyIndex, double time)
            => time < 0d
                ? "A key time must be at least 0."
                : Edit(property, "Move a key of", tracks => EffectTrackEditing.TrySetKeyTime(tracks, property, keyIndex, time, out _, out string error) ? null : error);

        public string? SetKeyValue(VisualEffectProperty property, int keyIndex, Vector4 value)
        {
            bool isVector = action.FindTrack(property)?.Kind == EffectTrackKind.Vector3;
            if (property == VisualEffectProperty.Scale && !(value.X > 0f && (!isVector || (value.Y > 0f && value.Z > 0f))))
            {
                return "A scale must be above zero.";
            }

            return Edit(property, "Set a key of", tracks => EffectTrackEditing.TrySetKeyValue(tracks, property, keyIndex, value, out string error) ? null : error);
        }

        public bool AllowsSmoothCurve => true;

        public string? ChangeTrack(VisualEffectProperty property, string label, Func<List<VisualEffectPropertyTrack>, string?> change, bool rebuild)
            => Edit(property, "Change the track of", change);

        public (string Label, string? Tooltip)? DescribeValue(VisualEffectProperty property) => property switch
        {
            VisualEffectProperty.Position => ("Offset (m)", "Added to the position the entity has when the action starts, in the axes the Axes property names."),
            VisualEffectProperty.Rotation => ("Angles (°)", "Turns about x, y and z in the axes of the entity, added to the orientation it has when the action starts. 720 makes two turns."),
            VisualEffectProperty.Scale => ("Factor", "Multiplies the scale the entity has when the action starts. Always above zero."),
            _ => null,
        };

        public bool IsHdrColor(VisualEffectProperty property) => false;

        public void OnRefusalChanged() => owner._inspector?.RefreshValues();

        private string? Edit(VisualEffectProperty property, string verb, Func<List<VisualEffectPropertyTrack>, string?> change)
        {
            string? refusal = owner._document == null
                ? "No cutscene is open."
                : owner._document.EditTracks(action, $"{verb} {action.Type}.{VisualEffectProperties.GetName(property)}", change);
            if (refusal != null && owner._messagesStack != null)
            {
                // A button has no row of its own to show the reason under.
                owner.AddMessage(owner._messagesStack, refusal);
            }

            return refusal;
        }
    }

    private IInspectorProperty CreateActionProperty(CutsceneActionData action, CutsceneActionProperty property)
    {
        if (property.Kind is CutsceneActionPropertyKind.String or CutsceneActionPropertyKind.Guid)
        {
            // A list with nothing to choose from is of no use: the reference then stays a text field (ADR-0136).
            var choice = CreateChoiceProperty(action, property);
            if (choice != null)
            {
                return choice;
            }
        }

        switch (property.Kind)
        {
            case CutsceneActionPropertyKind.Number:
                return property.IsNullable ? CreateOptionalNumberProperty<float>(action, property) : CreateValueProperty<float>(action, property, 0f);
            case CutsceneActionPropertyKind.Integer:
                return property.IsNullable ? CreateOptionalNumberProperty<int>(action, property) : CreateValueProperty<int>(action, property, 0);
            case CutsceneActionPropertyKind.Byte:
                return property.IsNullable ? CreateOptionalNumberProperty<byte>(action, property) : CreateValueProperty<byte>(action, property, 0);
            case CutsceneActionPropertyKind.Boolean:
                return CreateValueProperty<bool>(action, property, false);
            case CutsceneActionPropertyKind.Enum when property.IsNullable:
                return CreateOptionalEnumProperty(action, property);
            case CutsceneActionPropertyKind.Enum:
                return (IInspectorProperty)CreateEnumPropertyMethod.MakeGenericMethod(property.ValueType).Invoke(this, new object[] { action, property })!;
            case CutsceneActionPropertyKind.Color:
                return CreateValueProperty<Color>(action, property, Color.White);
            case CutsceneActionPropertyKind.Vector2:
                return CreateValueProperty<Vector2>(action, property, Vector2.Zero);
            case CutsceneActionPropertyKind.Vector3:
                return CreateValueProperty<Vector3>(action, property, Vector3.Zero);
            default:
                return new ActionProperty<string>(
                    this,
                    action,
                    property,
                    property.Key,
                    () => property.GetText(action),
                    text => WriteText(action, property, text));
        }
    }

    /// <summary>A property of a value type. A nullable property shows its default while it holds no value, and its reset button clears it.</summary>
    private ActionProperty<T> CreateValueProperty<T>(CutsceneActionData action, CutsceneActionProperty property, T defaultValue)
        where T : struct
    {
        return new ActionProperty<T>(
            this,
            action,
            property,
            property.Key,
            () => property.GetValue(action) is T value ? value : defaultValue,
            value => WriteChecked(action, property, value),
            isClearable: property.IsNullable);
    }

    /// <summary>
    /// A number that may have no value (ADR-0318, D3): it shows empty while unset, and an empty text or the reset button clears it.
    /// Its editor is <see cref="EditorOptionalNumberValueEditor{T}"/>.
    /// </summary>
    private ActionProperty<T?> CreateOptionalNumberProperty<T>(CutsceneActionData action, CutsceneActionProperty property)
        where T : struct
    {
        return new ActionProperty<T?>(
            this,
            action,
            property,
            property.Key,
            () => property.GetValue(action) is T value ? value : null,
            value => value.HasValue ? WriteChecked(action, property, value.Value) : WriteValue(action, property, null),
            isClearable: true);
    }

    /// <summary>
    /// An enumeration that may have no value, such as <c>wipe_edge</c> or <c>layer</c>: a drop-down that starts with "(none)", shown
    /// while the key is unset, then the names of the enumeration. Picking "(none)" clears the key. Showing a default name instead
    /// would read as a value the file does not hold.
    /// </summary>
    internal ActionProperty<CutsceneChoice> CreateOptionalEnumProperty(CutsceneActionData action, CutsceneActionProperty property)
    {
        var choices = new List<CutsceneChoice> { new(NoneLabel, string.Empty) };
        foreach (string name in Enum.GetNames(property.ValueType))
        {
            choices.Add(new CutsceneChoice(name, name));
        }

        CutsceneChoice Read()
        {
            string text = property.GetText(action);
            return text.Length == 0 ? choices[0] : new CutsceneChoice(text, text);
        }

        return new ActionProperty<CutsceneChoice>(
            this,
            action,
            property,
            property.Key,
            Read,
            choice => WriteText(action, property, choice.Value),
            isClearable: true,
            editorKey: CutsceneChoiceValueEditor.EditorKey,
            choices: choices);
    }

    private IInspectorProperty CreateEnumProperty<TEnum>(CutsceneActionData action, CutsceneActionProperty property)
        where TEnum : struct, Enum
        => CreateValueProperty(action, property, default(TEnum));

    /// <summary>The three channels of a screen fade as one colour (ADR-0136): a validation writes the three bytes as one entry.</summary>
    private ActionProperty<Color> CreateRgbProperty(CutsceneActionData action)
    {
        var red = CutsceneActionPropertyEditor.FindProperty(action, "r")!;
        var green = CutsceneActionPropertyEditor.FindProperty(action, "g")!;
        var blue = CutsceneActionPropertyEditor.FindProperty(action, "b")!;
        return new ActionProperty<Color>(
            this,
            action,
            red,
            RgbKey,
            () => new Color((byte)red.GetValue(action)!, (byte)green.GetValue(action)!, (byte)blue.GetValue(action)!, (byte)255),
            color =>
            {
                if (_document == null)
                {
                    return "No cutscene is open.";
                }

                var changes = new[]
                {
                    new CutscenePropertyChange(red, color.R),
                    new CutscenePropertyChange(green, color.G),
                    new CutscenePropertyChange(blue, color.B),
                };
                return _document.SetProperties(action, "Set the fade color", changes);
            });
    }

    /// <summary>
    /// A reference chosen in a drop-down list: an entity of the preview world, or an asset of the catalogue. The list holds
    /// "(none)" and the choices; the stored value that is none of them is shown marked "(missing)": it is kept, never dropped.
    /// Null when there is nothing to choose from.
    /// </summary>
    private ActionProperty<CutsceneChoice>? CreateChoiceProperty(CutsceneActionData action, CutsceneActionProperty property)
    {
        IReadOnlyList<CutsceneReferenceOption>? options = null;
        List<string>? names = null;

        if (CutsceneReferenceOptions.IsAssetReference(property.Semantic))
        {
            options = CutsceneReferenceOptions.Build(property.Semantic, AssetCatalog.AssetInfos);
            if (options.Count == 0)
            {
                return null;
            }
        }
        else if (property.Semantic == CutsceneActionPropertySemantic.Entity && _document?.Preview?.World != null)
        {
            names = _document.GetEntityChoices();
            if (names.Count == 0)
            {
                return null;
            }
        }
        else if (property.Semantic == CutsceneActionPropertySemantic.Joint && _document != null)
        {
            // The joints of the bound model (ADR-0381); none, as for an entity only the Play() of the game binds, keeps the text.
            var joints = new List<PreviewJoint>();
            _document.CollectJointChoices(action, property, joints);
            return joints.Count == 0 ? null : CreateJointChoiceProperty(action, property, joints);
        }
        else if (property.Semantic is CutsceneActionPropertySemantic.TextureFlipbook or CutsceneActionPropertySemantic.TextureFlipbookImage
                 && _document != null)
        {
            // The flipbooks of the mesh of the preview (ADR-0648); none keeps the text field.
            var flipbookNames = new List<string>();
            _document.CollectTextureFlipbookChoices(action, property, flipbookNames);
            if (flipbookNames.Count == 0)
            {
                return null;
            }

            var choices = new List<CutsceneChoice>(flipbookNames.Count + 1) { new(NoneLabel, string.Empty) };
            foreach (string flipbookName in flipbookNames)
            {
                choices.Add(new CutsceneChoice(flipbookName, flipbookName));
            }

            return CreateListedProperty(action, property, choices);
        }
        else if (property.Semantic == CutsceneActionPropertySemantic.DialogueLine && action is ShowDialogueCutsceneActionData show)
        {
            // The lines of the dialogue asset the action names (ADR-0569); none keeps the text field.
            return _document?.FindDialogue(show.Dialogue) is { LineTexts.Count: > 0 } dialogue
                ? CreateListedProperty(action, property, GetLineChoices(dialogue))
                : null;
        }
        else
        {
            return null;
        }

        return CreateChoiceProperty(action, property, options, names);
    }

    /// <summary>
    /// A joint chosen in a list (ADR-0381 D5, D6): "(none)", then each joint under its label ("name", or "name (point)" for a node
    /// without skin), whose value is its name alone. The stored name is read back under the same label; a name the model does not
    /// have is shown marked "(missing)", kept, never dropped.
    /// </summary>
    private ActionProperty<CutsceneChoice> CreateJointChoiceProperty(CutsceneActionData action, CutsceneActionProperty property, IReadOnlyList<PreviewJoint> joints)
    {
        var choices = new List<CutsceneChoice>(joints.Count + 1) { new(NoneLabel, string.Empty) };
        for (int index = 0; index < joints.Count; index++)
        {
            choices.Add(new CutsceneChoice(joints[index].Label, joints[index].Name));
        }

        return CreateListedProperty(action, property, choices);
    }

    /// <summary>"(none)", then each line of a dialogue asset in the order of its id: the id, then the start of its text. The value is the
    /// id alone.</summary>
    private static List<CutsceneChoice> GetLineChoices(DialogueAsset dialogue)
    {
        const int MaximumTextLength = 40;
        var choices = new List<CutsceneChoice>(dialogue.LineTexts.Count + 1) { new(NoneLabel, string.Empty) };
        foreach (var line in System.Linq.Enumerable.OrderBy(dialogue.LineTexts, line => line.Key, StringComparer.Ordinal))
        {
            string text = (line.Value ?? string.Empty).ReplaceLineEndings(" ");
            string start = text.Length > MaximumTextLength ? text.Substring(0, MaximumTextLength) + "..." : text;
            choices.Add(new CutsceneChoice($"{line.Key}  {start}", line.Key));
        }

        return choices;
    }

    /// <summary>
    /// A text chosen among <paramref name="choices"/>, whose first one is "(none)". A stored text that is none of them is shown marked
    /// "(missing)", kept, never dropped.
    /// </summary>
    private ActionProperty<CutsceneChoice> CreateListedProperty(CutsceneActionData action, CutsceneActionProperty property, List<CutsceneChoice> choices)
    {
        CutsceneChoice Read()
        {
            string text = property.GetText(action);
            if (string.IsNullOrWhiteSpace(text))
            {
                return choices[0];
            }

            for (int index = 1; index < choices.Count; index++)
            {
                if (string.Equals(choices[index].Value, text, StringComparison.Ordinal))
                {
                    return choices[index];
                }
            }

            return new CutsceneChoice(text + " (missing)", text);
        }

        return new ActionProperty<CutsceneChoice>(
            this,
            action,
            property,
            property.Key,
            Read,
            choice => WriteText(action, property, choice.Value),
            editorKey: CutsceneChoiceValueEditor.EditorKey,
            choices: choices);
    }

    /// <summary>A choice property over the entity names of a world, for tests.</summary>
    internal ActionProperty<CutsceneChoice> CreateEntityChoiceProperty(CutsceneActionData action, IReadOnlyList<string> names)
        => CreateChoiceProperty(action, CutsceneActionPropertyEditor.FindProperty(action, "entity")!, null, names);

    private ActionProperty<CutsceneChoice> CreateChoiceProperty(
        CutsceneActionData action,
        CutsceneActionProperty property,
        IReadOnlyList<CutsceneReferenceOption>? options,
        IReadOnlyList<string>? names)
    {
        string noneValue = property.Kind == CutsceneActionPropertyKind.Guid ? Guid.Empty.ToString() : string.Empty;
        var choices = new List<CutsceneChoice> { new(NoneLabel, noneValue) };
        if (options != null)
        {
            for (int index = 0; index < options.Count; index++)
            {
                choices.Add(new CutsceneChoice(options[index].Label, options[index].Value));
            }
        }
        else
        {
            for (int index = 0; index < names!.Count; index++)
            {
                choices.Add(new CutsceneChoice(names[index], names[index]));
            }
        }

        CutsceneChoice Read()
        {
            string text = property.GetText(action);
            if (property.Kind == CutsceneActionPropertyKind.Guid && Guid.TryParse(text, out Guid id) && id == Guid.Empty)
            {
                text = string.Empty;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                return choices[0];
            }

            if (options != null)
            {
                var found = CutsceneReferenceOptions.Find(property.Semantic, options, text);
                if (found != null)
                {
                    return new CutsceneChoice(found.Label, found.Value);
                }
            }
            else if (System.Linq.Enumerable.Contains(names!, text))
            {
                return new CutsceneChoice(text, text);
            }

            return new CutsceneChoice(text + " (missing)", text);
        }

        return new ActionProperty<CutsceneChoice>(
            this,
            action,
            property,
            property.Key,
            Read,
            choice => WriteText(action, property, choice.Value),
            editorKey: CutsceneChoiceValueEditor.EditorKey,
            choices: choices);
    }

    /// <summary>Fills the values from the asset, without writing anything, and refreshes the texts that depend on the asset.</summary>
    private void RefreshValues(CutsceneActionData action)
    {
        var session = _document?.Session;
        if (session == null)
        {
            return;
        }

        // The reasons of the refusals go with the values they were about.
        _errors.Clear();
        _inspector?.RefreshValues();

        _pathText?.SetText(GetPathText(session, action));
        FillMessages(session, action);
    }

    private void FillMessages(CutsceneEditSession session, CutsceneActionData action)
    {
        if (_messagesStack == null)
        {
            return;
        }

        _messagesStack.TryRemoveAll();
        string? path = session.Asset.RootAction == null ? null : CutsceneActionTree.GetPath(session.Asset.RootAction, action);
        bool any = false;

        var readOnly = _document?.ReadOnlyDocument;
        if (readOnly != null && path != null)
        {
            for (int index = 0; index < readOnly.ValidationMessages.Count; index++)
            {
                var message = readOnly.ValidationMessages[index];
                if (string.Equals(message.Path, path, StringComparison.Ordinal))
                {
                    AddMessage(_messagesStack, $"{message.Severity}: {message.Message}");
                    any = true;
                }
            }
        }

        var formatErrors = CutsceneActionPropertyEditor.GetFormatErrors(action);
        if (formatErrors != null)
        {
            foreach (var pair in formatErrors)
            {
                AddMessage(_messagesStack, $"Format error: {pair.Key} - {pair.Value}");
                any = true;
            }
        }

        for (int index = 0; index < session.LoadLosses.Count; index++)
        {
            var loss = session.LoadLosses[index];
            if (loss.IsInForce && ReferenceEquals(loss.Action, action))
            {
                AddMessage(_messagesStack, $"Load loss: {loss.Key} - {loss.Message}");
                any = true;
            }
        }

        if (_document != null && action is FollowPathCutsceneActionData followPath
            && CutsceneFollowPathChecks.GetOrientationRefusal(_document.PreviewWorld, _document.PreviewBinding, followPath) is { } refusal)
        {
            AddMessage(_messagesStack, refusal);
            any = true;
        }

        if (!any)
        {
            AddMessage(_messagesStack, "No validation message for this action.", isProblem: false);
        }
    }

    private static string GetPathText(CutsceneEditSession session, CutsceneActionData action)
    {
        var root = session.Asset.RootAction;
        return (root == null ? null : CutsceneActionTree.GetPath(root, action)) ?? "(not in the cutscene)";
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // Writing
    // ---------------------------------------------------------------------------------------------------------------------

    /// <summary>True when the property holds a format error or a load loss: Enter then writes even an unchanged text.</summary>
    private bool HasProblem(CutsceneActionData action, string key)
    {
        var formatErrors = CutsceneActionPropertyEditor.GetFormatErrors(action);
        if (formatErrors != null && formatErrors.ContainsKey(key))
        {
            return true;
        }

        var losses = _document?.Session?.LoadLosses;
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

    /// <summary>Parses a text, checks the limits and writes the value. Returns the reason when it is refused, otherwise null.</summary>
    private string? WriteText(CutsceneActionData action, CutsceneActionProperty property, string text)
    {
        if (_document == null)
        {
            return "No cutscene is open.";
        }

        if (!property.TryParse(text, out object? value, out string error))
        {
            return error;
        }

        return GetBoundsError(property, value) ?? _document.SetProperty(action, property, value);
    }

    /// <summary>Checks the limits and writes the typed value. Returns the reason when it is refused, otherwise null.</summary>
    private string? WriteChecked(CutsceneActionData action, CutsceneActionProperty property, object value)
    {
        return GetBoundsError(property, value) ?? WriteValue(action, property, value);
    }

    private string? WriteValue(CutsceneActionData action, CutsceneActionProperty property, object? value)
    {
        return _document == null ? "No cutscene is open." : _document.SetProperty(action, property, value);
    }

    /// <summary>
    /// Checks the limits declared by the metadata of a property on a value (a number, an integer or a byte). Returns a
    /// message when the value is outside them, and null otherwise.
    /// </summary>
    internal static string? GetBoundsError(CutsceneActionProperty property, object? value)
    {
        if (value == null || property.Kind is not (CutsceneActionPropertyKind.Number or CutsceneActionPropertyKind.Integer or CutsceneActionPropertyKind.Byte))
        {
            return null;
        }

        double number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        if (property.Minimum.HasValue)
        {
            double minimum = property.Minimum.Value;
            if (property.IsMinimumExclusive ? number <= minimum : number < minimum)
            {
                string how = property.IsMinimumExclusive ? "greater than" : "at least";
                return string.Create(CultureInfo.InvariantCulture, $"{property.Key} must be {how} {minimum:0.###}.");
            }
        }

        if (property.Maximum.HasValue && number > property.Maximum.Value)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{property.Key} must be at most {property.Maximum.Value:0.###}.");
        }

        return null;
    }

    /// <summary>
    /// Keeps the reason of a refusal under the property it was about, or forgets it after a write that went through, and shows the
    /// change. Returns whether the write was accepted.
    /// </summary>
    private bool Report(string key, string? refusal)
    {
        bool hadError = _errors.ContainsKey(key);
        if (string.IsNullOrEmpty(refusal))
        {
            _errors.Remove(key);
        }
        else
        {
            _errors[key] = refusal;
        }

        if (hadError || !string.IsNullOrEmpty(refusal))
        {
            _inspector?.RefreshValues();
        }

        return string.IsNullOrEmpty(refusal);
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // Layout helpers
    // ---------------------------------------------------------------------------------------------------------------------

    private MGStackPanel NewStack() => new(_window, Orientation.Vertical)
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Spacing = 3,
    };

    private void AddTitle(string text)
    {
        _header!.TryAddChild(new MGTextBlock(_window, EditorMarkup.Bold(text))
        {
            FontSize = 16,
            WrapText = true,
            Opacity = EditorThemePalette.PrimaryHeaderOpacity,
        });
    }

    private MGTextBlock AddSecondary(string text)
    {
        var block = new MGTextBlock(_window, text, null, null, false)
        {
            WrapText = true,
            Opacity = EditorThemePalette.SecondaryTextOpacity,
        };
        _header!.TryAddChild(block);
        return block;
    }

    private void AddNote(string text)
    {
        _header!.TryAddChild(CreateNote(text));
    }

    /// <summary>A line of dimmed explanatory text in a category: not a property, so a row of the host.</summary>
    private void AddHint(InspectorNodeBuilder category, string name, string text)
    {
        category.CustomRow(name, CreateNote(text), spansRow: true);
    }

    private MGTextBlock CreateNote(string text) => new(_window, text, null, null, false)
    {
        WrapText = true,
        Margin = new Thickness(0, 2, 0, 2),
        Opacity = EditorThemePalette.SecondaryTextOpacity,
    };

    private void AddMessage(MGStackPanel stack, string text, bool isProblem = true)
    {
        stack.TryAddChild(new MGTextBlock(_window, text, isProblem ? Color.Orange : null, null, false)
        {
            WrapText = true,
            Opacity = isProblem ? 1f : EditorThemePalette.SecondaryTextOpacity,
        });
    }

    /// <summary>
    /// The label of a property: its key with spaces and a capital, such as "Duration (s)". A trailing "_seconds" becomes
    /// "(s)" and "stopping_distance" becomes "Stop distance", so that no label is wider than the label column.
    /// </summary>
    internal static string GetLabel(string key)
    {
        if (key.Length == 0)
        {
            return key;
        }

        if (key == "stopping_distance")
        {
            key = "stop_distance";
        }

        const string SecondsSuffix = "_seconds";
        string spaced = key.EndsWith(SecondsSuffix, StringComparison.Ordinal) && key.Length > SecondsSuffix.Length
            ? key.Substring(0, key.Length - SecondsSuffix.Length).Replace('_', ' ').Replace('.', ' ') + " (s)"
            : key.Replace('_', ' ').Replace('.', ' ');
        return char.ToUpperInvariant(spaced[0]) + spaced.Substring(1);
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // Properties
    // ---------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// One field of the selected action as a property of the inspector, written through the document (the write gives the reason
    /// when it refuses the value). A nullable property that holds a value, or a format error, can be reset: the reset clears it, which
    /// replaces the clear button of the old form. The reason of a refusal is the error message of the property.
    /// </summary>
    internal sealed class ActionProperty<T> : IInspectorProperty<T>, ICutsceneChoiceSource
    {
        private readonly CutsceneDetailsPanel _owner;
        private readonly CutsceneActionData _action;
        private readonly CutsceneActionProperty _property;
        private readonly string _key;
        private readonly Func<T> _get;
        private readonly Func<T, string?> _write;
        private readonly bool _isClearable;
        private readonly IReadOnlyList<CutsceneChoice>? _choices;

        public ActionProperty(
            CutsceneDetailsPanel owner,
            CutsceneActionData action,
            CutsceneActionProperty property,
            string key,
            Func<T> get,
            Func<T, string?> write,
            bool isClearable = false,
            string? editorKey = null,
            IReadOnlyList<CutsceneChoice>? choices = null)
        {
            _owner = owner;
            _action = action;
            _property = property;
            _key = key;
            _get = get;
            _write = write;
            _isClearable = isClearable && property.Kind is not (CutsceneActionPropertyKind.String or CutsceneActionPropertyKind.StringList);
            EditorKey = editorKey;
            _choices = choices;
        }

        /// <summary>The JSON key of the field, or "r,g,b" for the colour of a fade.</summary>
        public string Key => _key;

        public Type ValueType => typeof(T);

        public string? EditorKey { get; }

        public bool IsReadOnly => false;

        public bool IsEnabled => true;

        public bool HasMixedValues => false;

        public bool CanResetToDefault => _isClearable && (_property.GetValue(_action) != null || _owner.HasProblem(_action, _property.Key));

        /// <summary>True when the object sets the value itself: the label is then bold.</summary>
        public bool IsOverridden => CanResetToDefault;

        public string? ErrorMessage => _owner._errors.TryGetValue(_key, out string? message) ? message : null;

        public InspectorPropertyMetadata Metadata => InspectorPropertyMetadata.None;

        public IReadOnlyList<CutsceneChoice> Choices => _choices ?? Array.Empty<CutsceneChoice>();

        public T GetValue() => _get();

        public object? GetBoxedValue() => _get();

        public bool TrySetValue(T value) => _owner.Report(_key, _write(value));

        /// <summary>Gives the property no value.</summary>
        public void ResetToDefault()
        {
            if (CanResetToDefault)
            {
                _owner.Report(_key, _owner.WriteValue(_action, _property, null));
            }
        }
    }

    /// <summary>
    /// A role of the cutscene: its name in a text box, validated by Enter or by the loss of the focus, which renames it, and a
    /// button that removes it. The row with no role (<see cref="IsNew"/>) declares a new one with Enter or its button. A
    /// refusal is shown under the row and nothing is written.
    /// </summary>
    internal sealed class RoleRow
    {
        private readonly CutsceneDetailsPanel _owner;
        private readonly int _index;
        private readonly string _committedText;
        private readonly MGStackPanel _element;
        private readonly MGTextBox _textBox;
        private readonly MGButton _button;
        private readonly MGTextBlock _error;
        private readonly CutsceneTextCommitBinding _binding;

        public RoleRow(CutsceneDetailsPanel owner, int index, string name)
        {
            _owner = owner;
            _index = index;
            _committedText = name;

            _textBox = new MGTextBox(owner._window, CharacterLimit: 64)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                HasStableTextFootprint = true,
                AcceptsReturn = false,
                AcceptsTab = false,
                MinWidth = 60,
            };
            _textBox.SetText(name);
            _binding = new CutsceneTextCommitBinding(owner._window, _textBox, OnCommit);

            _button = new MGButton(owner._window, _ => Activate())
            {
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(2, 0, 0, 0),
                PreferredWidth = IsNew ? 44 : ClearSlotWidth,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _button.SetContent(new MGTextBlock(owner._window, IsNew ? "Add" : "x", null, null, false)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });

            var dock = new MGDockPanel(owner._window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            dock.TryAddChild(_button, Dock.Right);
            dock.TryAddChild(_textBox, Dock.Left);

            _error = new MGTextBlock(owner._window, string.Empty, Color.Orange, null, false)
            {
                WrapText = true,
                Visibility = Visibility.Collapsed,
            };

            _element = new MGStackPanel(owner._window, Orientation.Vertical)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Spacing = 2,
            };
            _element.TryAddChild(dock);
            _element.TryAddChild(_error);
        }

        /// <summary>True for the row that declares a new role.</summary>
        public bool IsNew => _index < 0;

        /// <summary>The line to add to the panel.</summary>
        public MGElement Element => _element;

        public MGTextBox TextBox => _textBox;

        public MGButton Button => _button;

        /// <summary>The reason the last write was refused, or empty.</summary>
        public string ErrorText => _error.Text ?? string.Empty;

        public bool HasPendingText => !string.Equals(_textBox.Text ?? string.Empty, _committedText, StringComparison.Ordinal);

        public void Detach() => _binding.Detach();

        /// <summary>Writes a name typed and not validated, for a role that exists.</summary>
        public void Flush()
        {
            if (!IsNew && HasPendingText)
            {
                OnCommit(false);
            }
        }

        /// <summary>What the button does: declares the typed role, or removes this one.</summary>
        public void Activate()
        {
            string? document = _owner._document == null ? "No cutscene is open." : null;
            string? refusal = document ?? (IsNew
                ? _owner._document!.AddRole(_textBox.Text ?? string.Empty)
                : _owner._document!.RemoveRole(_index));
            ShowError(refusal);
        }

        private void OnCommit(bool isEnter)
        {
            if (_owner._document == null)
            {
                return;
            }

            if (IsNew)
            {
                if (isEnter)
                {
                    Activate();
                }

                return;
            }

            if (HasPendingText)
            {
                string? refusal = _owner._document.RenameRole(_index, _textBox.Text ?? string.Empty);
                if (refusal != null)
                {
                    _textBox.SetText(_committedText);
                }

                ShowError(refusal);
            }
        }

        private void ShowError(string? message)
        {
            bool has = !string.IsNullOrEmpty(message);
            _error.SetText(message ?? string.Empty);
            _error.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
