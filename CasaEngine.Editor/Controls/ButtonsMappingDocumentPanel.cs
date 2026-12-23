using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.Input;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Input;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Input;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using MGUI.Shared.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Thickness = MonoGame.Extended.Thickness;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Document for a <c>.buttonsMapping</c> asset (ADR-0400): its input sequences and the actions of its four directions, which can
/// be edited, and its actions, which are only shown. The whole document is in the tab: there is nothing to preview, a sequence is
/// tried in Play. The edits are the ones of <see cref="ButtonsMappingDocument"/>, each one an entry of the editor history.
/// </summary>
internal sealed class ButtonsMappingDocumentPanel
{
    /// <summary>Key of the inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "buttonsmapping";

    private const string ActionEditorKey = "action";
    private const string DegreesEditorKey = "degrees";
    private const int MaxShownProblems = 5;

    private static readonly int[] DegreesChoices = Enumerable
        .Range(InputSequenceValidator.MinDegrees / InputSequenceValidator.DegreesStep, (InputSequenceValidator.MaxDegrees - InputSequenceValidator.MinDegrees) / InputSequenceValidator.DegreesStep + 1)
        .Select(eighths => eighths * InputSequenceValidator.DegreesStep)
        .ToArray();

    private static readonly InspectorPropertyMetadata SecondsRange = new() { Minimum = 0.01, Maximum = InputSequenceValidator.MaxSeconds, Step = 0.05 };
    private static readonly InspectorPropertyMetadata CountRange = new() { Minimum = InputSequenceValidator.MinCount, Maximum = InputSequenceValidator.MaxCount, Step = 1 };

    private readonly MGWindow _window;
    private readonly DocumentInspectorHistory _history;

    private MGElement _content;
    private MGTextBlock _sourceText;
    private MGTextBlock _problemsText;
    private MGTextBlock _statusText;
    private MGInspector _inspector;

    private ButtonsMappingDocument _document;
    private string _loadedRelativePath;
    private string _statusMessage = string.Empty;
    private bool _isDirty;

    public ButtonsMappingDocumentPanel(MGWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        _window = window;
        _history = new DocumentInspectorHistory(EditorHistoryContextKind.ButtonsMapping, OnDocumentChanged);
    }

    public ButtonsMappingDocument Document => _document;

    public string LoadedRelativePath => _loadedRelativePath;

    /// <summary>True after an edit that no history holds.</summary>
    public bool IsDirty => _isDirty;

    /// <summary>True when the document is modified: its history says so, or an edit that no history holds marked the panel.</summary>
    public bool IsModified => _isDirty || _history.IsModified;

    /// <summary>Text of the status line.</summary>
    public string StatusMessage => _statusMessage;

    /// <summary>The problems as the panel shows them; empty when there is none.</summary>
    internal string ProblemsMessage => _problemsText?.Text ?? string.Empty;

    /// <summary>The inspector control, created by <see cref="CreateContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    public event Action<ButtonsMappingDocumentPanel> DirtyStateChanged;

