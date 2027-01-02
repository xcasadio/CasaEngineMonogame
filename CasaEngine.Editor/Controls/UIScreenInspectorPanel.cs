using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Styling;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Inspector;
using CasaEngine.EditorServices.ScreenEditor.Selection;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MonoGame.Extended;
using Vector2 = Microsoft.Xna.Framework.Vector2;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Dockable panel that shows and edits the properties of the currently
/// selected <see cref="UIScreenNode"/> via the shared
/// <see cref="UIScreenSelectionService"/>, in one <see cref="MGInspector"/> (ADR-0315): the name, then one property per
/// descriptor of the control type, by category. Every value is written through the <see cref="UICommandStack"/>, which is the
/// editor history of the document; a text typed in a field is validated by Enter or when the field loses the focus, and the
/// edits of a field that keeps the focus are one undo step (the text transaction). The reason a text is refused is the error
/// message of its property. The last category sets the attachment of the element to the world (<c>world_attachments</c>, ADR-0435),
/// which is in the envelope of the screen and not in its XAML.
/// </summary>
public sealed class UIScreenInspectorPanel
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "uiscreen";

    private const string GeneralCategoryId = "general";
    private const string NameKey = "name";
    private const string WorldAttachmentCategoryId = "world_attachment";
    private const string AttachedKey = "world_attachment.attached";

    private readonly MGWindow _window;
    private readonly UIScreenSelectionService _selection;
    private readonly UIPropertyRegistry _registry;
    private readonly InspectorEditorRegistry _editorRegistry = EditorInspectorOptions.CreateEditorRegistry();
    private readonly HashSet<string> _assetEditorKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _errors = new(StringComparer.Ordinal);
    private UICommandStack _commandStack;

    private MGDockPanel _root;
    private MGInspector _inspector;
    private MGTextBlock _statusText;
    private bool _hasDesktopFocusSubscription;

    private UIScreenDocument _document;
    private bool _refreshPending;
    private bool _transactionCheckPending;

    private string _activeTextTransactionKey;
    private UIScreenNode _activeTextTransactionNode;
    private string _activeTextTransactionPropertyName;
    private string _activeTextTransactionInitialValue;
    private string _activeTextTransactionDescription;

    // R-05: track last node to skip full rebuild on same-node re-selection
    private DocumentNodeId? _lastRenderedNodeId;
    private string _lastRenderedControlType;
    private bool _lastRenderedAttached;

    /// <summary>The inspector control, created by <see cref="CreateContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    // ─────────────────────────────────────────────────────────────────────
    //  Events
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>Fired when a property is successfully changed in the document.</summary>
    public event Action<UIScreenDocument> DocumentModified;

    /// <summary>
    /// Fired when a single property is changed.
    /// Args: document, nodeId, propertyName, newSerializedValue.
    /// Use this for the incremental preview update path (R-01).
    /// </summary>
    public event Action<UIScreenDocument, DocumentNodeId, string, string> PropertyModified;

    /// <summary>Fired when the attachment to the world of an element was added, changed or removed.</summary>
    public event Action WorldAttachmentModified;

    // ─────────────────────────────────────────────────────────────────────
    //  Constructor
    // ─────────────────────────────────────────────────────────────────────

    public UIScreenInspectorPanel(MGWindow window, UIScreenSelectionService selection)
        : this(window, selection, UIPropertyRegistry.Default)
    {
    }

    public UIScreenInspectorPanel(MGWindow window, UIScreenSelectionService selection, UIPropertyRegistry registry)
    {
        _window = window;
        _selection = selection;
        _registry = registry;
        _selection.SelectionChanged += OnSelectionChanged;
    }

    /// <summary>
    /// Attaches a command stack so property edits are undoable.
    /// Must be set before <see cref="CreateContent"/> is called, or before
    /// any edits are made.
    /// </summary>
    public void SetCommandStack(UICommandStack commandStack) => _commandStack = commandStack;

    // ─────────────────────────────────────────────────────────────────────
    //  Public API
    // ─────────────────────────────────────────────────────────────────────

    public void SetDocument(UIScreenDocument document)
    {
        // Commit the typed text to the old document while its command stack is still attached.
        _inspector?.CommitPendingEdit();
        FinalizeActiveTextTransaction();
        _document = document;
        ScheduleRefreshInspector();
    }

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _statusText = new MGTextBlock(_window, "No node selected.")
        {
            Margin = new Thickness(8, 6, 8, 4),
            Opacity = EditorThemePalette.SectionLabelOpacity,
            WrapText = true,
        };

        // One inspector for the panel's lifetime, with its own scrolling and search; the tree is rebuilt for each selected node.
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = _editorRegistry,
            Margin = new Thickness(4),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        _root = new MGDockPanel(_window);
        _root.TryAddChild(_statusText, Dock.Top);
        _root.TryAddChild(_inspector, Dock.Top);

        if (!_hasDesktopFocusSubscription && _window.Desktop != null)
        {
            _window.Desktop.FocusedKeyboardHandlerChanged += OnFocusedKeyboardHandlerChanged;
            _hasDesktopFocusSubscription = true;
        }

        if (_refreshPending || _document != null)
        {
            _refreshPending = false;
            RefreshInspector();
        }

        return _root;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Selection → refresh
    // ─────────────────────────────────────────────────────────────────────

    private void OnSelectionChanged(DocumentNodeId? nodeId)
    {
        // The text typed and not validated belongs to the node that was shown: it is written before the tree is replaced.
        _inspector?.CommitPendingEdit();
        FinalizeActiveTextTransaction();
        ScheduleRefreshInspector();
    }

    private void ScheduleRefreshInspector()
    {
        if (_refreshPending)
        {
            return;
        }

        _refreshPending = true;

        if (_root == null)
        {
            return;
        }

        _root.InvokeLater(() =>
        {
            _refreshPending = false;
            RefreshInspector();
        }, 1, MGElement.InvokeLaterPriority.OnEndUpdate);
    }

    private void RefreshInspector()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_document == null || !_selection.SelectedNodeId.HasValue)
        {
            if (_statusText != null)
            {
                _statusText.Text = _document == null ? "No screen loaded." : "No node selected.";
            }

            // Clear cached tracking when there's nothing selected
            _lastRenderedNodeId = null;
            _lastRenderedControlType = null;

            _errors.Clear();
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        var nodeId = _selection.SelectedNodeId.Value;

        // R-05: If the same node is re-selected, just read the values again in place. An attachment added or removed changes the rows.
        if (nodeId == _lastRenderedNodeId && _document.FindNode(nodeId) is { } shownNode && IsAttached(shownNode) == _lastRenderedAttached)
        {
            _inspector.RefreshValues();
            return;
        }

        // Different node (or first load) — full rebuild
        FullRebuildInspector(nodeId);
    }

    private void FullRebuildInspector(DocumentNodeId nodeId)
    {
        _errors.Clear();
        _lastRenderedNodeId = null;
        _lastRenderedControlType = null;

        var node = _document!.FindNode(nodeId);
        if (node == null)
        {
            _inspector.Tree = InspectorTree.Empty;
            if (_statusText != null)
            {
                _statusText.Text = "Node not found.";
            }

            return;
        }

        if (_statusText != null)
        {
            _statusText.Text = string.Empty;
        }

        _lastRenderedNodeId = nodeId;
        _lastRenderedControlType = node.ControlType;
        _lastRenderedAttached = IsAttached(node);

        var builder = new InspectorBuilder();
        var categories = new Dictionary<string, InspectorNodeBuilder>(StringComparer.Ordinal);

        // Name row (special — not a UIScreenPropertyValue but directly on node)
        var general = builder.Category(GeneralCategoryId, "General");
        categories[GeneralCategoryId] = general;
        general.Property(NameKey, CreateNameProperty(node), "Name");

        // Grouped property rows
        foreach (var desc in _registry.GetDescriptors(node.ControlType))
        {
            string categoryId = (desc.Category ?? string.Empty).Trim().ToLowerInvariant().Replace(' ', '_');
            if (categoryId.Length == 0)
            {
                categoryId = GeneralCategoryId;
            }

            if (!categories.TryGetValue(categoryId, out var category))
            {
                category = builder.Category(categoryId, desc.Category);
                categories[categoryId] = category;
            }

            AddPropertyRows(category, node, desc);
        }

        AddWorldAttachmentRows(builder.Category(WorldAttachmentCategoryId, "World attachment"), node);

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Properties
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>The reason the last write of <paramref name="key"/> was refused, or null: the error message of its row.</summary>
    private string ErrorOf(string key) => _errors.TryGetValue(key, out string message) ? message : null;

    /// <summary>Keeps or forgets the reason of a refusal and shows the change. Returns whether the write was accepted.</summary>
    private bool Report(string key, string error)
    {
        bool hadError = _errors.ContainsKey(key);
        if (string.IsNullOrEmpty(error))
        {
            _errors.Remove(key);
        }
        else
        {
            _errors[key] = error;
        }

        if (hadError || !string.IsNullOrEmpty(error))
        {
            _inspector?.RefreshValues();
        }

        return string.IsNullOrEmpty(error);
    }

    private InspectorProperty<string> CreateNameProperty(UIScreenNode node)
    {
        return new InspectorProperty<string>(
            () => node.Name ?? string.Empty,
            text =>
            {
                var newName = text?.Trim();
                if (!string.Equals(node.Name, newName, StringComparison.Ordinal))
                {
                    if (FindReasonToKeepName(node, newName) is { } reason)
                    {
                        return Report(NameKey, reason);
                    }

                    ApplyNodeNameChange(node, string.IsNullOrEmpty(newName) ? null : newName);
                }

                return Report(NameKey, null);
            })
            .WithErrorMessage(() => ErrorOf(NameKey));
    }

    // ─────────────────────────────────────────────────────────────────────
    //  World attachment (world_attachments, ADR-0435)
    // ─────────────────────────────────────────────────────────────────────

    private bool IsAttached(UIScreenNode node) => _document?.FindWorldAttachment(node) != null;

    /// <summary>
    /// Why the node cannot take <paramref name="newName"/>, or null. An attachment knows its node by its name: an attached node
    /// needs one of its own, and another node cannot take the name of an attached one, which could give it the attachment. An
    /// entry no node has is free to take: that is how it is given an element again.
    /// </summary>
    private string FindReasonToKeepName(UIScreenNode node, string newName)
    {
        if (!IsAttached(node))
        {
            return !string.IsNullOrEmpty(newName) && _document?.FindFirstNamed(newName) != null && _document.WorldAttachments.Any(attachment => attachment.Element == newName)
                ? $"'{newName}' is already an element of world_attachments: choose another name, or this element would take that attachment."
                : null;
        }

        if (string.IsNullOrEmpty(newName))
        {
            return "An element attached to the world needs a name.";
        }

        return FindReasonNotToName(node, newName);
    }

    /// <summary>Why an attachment to <paramref name="name"/> would not be the one of <paramref name="node"/>, or null.</summary>
    private string FindReasonNotToName(UIScreenNode node, string name)
    {
        var other = _document.FindFirstNamed(name);
        bool isTaken = other != null && !ReferenceEquals(other, node);
        for (int i = 0; !isTaken && i < _document.WorldAttachments.Count; i++)
        {
            isTaken = _document.WorldAttachments[i].Element == name;
        }

        return isTaken ? $"'{name}' already names another element or attachment: an attached element needs a name of its own." : null;
    }

    private void AddWorldAttachmentRows(InspectorNodeBuilder category, UIScreenNode node)
    {
        category.Property(
            AttachedKey,
            new InspectorProperty<bool>(() => IsAttached(node), isAttached => Report(AttachedKey, SetAttached(node, isAttached)))
                .WithErrorMessage(() => ErrorOf(AttachedKey)),
            "Can be attached");

        if (!IsAttached(node))
        {
            return;
        }

        var unit = new InspectorPropertyMetadata { Minimum = 0d, Maximum = 1d, Step = 0.05 };
        var pixels = new InspectorPropertyMetadata { Step = 1d };
        AddAttachmentRow(category, node, "pivot", "Pivot", static data => data.Settings.Pivot,
            static (data, value) => data.Settings = data.Settings with { Pivot = value }, FindUnitError, unit);
        AddAttachmentRow(category, node, "offset", "Offset", static data => data.Settings.Offset,
            static (data, value) => data.Settings = data.Settings with { Offset = value }, FindPairError, pixels);
        AddAttachmentRow(category, node, "bounds", "Bounds", static data => data.Settings.BoundsMode,
            static (data, value) => data.Settings = data.Settings with { BoundsMode = value });
        AddMarginRow(category, node, "left", "Margin left", static margins => margins.Left, static (margins, value) => margins with { Left = value });
        AddMarginRow(category, node, "top", "Margin top", static margins => margins.Top, static (margins, value) => margins with { Top = value });
        AddMarginRow(category, node, "right", "Margin right", static margins => margins.Right, static (margins, value) => margins with { Right = value });
        AddMarginRow(category, node, "bottom", "Margin bottom", static margins => margins.Bottom, static (margins, value) => margins with { Bottom = value });
        AddAttachmentRow(category, node, "when_target_lost", "When target lost", static data => data.Settings.WhenTargetLost,
            static (data, value) => data.Settings = data.Settings with { WhenTargetLost = value });
        AddAttachmentRow(category, node, "preview_point", "Preview point", static data => data.PreviewPoint,
            static (data, value) => data.PreviewPoint = value, FindUnitError, unit);
    }

    private void AddMarginRow(InspectorNodeBuilder category, UIScreenNode node, string id, string label,
        Func<UIWorldAttachmentMargins, float> get, Func<UIWorldAttachmentMargins, float, UIWorldAttachmentMargins> with)
        => AddAttachmentRow(category, node, "margin_" + id, label, data => get(data.Settings.Margins),
            (data, value) => data.Settings = data.Settings with { Margins = with(data.Settings.Margins, value) },
            FindMarginError, new InspectorPropertyMetadata { Minimum = 0d, Step = 1d },
            // The margins are taken off the window by the bounds, which None does not have.
            data => data.Settings.BoundsMode != UIWorldAttachmentBoundsMode.None);

    /// <summary>One value of the attachment of <paramref name="node"/>: each change is a command of its own.</summary>
    private void AddAttachmentRow<T>(InspectorNodeBuilder category, UIScreenNode node, string id, string label,
        Func<UIScreenWorldAttachmentData, T> get, Action<UIScreenWorldAttachmentData, T> set, Func<T, string> findError = null,
        InspectorPropertyMetadata metadata = null, Func<UIScreenWorldAttachmentData, bool> isEnabled = null)
    {
        string key = $"{WorldAttachmentCategoryId}.{id}";
        // Between an undo that removes the attachment and the rebuild of the rows, a row shows the default values.
        var property = new InspectorProperty<T>(
                () => get(_document?.FindWorldAttachment(node) ?? DefaultAttachment),
                value =>
                {
                    if (_document?.FindWorldAttachment(node) is not { } current)
                    {
                        return false;
                    }

                    string error = findError?.Invoke(value);
                    if (error == null && !EqualityComparer<T>.Default.Equals(get(current), value))
                    {
                        var changed = current.Clone();
                        set(changed, value);
                        ApplyWorldAttachment(node, changed, $"Edit world attachment: {label}");
                    }

                    return Report(key, error);
                })
            .WithDefaultValue(get(DefaultAttachment))
            .WithErrorMessage(() => ErrorOf(key));
        if (metadata != null)
        {
            property = property.WithMetadata(metadata);
        }

        if (isEnabled != null)
        {
            property = property.WithIsEnabled(() => isEnabled(_document?.FindWorldAttachment(node) ?? DefaultAttachment));
        }

        category.Property(key, property, label);
    }

    private static UIScreenWorldAttachmentData DefaultAttachment { get; } = new();

    private static string FindUnitError(Vector2 value) => value is { X: >= 0f and <= 1f, Y: >= 0f and <= 1f } ? null : "Must be from 0 to 1.";

    private static string FindPairError(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) ? null : "Must be a number.";

    private static string FindMarginError(float value) => float.IsFinite(value) && value >= 0f ? null : "Must be zero or more.";

    /// <summary>Adds or removes the attachment of <paramref name="node"/>. Returns the reason of a refusal, or null.</summary>
    private string SetAttached(UIScreenNode node, bool isAttached)
    {
        if (isAttached == IsAttached(node) || _document == null)
        {
            return null;
        }

        if (!isAttached)
        {
            ApplyWorldAttachment(node, null, "Remove world attachment");
            return null;
        }

        if (string.IsNullOrEmpty(node.Name))
        {
            return "Give the element a name first.";
        }

        if (ReferenceEquals(node, _document.Root))
        {
            return "The root of the screen cannot be attached: attach an element inside it.";
        }

        if (FindReasonNotToName(node, node.Name) is { } reason)
        {
            return reason;
        }

        ApplyWorldAttachment(node, new UIScreenWorldAttachmentData(), "Add world attachment");
        return null;
    }

    private void ApplyWorldAttachment(UIScreenNode node, UIScreenWorldAttachmentData attachment, string description)
    {
        FinalizeActiveTextTransaction();
        var command = new SetWorldAttachmentCommand(_document, node.Name, attachment, description);
        if (_commandStack != null)
        {
            _commandStack.Execute(command);
        }
        else
        {
            command.Execute();
        }

        ScheduleRefreshInspector();
        WorldAttachmentModified?.Invoke();
    }

    private void AddPropertyRows(InspectorNodeBuilder category, UIScreenNode node, UIPropertyDescriptor desc)
    {
        string CurrentValue() => node.Properties.TryGetValue(desc.Name, out var prop)
            ? prop.EffectiveSerializedValue ?? string.Empty
            : desc.DefaultSerializedValue ?? string.Empty;

        if (!desc.IsEditable)
        {
            category.Property(desc.Name, new InspectorProperty<string>(CurrentValue), desc.DisplayName);
            return;
        }

        // Boolean → checkbox
        if (desc.ValueType == typeof(bool) || desc.ValueType == typeof(bool?))
        {
            category.Property(
                desc.Name,
                new InspectorProperty<bool>(
                    () => string.Equals(CurrentValue(), "True", StringComparison.OrdinalIgnoreCase),
                    isChecked =>
                    {
                        ApplyBooleanChange(node, desc, isChecked ? "True" : "False");
                        return Report(desc.Name, null);
                    })
                    .WithErrorMessage(() => ErrorOf(desc.Name)),
                desc.DisplayName);
            return;
        }

        // All other types → text with validation
        category.Property(
            desc.Name,
            new InspectorProperty<string>(
                CurrentValue,
                raw =>
                {
                    raw ??= string.Empty;
                    // A decimal typed with a comma is written with a point: the screen file is read with the invariant culture.
                    if (desc.ValueType == typeof(float) || desc.ValueType == typeof(float?))
                    {
                        raw = EditorNumberText.WithDecimalPoint(raw.Trim());
                    }

                    var error = Validate(raw, desc.ValueType);
                    if (error == null)
                    {
                        var serialized = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
                        ApplyPropertyChange(node, desc, serialized);
                    }

                    return Report(desc.Name, error);
                })
                .WithErrorMessage(() => ErrorOf(desc.Name)),
            desc.DisplayName);

        // An asset reference also offers a picker that writes the id of the asset; the text above stays editable for a name or a binding.
        if (desc.IsAssetReference)
        {
            category.Property(
                desc.Name + ".asset",
                new InspectorProperty<Guid>(
                    () => ResolveAssetId(CurrentValue()),
                    assetId =>
                    {
                        // Picking an asset ends the text being typed: it is its own undo step (ADR-0038, "Images are named by asset").
                        FinalizeActiveTextTransaction();
                        ApplyDiscretePropertyChange(node, desc, assetId.ToString("D"));
                        return Report(desc.Name, null);
                    })
                    .WithEditorKey(GetAssetEditorKey(desc)),
                desc.DisplayName + " asset");
        }
    }

    /// <summary>The key of the asset editor limited to the asset types of <paramref name="desc"/>, registered the first time it is needed.</summary>
    private string GetAssetEditorKey(UIPropertyDescriptor desc)
    {
        string key = "uiscreen-asset:" + string.Join(",", desc.AssetTypes!);
        if (_assetEditorKeys.Add(key))
        {
            _editorRegistry.Register<Guid>(key, window =>
            {
                var editor = new EditorAssetValueEditor(window);
                editor.Selector.Filter = desc.AcceptsAsset;
                return editor;
            });
        }

        return key;
    }

    /// <summary>The id of the catalogue asset <paramref name="value"/> designates, read the way the UI asset provider
    /// reads an image name (an id, otherwise an asset name), or <see cref="Guid.Empty"/> when it designates none:
    /// empty, a binding, or an unknown name.</summary>
    private static Guid ResolveAssetId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Guid.Empty;
        }

        var trimmed = value.Trim();
        if (Guid.TryParse(trimmed, out var assetId))
        {
            return assetId;
        }

        return AssetCatalog.Get(trimmed)?.Id ?? Guid.Empty;
    }

    /// <summary>Applies a flag as a single command, outside any text-typing transaction.</summary>
    private void ApplyBooleanChange(UIScreenNode node, UIPropertyDescriptor desc, string serialized)
    {
        if (_commandStack != null)
        {
            _commandStack.Execute(new SetPropertyCommand(node, desc.Name, serialized));
        }
        else
        {
            node.SetProperty(desc.Name, serialized);
        }

        if (_document != null)
        {
            PropertyModified?.Invoke(_document, node.Id, desc.Name, serialized);
        }
    }

    /// <summary>Applies one value change as a single command, outside any text-typing transaction.</summary>
    private void ApplyDiscretePropertyChange(UIScreenNode node, UIPropertyDescriptor descriptor, string serializedValue)
    {
        string currentValue = node.Properties.TryGetValue(descriptor.Name, out var property)
            ? property.EffectiveSerializedValue
            : null;
        if (string.Equals(currentValue, serializedValue, StringComparison.Ordinal))
        {
            return;
        }

        if (_commandStack != null)
        {
            _commandStack.Execute(new SetPropertyCommand(node, descriptor.Name, serializedValue));
        }
        else
        {
            node.SetProperty(descriptor.Name, serializedValue);
        }

        if (_document != null)
        {
            PropertyModified?.Invoke(_document, node.Id, descriptor.Name, serializedValue);
        }
    }

    private void ApplyNodeNameChange(UIScreenNode node, string newName)
    {
        if (_commandStack != null)
        {
            EnsureTextTransaction(NameKey, node, propertyName: null, node.Name, "Rename UI node");
            _commandStack.Execute(new RenameNodeCommand(node, newName, _document));
            return;
        }

        new RenameNodeCommand(node, newName, _document).Execute();
        if (_document != null)
        {
            DocumentModified?.Invoke(_document);
        }
    }

    private void ApplyPropertyChange(UIScreenNode node, UIPropertyDescriptor descriptor, string serializedValue)
    {
        string currentValue = node.Properties.TryGetValue(descriptor.Name, out var property)
            ? property.EffectiveSerializedValue
            : null;
        if (string.Equals(currentValue, serializedValue, StringComparison.Ordinal))
        {
            return;
        }

        if (_commandStack != null)
        {
            EnsureTextTransaction(descriptor.Name, node, descriptor.Name, currentValue, $"Edit {descriptor.DisplayName}");
            _commandStack.Execute(new SetPropertyCommand(node, descriptor.Name, serializedValue));
        }
        else
        {
            node.SetProperty(descriptor.Name, serializedValue);
        }

        if (_document != null)
        {
            PropertyModified?.Invoke(_document, node.Id, descriptor.Name, serializedValue);
        }
    }

    /// <summary>Opens the text transaction of a field: the validations of that field, while it keeps the focus, are one undo step.</summary>
    private void EnsureTextTransaction(string key, UIScreenNode node, string propertyName, string initialValue, string description)
    {
        if (_commandStack == null)
        {
            return;
        }

        if (string.Equals(_activeTextTransactionKey, key, StringComparison.Ordinal) && ReferenceEquals(_activeTextTransactionNode, node))
        {
            return;
        }

        FinalizeActiveTextTransaction();
        _commandStack.BeginTransaction(description);
        _activeTextTransactionKey = key;
        _activeTextTransactionNode = node;
        _activeTextTransactionPropertyName = propertyName;
        _activeTextTransactionInitialValue = initialValue;
        _activeTextTransactionDescription = description;
    }

    private void FinalizeActiveTextTransaction()
    {
        if (_commandStack == null || _activeTextTransactionKey == null)
        {
            ClearTextTransaction();
            return;
        }

        if (!_commandStack.IsTransactionOpen)
        {
            ClearTextTransaction();
            return;
        }

        string currentValue = GetCurrentTransactionValue();
        bool hasChanged = !string.Equals(currentValue, _activeTextTransactionInitialValue, StringComparison.Ordinal);

        if (hasChanged)
        {
            _commandStack.CommitTransaction(_activeTextTransactionDescription);
            if (_document != null && _activeTextTransactionPropertyName == null)
            {
                DocumentModified?.Invoke(_document);
            }
        }
        else
        {
            _commandStack.CancelTransaction();
            if (_document != null && _activeTextTransactionPropertyName != null && _activeTextTransactionNode != null)
            {
                PropertyModified?.Invoke(_document, _activeTextTransactionNode.Id, _activeTextTransactionPropertyName, _activeTextTransactionInitialValue);
            }
        }

        ClearTextTransaction();
    }

    private string GetCurrentTransactionValue()
    {
        if (_activeTextTransactionNode == null)
        {
            return null;
        }

        if (_activeTextTransactionPropertyName == null)
        {
            return _activeTextTransactionNode.Name;
        }

        return _activeTextTransactionNode.Properties.TryGetValue(_activeTextTransactionPropertyName, out var property)
            ? property.EffectiveSerializedValue
            : null;
    }

    private void ClearTextTransaction()
    {
        _activeTextTransactionKey = null;
        _activeTextTransactionNode = null;
        _activeTextTransactionPropertyName = null;
        _activeTextTransactionInitialValue = null;
        _activeTextTransactionDescription = null;
    }

    /// <summary>
    /// The keyboard focus moved: the text being typed is over, so the text transaction ends. This runs after the event, since the
    /// field that lost the focus validates its text on the same event and that validation belongs to the transaction.
    /// </summary>
    private void OnFocusedKeyboardHandlerChanged(object sender, MGUI.Shared.Helpers.EventArgs<MGElement> e)
    {
        if (_activeTextTransactionKey == null || _transactionCheckPending || _root == null)
        {
            return;
        }

        _transactionCheckPending = true;
        _root.InvokeLater(() =>
        {
            _transactionCheckPending = false;
            FinalizeActiveTextTransaction();
        }, 1, MGElement.InvokeLaterPriority.OnEndUpdate);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Validation
    // ─────────────────────────────────────────────────────────────────────

    private static string Validate(string value, Type type)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            // Empty is always valid (means "use default")
            return null;
        }

        var trimmed = value.Trim();

        if (type == typeof(int) || type == typeof(int?))
        {
            return int.TryParse(trimmed, out _) ? null : "Must be an integer.";
        }

        if (type == typeof(float) || type == typeof(float?))
        {
            return float.TryParse(trimmed, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out _)
                    ? null
                    : "Must be a number.";
        }

        if (type == typeof(bool) || type == typeof(bool?))
        {
            return string.Equals(trimmed, "True", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "False", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : "Must be True or False.";
        }

        return null;
    }
}
