using System.Globalization;

namespace CasaEngine.Framework.Input;

/// <summary>One refused value of the input sequences of a mapping.</summary>
/// <param name="SequenceIndex">The index of the sequence, -1 for <see cref="ButtonsMapping.Directions"/>.</param>
/// <param name="StepIndex">The index of the step, -1 for the sequence itself.</param>
/// <param name="Message">A full sentence that names the sequence, the step and the key.</param>
public readonly record struct InputSequenceProblem(int SequenceIndex, int StepIndex, string Message);

/// <summary>The rules on input sequences, for the loader, which refuses the file, and for the editor, which shows them.</summary>
public static class InputSequenceValidator
{
    public const int MaxSteps = 16;
    public const int MinCount = 2;
    public const int MaxCount = 20;
    public const int DegreesStep = 45;
    public const int MinDegrees = 90;
    public const int MaxDegrees = 720;

    /// <summary>The longest time a step takes, in seconds.</summary>
    public const float MaxSeconds = 10f;

    /// <summary>The problems of the mapping, in the order of the file. Empty when it is valid.</summary>
    public static List<InputSequenceProblem> FindProblems(ButtonsMapping mapping)
    {
        ArgumentNullException.ThrowIfNull(mapping);

        var problems = new List<InputSequenceProblem>();
        if (mapping.Directions is { } directions)
        {
            CheckDirection(mapping, "up", directions.Up, problems);
            CheckDirection(mapping, "down", directions.Down, problems);
            CheckDirection(mapping, "left", directions.Left, problems);
            CheckDirection(mapping, "right", directions.Right, problems);
            CheckDifferentDirections(directions, problems);
        }

        for (int i = 0; i < mapping.Sequences.Count; i++)
        {
            CheckSequence(mapping, i, problems);
        }

        return problems;
    }

    /// <exception cref="InvalidDataException">The mapping has a problem. The message is the first one.</exception>
    public static void ThrowIfInvalid(ButtonsMapping mapping)
    {
        var problems = FindProblems(mapping);
        if (problems.Count > 0)
        {
            throw new InvalidDataException($"Buttons mapping '{mapping.Name}': {problems[0].Message}");
        }
    }

    private static void CheckDirection(ButtonsMapping mapping, string key, string action, List<InputSequenceProblem> problems)
    {
        if (!HasAction(mapping, action))
        {
            problems.Add(new InputSequenceProblem(-1, -1, $"'directions' has '{key}' '{action}', which is not an action of the mapping."));
        }
    }

    // Two directions of one action would cancel each other or turn together: no rotation would be the one the player makes.
    private static void CheckDifferentDirections(InputDirections directions, List<InputSequenceProblem> problems)
    {
        var all = new[] { ("up", directions.Up), ("down", directions.Down), ("left", directions.Left), ("right", directions.Right) };
        for (int i = 1; i < all.Length; i++)
        {
            for (int other = 0; other < i; other++)
            {
                if (all[i].Item2 == all[other].Item2)
                {
                    problems.Add(new InputSequenceProblem(-1, -1, $"'directions' has the action '{all[i].Item2}' for '{all[other].Item1}' and for '{all[i].Item1}'."));
                    return;
                }
            }
        }
    }

    private static void CheckSequence(ButtonsMapping mapping, int index, List<InputSequenceProblem> problems)
    {
        var sequence = mapping.Sequences[index];
        void Report(string problem) => problems.Add(new InputSequenceProblem(index, -1, $"input sequence '{sequence.Name}': {problem}"));

        if (string.IsNullOrWhiteSpace(sequence.Name))
        {
            Report("'name' is empty.");
        }
        else if (HasAction(mapping, sequence.Name))
        {
            Report("'name' is already the name of an action of the mapping.");
        }
        else
        {
            for (int other = 0; other < index; other++)
            {
                if (mapping.Sequences[other].Name == sequence.Name)
                {
                    Report("'name' is already the name of another sequence.");
                    break;
                }
            }
        }

        if (sequence.Steps.Count == 0)
        {
            Report("'steps' is empty.");
        }
        else if (sequence.Steps.Count > MaxSteps)
        {
            Report($"'steps' has {sequence.Steps.Count} steps, more than {MaxSteps}.");
        }
        else if (sequence.Steps.Count == 1 && sequence.Steps[0].Kind == InputSequenceStepKind.Press)
        {
            Report("'steps' is a single press: read the action itself, or give the press a 'count'.");
        }

        for (int step = 0; step < sequence.Steps.Count; step++)
        {
            CheckStep(mapping, index, step, problems);
        }
    }

    private static void CheckStep(ButtonsMapping mapping, int sequenceIndex, int stepIndex, List<InputSequenceProblem> problems)
    {
        var sequence = mapping.Sequences[sequenceIndex];
        var step = sequence.Steps[stepIndex];
        void Report(string problem)
            => problems.Add(new InputSequenceProblem(sequenceIndex, stepIndex, $"input sequence '{sequence.Name}', step {stepIndex + 1}: {problem}"));

        if (stepIndex > 0)
        {
            CheckSeconds("within", step.Within, Report);
        }
        else if (step.Within != null)
        {
            Report("'within' counts from the step before, and the first step has none.");
        }

        if (step.Kind == InputSequenceStepKind.Rotation)
        {
            if (stepIndex > 0)
            {
                Report("'rotation' must be the first step.");
            }

            if (mapping.Directions == null)
            {
                Report("'rotation' needs the 'directions' of the mapping.");
            }

            if (step.Degrees is not { } degrees)
            {
                Report("'degrees' is missing.");
            }
            else if (degrees < MinDegrees || degrees > MaxDegrees || degrees % DegreesStep != 0)
            {
                Report($"'degrees' is {degrees}: it must be a multiple of {DegreesStep}, from {MinDegrees} to {MaxDegrees}.");
            }

            CheckSeconds("duration", step.Duration, Report);
            return;
        }

        if (!HasAction(mapping, step.Action))
        {
            Report($"'press' is '{step.Action}', which is not an action of the mapping.");
        }

        if (step.Kind != InputSequenceStepKind.RepeatedPress)
        {
            return;
        }

        if (stepIndex > 0)
        {
            Report("a press with a 'count' must be the first step.");
        }

        if (step.Count is not { } count)
        {
            Report("'count' is missing.");
        }
        else if (count is < MinCount or > MaxCount)
        {
            Report($"'count' is {count}: it must be from {MinCount} to {MaxCount}.");
        }

        CheckSeconds("duration", step.Duration, Report);
    }

    private static void CheckSeconds(string key, float? value, Action<string> report)
    {
        if (value is not { } seconds)
        {
            report($"'{key}' is missing.");
        }
        else if (!(seconds > 0f && seconds <= MaxSeconds))
        {
            report(string.Create(CultureInfo.InvariantCulture, $"'{key}' is {seconds}: it must be more than 0 and at most {MaxSeconds} seconds."));
        }
    }

    private static bool HasAction(ButtonsMapping mapping, string name)
    {
        foreach (var action in mapping.Buttons)
        {
            if (action.Name == name)
            {
                return true;
            }
        }

        return false;
    }
}