    /// <summary>Gives the panel the id of its history context (the id of its tab), so that an edit can be undone.</summary>
    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _history.ContextId = historyContextId;
    }

    public static bool TryLoadAsset(string fullPath, out ButtonsMappingDocument document, out string error)
    {
        document = null;
        if (!File.Exists(fullPath)
            || !Path.GetExtension(fullPath).Equals(Constants.FileNameExtensions.ButtonsMapping, StringComparison.OrdinalIgnoreCase))
        {
            error = $"'{fullPath}' is not a {Constants.FileNameExtensions.ButtonsMapping} file.";
            return false;
        }

        return ButtonsMappingDocument.TryLoad(fullPath, out document, out error);
    }

    /// <summary>Builds the content of the tab on first call; returns the same element afterwards.</summary>
    public MGElement CreateContent()
    {
        if (_content != null)
        {
            return _content;
        }

        _sourceText = CreateText(new Thickness(8, 6, 8, 4), 0.8f);
        _statusText = CreateText(new Thickness(8, 0, 8, 4), 0.7f);
        _problemsText = CreateText(new Thickness(8, 0, 8, 8), 1f, Color.Orange);

        var toolbar = CreateRow(
            CreateButton("Save", () => TrySaveLoadedAsset(out _)),
            CreateButton("Reload", () => ReloadFromDisk()),
            CreateButton("Add sequence", AddSequence));
        toolbar.Margin = new Thickness(8, 0, 8, 8);

        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<string>(ActionEditorKey, window => new TextChoiceValueEditor(window, () => _document?.ActionNames ?? Array.Empty<string>()));
        registry.Register<int>(DegreesEditorKey, window => new IntChoiceValueEditor(window, DegreesChoices));
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = registry,
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        var root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        root.TryAddChild(_sourceText, Dock.Top);
        root.TryAddChild(toolbar, Dock.Top);
        root.TryAddChild(_statusText, Dock.Top);
        root.TryAddChild(_problemsText, Dock.Top);
        root.TryAddChild(_inspector, Dock.Top);
        _content = root;

        RefreshInspector();
        return _content;
    }

    public void LoadAsset(ButtonsMappingDocument document, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        // Text typed but not committed yet belongs to the document it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _document = document;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        SetDirty(false);
        _history.ClearAndMarkSaved();
        RefreshInspector();
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out ButtonsMappingDocument document, out string error))
        {
            SetStatus(error);
            return false;
        }

        LoadAsset(document, fullPath);
        SetStatus($"Reloaded {_loadedRelativePath}");
        return true;
    }

    /// <summary>Saves the document; refused while it has a problem.</summary>
    public bool TrySaveLoadedAsset(out string errorMessage)
    {
        if (_document == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No buttons mapping is loaded.";
            return false;
        }

        _inspector?.CommitPendingEdit();
        if (!_document.TrySave(_loadedRelativePath, out errorMessage))
        {
            errorMessage = $"Cannot save {_loadedRelativePath}: {errorMessage}";
            SetStatus(errorMessage);
            return false;
        }

        SetDirty(false);
        _history.MarkSaved();
        SetStatus($"Saved {_loadedRelativePath}");
        return true;
    }

    /// <summary>Adds a sequence and unfolds it.</summary>
    public void AddSequence()
    {
        if (_document == null)
        {
            return;
        }

        _inspector?.CommitPendingEdit();
        _inspector?.ExpansionStore?.SetIsExpanded($"sequences/sequence{_document.Sequences.Count}", true);
        Edit("Add sequence", document => document.AddSequence(), rebuildInspector: true);
    }

    /// <summary>Runs an edit as one entry of the editor history; nothing is recorded when it changes nothing.</summary>
    internal bool Edit(string label, Action<ButtonsMappingDocument> edit, bool rebuildInspector)
    {
        ButtonsMappingDocument document = _document;
        var outcome = _history.ApplySnapshot(
            label, () => edit(document), document.Capture, document.Restore, EqualityComparer<ButtonsMappingDocument.Snapshot>.Default, rebuildInspector);
        if (outcome == DocumentChangeOutcome.Untracked)
        {
            SetDirty(true);
        }

        return true;
    }

    private void OnDocumentChanged(bool rebuildInspector)
    {
        if (rebuildInspector)
        {
            RefreshInspector();
        }

        RefreshProblems();
        // The status line holds the result of the last save or reload, which no longer describes the document. The title of the tab
        // says whether it is modified.
        SetStatus(string.Empty);
    }

    private void RefreshInspector()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_document == null)
        {
            _sourceText.Text = "No buttons mapping loaded.";
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        _sourceText.Text = FTTokenizer.EscapeMarkdown(_loadedRelativePath ?? string.Empty);
        RefreshProblems();

        var builder = new InspectorBuilder();
        var sequences = builder.Category("sequences", "Input sequences");
        if (_document.Sequences.Count == 0)
        {
            sequences.Header("none", "This mapping has no input sequence.");
        }

        for (int i = 0; i < _document.Sequences.Count; i++)
        {
            BuildSequence(sequences, i);
        }

        BuildDirections(builder.Category("directions", "Directions (for rotations)"));

        var actions = builder.Category("actions", "Actions (read-only)");
        for (int i = 0; i < _document.Mapping.Buttons.Count; i++)
        {
            string bindings = Describe(_document.Mapping.Buttons[i]);
            actions.Property($"action{i}", new InspectorProperty<string>(() => bindings), _document.Mapping.Buttons[i].Name);
        }

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    private void BuildSequence(InspectorNodeBuilder sequences, int index)
    {
        InputSequence sequence = _document.Sequences[index];
        var group = sequences.Group($"sequence{index}", $"{sequence.Name}: {string.Join(", ", sequence.Steps.Select(Describe))}", isExpandedByDefault: false);
        group.Property(
            "name",
            new InspectorProperty<string>(
                () => index < _document.Sequences.Count ? _document.Sequences[index].Name : string.Empty,
                value => Edit("sequence name", document => document.RenameSequence(index, value), rebuildInspector: true)),
            "Name",
            "The name the game reads, as the name of an action.");

        for (int i = 0; i < sequence.Steps.Count; i++)
        {
            BuildStep(group, index, i);
        }

        group.CustomRow("buttons", CreateRow(
            CreateButton("Add step", () => EditStructure("Add step", document => document.AddStep(index))),
            CreateButton("Move up", () => EditStructure("sequence order", document => document.MoveSequence(index, -1))),
            CreateButton("Move down", () => EditStructure("sequence order", document => document.MoveSequence(index, 1))),
            CreateButton("Remove sequence", () => EditStructure("Remove sequence", document => document.RemoveSequence(index)))));
    }

    private void BuildStep(InspectorNodeBuilder sequence, int sequenceIndex, int index)
    {
        InputSequenceStep step = _document.Sequences[sequenceIndex].Steps[index];
        var group = sequence.Group($"step{index}", $"Step {index + 1}");
        group.Property(
            "kind",
            new InspectorProperty<InputSequenceStepKind>(
                () => StepAt(sequenceIndex, index)?.Kind ?? default,
                value => Edit("step kind", document => document.SetStepKind(sequenceIndex, index, value), rebuildInspector: true)),
            "Kind",
            "Repeated presses and a rotation can only be the first step.");

        if (step.Kind == InputSequenceStepKind.Rotation)
        {
            group.Property("sense", StepProperty(sequenceIndex, index, "sense", s => s.Sense, (s, value) => s with { Sense = value }, rebuild: true), "Sense");
            group.Property("degrees", StepProperty(sequenceIndex, index, "angle", s => s.Degrees ?? 0, (s, value) => s with { Degrees = value }, rebuild: true).WithEditorKey(DegreesEditorKey), "Angle (degrees)");
        }
        else
        {
            group.Property("press", StepProperty(sequenceIndex, index, "action", s => s.Action, (s, value) => s with { Action = value }, rebuild: true).WithEditorKey(ActionEditorKey), "Action");
        }

        if (step.Kind == InputSequenceStepKind.RepeatedPress)
        {
            group.Property("count", StepProperty(sequenceIndex, index, "count", s => s.Count ?? 0, (s, value) => s with { Count = value }, rebuild: true).WithMetadata(CountRange), "Presses");
        }

        if (step.Kind != InputSequenceStepKind.Press)
        {
            group.Property("duration", SecondsProperty(sequenceIndex, index, "duration", s => s.Duration, (s, value) => s with { Duration = value }), "Duration (s)", "The longest time from the first to the last press, or for the whole angle.");
        }

        if (index > 0)
        {
            group.Property("within", SecondsProperty(sequenceIndex, index, "delay", s => s.Within, (s, value) => s with { Within = value }), "Within (s)", "The longest time since the step before.");
        }

        group.CustomRow("buttons", CreateRow(
            CreateButton("Move up", () => EditStructure("step order", document => document.MoveStep(sequenceIndex, index, -1))),
            CreateButton("Move down", () => EditStructure("step order", document => document.MoveStep(sequenceIndex, index, 1))),
            CreateButton("Remove step", () => EditStructure("Remove step", document => document.RemoveStep(sequenceIndex, index)))));
    }

    private void BuildDirections(InspectorNodeBuilder category)
    {
        category.Property(
            "enabled",
            new InspectorProperty<bool>(
                () => _document.Directions != null,
                value => Edit("directions", document => document.SetHasDirections(value), rebuildInspector: true)),
            "Has directions",
            "A rotation turns these four actions.");
        if (_document.Directions == null)
        {
            return;
        }

        category.Property("up", DirectionProperty(d => d.Up, (d, value) => d with { Up = value }), "Up");
        category.Property("down", DirectionProperty(d => d.Down, (d, value) => d with { Down = value }), "Down");
        category.Property("left", DirectionProperty(d => d.Left, (d, value) => d with { Left = value }), "Left");
        category.Property("right", DirectionProperty(d => d.Right, (d, value) => d with { Right = value }), "Right");
    }

    private InspectorProperty<string> DirectionProperty(Func<InputDirections, string> read, Func<InputDirections, string, InputDirections> write)
        => new InspectorProperty<string>(
                () => _document.Directions is { } directions ? read(directions) : string.Empty,
                value => Edit("directions", document => document.EditDirections(directions => write(directions, value)), rebuildInspector: false))
            .WithEditorKey(ActionEditorKey);

    private InspectorProperty<T> StepProperty<T>(int sequence, int step, string label, Func<InputSequenceStep, T> read, Func<InputSequenceStep, T, InputSequenceStep> write, bool rebuild)
        => new(
            () => StepAt(sequence, step) is { } value ? read(value) : default,
            value => Edit($"step {label}", document => document.EditStep(sequence, step, current => write(current, value)), rebuild));

    private InspectorProperty<float> SecondsProperty(int sequence, int step, string label, Func<InputSequenceStep, float?> read, Func<InputSequenceStep, float, InputSequenceStep> write)
        => StepProperty(sequence, step, label, s => read(s) ?? 0f, (s, value) => write(s, MathF.Round(value, 4)), rebuild: false).WithMetadata(SecondsRange);

    // A row can be read once more after an edit removed what it shows, before the tree is replaced.
    private InputSequenceStep StepAt(int sequence, int step)
        => sequence < _document.Sequences.Count && step < _document.Sequences[sequence].Steps.Count ? _document.Sequences[sequence].Steps[step] : null;

    // Text typed in a row is committed first: the button may move or remove that row.
    private void EditStructure(string label, Action<ButtonsMappingDocument> edit)
    {
        _inspector.CommitPendingEdit();
        Edit(label, edit, rebuildInspector: true);
    }

    private static string Describe(InputSequenceStep step) => step.Kind switch
    {
        InputSequenceStepKind.RepeatedPress => $"{step.Action} x{step.Count}",
        InputSequenceStepKind.Rotation => $"{(step.Sense == InputRotationSense.Clockwise ? "clockwise" : "counterclockwise")} {step.Degrees}",
        _ => step.Action,
    };

    private static string Describe(InputMapping action)
    {
        var bindings = new List<string>();
        if (action.ButtonBehavior == ButtonBehaviors.AnalogInput)
        {
            bindings.Add(action.AnalogAxis.ToString());
        }
        else
        {
            bindings.Add(Describe(action.KeyButton));
            bindings.Add(Describe(action.AlternativeKeyButton));
        }

        foreach (InputBinding binding in action.AdditionalBindings)
        {
            bindings.Add(binding.IsHalfAxis ? $"{binding.AnalogAxis}{(binding.Invert ? "-" : "+")}" : Describe(binding.KeyButton));
        }

        return string.Join(", ", bindings.Where(binding => binding.Length > 0));
    }

    private static string Describe(KeyButton input) => input.InputDevice switch
    {
        InputDevices.Keyboard when input.Key != Keys.None => $"key {input.Key}",
        InputDevices.GamePad when input.GamePadButton != 0 => $"pad {input.GamePadButton}",
        InputDevices.Mouse => $"mouse {input.MouseButton}",
        InputDevices.AnyKey => "any key",
        _ => string.Empty,
    };

    private void RefreshProblems()
    {
        if (_problemsText == null)
        {
            return;
        }

        IReadOnlyList<InputSequenceProblem> problems = _document?.Problems ?? Array.Empty<InputSequenceProblem>();
        _problemsText.Visibility = problems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        string text = string.Join("\n", problems.Take(MaxShownProblems).Select(problem => problem.Message));
        if (problems.Count > MaxShownProblems)
        {
            text += $"\nand {problems.Count - MaxShownProblems} more.";
        }

        _problemsText.Text = problems.Count > 0 ? FTTokenizer.EscapeMarkdown("The game would refuse this file:\n" + text) : string.Empty;
    }

    private MGTextBlock CreateText(Thickness margin, float opacity, Color? color = null) => new(_window, string.Empty, color)
    {
        Margin = margin,
        Opacity = opacity,
        WrapText = true,
    };

    private MGStackPanel CreateRow(params MGButton[] buttons)
    {
        var row = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        foreach (MGButton button in buttons)
        {
            row.TryAddChild(button);
        }

        return row;
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick());
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private void SetDirty(bool isDirty)
    {
        if (_isDirty != isDirty)
        {
            _isDirty = isDirty;
            DirtyStateChanged?.Invoke(this);
        }
    }

    private void SetStatus(string status)
    {
        _statusMessage = status ?? string.Empty;
        if (_statusText != null)
        {
            _statusText.Text = FTTokenizer.EscapeMarkdown(_statusMessage);
        }
    }
}
