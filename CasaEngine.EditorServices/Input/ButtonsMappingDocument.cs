using CasaEngine.Framework.Input;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Input;

/// <summary>
/// The model behind the <c>.buttonsMapping</c> document of the editor (ADR-0400): a <see cref="ButtonsMapping"/> read from its
/// file, the edits of its input sequences and directions, and their problems. The actions are not edited. The edits live here,
/// not in the panel, so they are tested without a window.
/// </summary>
/// <remarks>
/// A sequence, a step and the directions never change once built: an edit replaces them. A <see cref="Snapshot"/> is then only a
/// copy of the list, and restoring one undoes any edit.
/// </remarks>
public sealed class ButtonsMappingDocument
{
    /// <summary>The time a new step gives to the player, in seconds.</summary>
    public const float DefaultSeconds = 0.25f;

    public const int DefaultCount = 2;
    public const int DefaultDegrees = 180;

    private List<InputSequenceProblem> _problems = new();

    private ButtonsMappingDocument(ButtonsMapping mapping)
    {
        Mapping = mapping;
        ActionNames = mapping.Buttons.Select(button => button.Name).ToArray();
        FindProblems();
    }

    /// <summary>The mapping as the serializer writes it back.</summary>
    public ButtonsMapping Mapping { get; }

    /// <summary>The names of the actions, which the steps and the directions choose from.</summary>
    public IReadOnlyList<string> ActionNames { get; }

    public IReadOnlyList<InputSequence> Sequences => Mapping.Sequences;

    public InputDirections Directions => Mapping.Directions;

    /// <summary>What the game would refuse at load, in the order of the file. The document is saved only when it is empty.</summary>
    public IReadOnlyList<InputSequenceProblem> Problems => _problems;

    public static bool TryLoad(string fullPath, out ButtonsMappingDocument document, out string error)
    {
        document = null;
        error = null;

        try
        {
            var mapping = new ButtonsMapping();
            mapping.Load(JObject.Parse(File.ReadAllText(fullPath)));
            mapping.FileName = fullPath;
            document = new ButtonsMappingDocument(mapping);
            return true;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or Newtonsoft.Json.JsonException or NullReferenceException or FormatException or OverflowException or ArgumentException or InvalidCastException)
        {
            error = $"Cannot read buttons mapping '{fullPath}': {exception.Message}";
            return false;
        }
    }

    /// <summary>
    /// Writes the mapping to <paramref name="relativePath"/>, relative to the project. Refused while there is a problem, because the
    /// game would then refuse the file.
    /// </summary>
    public bool TrySave(string relativePath, out string error)
    {
        if (_problems.Count > 0)
        {
            error = $"{_problems.Count} problem(s) to correct first: {_problems[0].Message}";
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(relativePath, Mapping, EditorAssetSaveSource.ButtonsMappingEditorPanel);
            error = null;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            error = exception.Message;
            return false;
        }
    }

    /// <summary>The state of everything the document edits.</summary>
    public Snapshot Capture() => new(Mapping.Directions, Mapping.Sequences.ToArray());

    public void Restore(Snapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Mapping.Directions = snapshot.Directions;
        Mapping.Sequences.Clear();
        Mapping.Sequences.AddRange(snapshot.Sequences);
        FindProblems();
    }

    /// <summary>Adds a double press of the first action, with a name nothing else has.</summary>
    public void AddSequence()
    {
        int number = 1;
        while (IsNameUsed($"Sequence{number}"))
        {
            number++;
        }

        Mapping.Sequences.Add(new InputSequence($"Sequence{number}", new[] { CreateStep(InputSequenceStepKind.RepeatedPress, null, isFirst: true) }));
        FindProblems();
    }

    public void RemoveSequence(int index)
    {
        Mapping.Sequences.RemoveAt(index);
        FindProblems();
    }

    /// <summary>Moves a sequence one place up (-1) or down (1). Does nothing at the end of the list.</summary>
    public void MoveSequence(int index, int offset)
    {
        Move(Mapping.Sequences, index, offset);
        FindProblems();
    }

    public void RenameSequence(int index, string name)
    {
        Mapping.Sequences[index] = Mapping.Sequences[index] with { Name = name?.Trim() ?? string.Empty };
        FindProblems();
    }

    /// <summary>Adds a press at the end of a sequence.</summary>
    public void AddStep(int sequence)
        => EditSteps(sequence, steps => steps.Add(CreateStep(InputSequenceStepKind.Press, null, isFirst: steps.Count == 0)));

