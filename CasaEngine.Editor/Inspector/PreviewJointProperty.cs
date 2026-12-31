#nullable enable

using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.Cutscenes;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// A bone chosen among the joints of a skeleton (ADR-0381 D5, D6): "(none)", then each joint under its label ("name", or
/// "name (point)" for a node without skin), written as its name alone. A stored name the skeleton lacks is shown marked
/// "(missing)" and kept.
/// </summary>
internal sealed class PreviewJointProperty : IInspectorProperty<CutsceneChoice>, ICutsceneChoiceSource
{
    /// <summary>Editor key of the drop-down: register a <see cref="CutsceneChoiceValueEditor"/> under it.</summary>
    internal const string JointEditorKey = "preview-joint";

    private const string NoneLabel = "(none)";
    private readonly List<CutsceneChoice> _choices;
    private readonly Func<string?> _read;
    private readonly Action<string?> _write;
    private readonly Func<string?>? _errorMessage;
    private string? _missingName;
    private CutsceneChoice _missingChoice;

    public PreviewJointProperty(IReadOnlyList<PreviewJoint> joints, Func<string?> read, Action<string?> write, Func<string?>? errorMessage = null)
    {
        _errorMessage = errorMessage;
        _read = read;
        _write = write;
        _choices = new List<CutsceneChoice>(joints.Count + 1) { new(NoneLabel, string.Empty) };
        for (int index = 0; index < joints.Count; index++)
        {
            _choices.Add(new CutsceneChoice(joints[index].Label, joints[index].Name));
        }
    }

    public IReadOnlyList<CutsceneChoice> Choices => _choices;

    public Type ValueType => typeof(CutsceneChoice);

    public string EditorKey => JointEditorKey;

    public string? ErrorMessage => _errorMessage?.Invoke();

    public bool IsReadOnly => false;

    public bool IsEnabled => true;

    public bool HasMixedValues => false;

    public bool CanResetToDefault => !string.IsNullOrEmpty(_read());

    public InspectorPropertyMetadata Metadata => InspectorPropertyMetadata.None;

    public void ResetToDefault() => _write(null);

    public object GetBoxedValue() => GetValue();

    public CutsceneChoice GetValue()
    {
        string? name = _read();
        if (string.IsNullOrEmpty(name))
        {
            return _choices[0];
        }

        for (int index = 1; index < _choices.Count; index++)
        {
            if (string.Equals(_choices[index].Value, name, StringComparison.Ordinal))
            {
                return _choices[index];
            }
        }

        // Built when the stored name changes only: the inspector reads its values every frame.
        if (!string.Equals(_missingName, name, StringComparison.Ordinal))
        {
            _missingName = name;
            _missingChoice = new CutsceneChoice(name + " (missing)", name);
        }

        return _missingChoice;
    }

    public bool TrySetValue(CutsceneChoice value)
    {
        if (!_choices.Contains(value))
        {
            // The missing entry is the value already stored: nothing to write.
            return true;
        }

        if (string.Equals(value.Value, _read() ?? string.Empty, StringComparison.Ordinal))
        {
            // The joint already written: no edit, no history entry.
            return true;
        }

        _write(value.Value.Length == 0 ? null : value.Value);
        return true;
    }
}