    public void RemoveStep(int sequence, int step) => EditSteps(sequence, steps => steps.RemoveAt(step));

    /// <summary>Moves a step one place up (-1) or down (1). Does nothing at the end of the list.</summary>
    public void MoveStep(int sequence, int step, int offset) => EditSteps(sequence, steps => Move(steps, step, offset));

    /// <summary>Replaces a step by one of another kind, with usual values. The action is kept when the new kind has one.</summary>
    public void SetStepKind(int sequence, int step, InputSequenceStepKind kind)
        => EditSteps(sequence, steps =>
        {
            if (steps[step].Kind != kind)
            {
                steps[step] = CreateStep(kind, steps[step].Action, step == 0) with { Within = steps[step].Within };
            }
        });

    /// <summary>Changes the values of a step.</summary>
    public void EditStep(int sequence, int step, Func<InputSequenceStep, InputSequenceStep> edit)
        => EditSteps(sequence, steps => steps[step] = edit(steps[step]));

    /// <summary>Gives the mapping its directions, or takes them away. A new direction starts with the action that has its name, else the first one.</summary>
    public void SetHasDirections(bool hasDirections)
    {
        if (hasDirections != (Mapping.Directions != null))
        {
            Mapping.Directions = hasDirections ? new InputDirections(FindAction("Up"), FindAction("Down"), FindAction("Left"), FindAction("Right")) : null;
            FindProblems();
        }
    }

    /// <summary>Changes the actions of the directions. Does nothing without directions.</summary>
    public void EditDirections(Func<InputDirections, InputDirections> edit)
    {
        if (Mapping.Directions is { } directions)
        {
            Mapping.Directions = edit(directions);
            FindProblems();
        }
    }

    // The first step has no time since the step before, and every other one needs it: the place of a step decides, so an order that
    // changes corrects it.
    private void EditSteps(int sequence, Action<List<InputSequenceStep>> edit)
    {
        var steps = Mapping.Sequences[sequence].Steps.ToList();
        edit(steps);
        for (int i = 0; i < steps.Count; i++)
        {
            if (i == 0 && steps[i].Within != null)
            {
                steps[i] = steps[i] with { Within = null };
            }
            else if (i > 0 && steps[i].Within == null)
            {
                steps[i] = steps[i] with { Within = DefaultSeconds };
            }
        }

        Mapping.Sequences[sequence] = Mapping.Sequences[sequence] with { Steps = steps };
        FindProblems();
    }

    private InputSequenceStep CreateStep(InputSequenceStepKind kind, string action, bool isFirst)
    {
        action ??= ActionNames.Count > 0 ? ActionNames[0] : string.Empty;
        return kind switch
        {
            InputSequenceStepKind.RepeatedPress => InputSequenceStep.Repeat(action, DefaultCount, DefaultSeconds),
            InputSequenceStepKind.Rotation => InputSequenceStep.Rotate(InputRotationSense.Clockwise, DefaultDegrees, 2f * DefaultSeconds),
            _ => InputSequenceStep.Press(action, isFirst ? null : DefaultSeconds),
        };
    }

    private string FindAction(string name)
        => ActionNames.FirstOrDefault(action => action.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? ActionNames.FirstOrDefault() ?? string.Empty;

    private bool IsNameUsed(string name)
        => ActionNames.Contains(name) || Mapping.Sequences.Any(sequence => sequence.Name == name);

    private static void Move<T>(List<T> list, int index, int offset)
    {
        int target = index + offset;
        if (target >= 0 && target < list.Count)
        {
            (list[index], list[target]) = (list[target], list[index]);
        }
    }

    private void FindProblems() => _problems = InputSequenceValidator.FindProblems(Mapping);

    /// <summary>A state of the directions and the sequences. Two of them are equal when they would be saved the same.</summary>
    public sealed class Snapshot : IEquatable<Snapshot>
    {
        internal Snapshot(InputDirections directions, IReadOnlyList<InputSequence> sequences)
        {
            Directions = directions;
            Sequences = sequences;
        }

        internal InputDirections Directions { get; }

        internal IReadOnlyList<InputSequence> Sequences { get; }

        public bool Equals(Snapshot other)
            => other != null
               && Directions == other.Directions
               && Sequences.Count == other.Sequences.Count
               && Sequences.Zip(other.Sequences).All(pair => pair.First.Name == pair.Second.Name && pair.First.Steps.SequenceEqual(pair.Second.Steps));

        public override bool Equals(object obj) => Equals(obj as Snapshot);

        public override int GetHashCode() => HashCode.Combine(Directions, Sequences.Count);
    }
}
