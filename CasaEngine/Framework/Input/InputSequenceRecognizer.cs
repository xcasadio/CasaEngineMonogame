namespace CasaEngine.Framework.Input;

/// <summary>
/// Recognizes the <see cref="InputSequence"/> of one player (ADR-0420). It reads the state of the actions, never the devices,
/// so it follows the buttons of the player. Built once from the copy of the player; updates and reads allocate nothing.
/// </summary>
/// <remarks>
/// For each sequence it keeps the latest time at which each of its beginnings was completed. Every later step only sets a
/// longest time since the one before, so the latest time is always the best one and no valid try is missed.
/// </remarks>
internal sealed class InputSequenceRecognizer
{
    /// <summary>What a comparison of times forgives, in seconds: the rounding of the additions, far less than an update.</summary>
    private const double Tolerance = 0.0001;

    private readonly InputMapping[] _actions;
    private readonly SequenceState[] _sequences;

    // Whether each action is held, and whether it went down on this update. An ignored action was already held when the reading
    // started, or when the inputs returned (ADR-0430): it counts as released until it really is.
    private readonly bool[] _isHeld;
    private readonly bool[] _isIgnored;
    private readonly bool[] _wentDown;

    // For each action: the number of its presses, when the last one was, and the last one that was taken.
    private readonly long[] _pressCount;
    private readonly double[] _pressedAt;
    private readonly long[] _takenPress;

    private readonly InputRotationTracker _rotation;

    private bool _isStarting = true;
    private double _now;

    /// <param name="mapping">A valid mapping, see <see cref="InputSequenceValidator"/>.</param>
    public InputSequenceRecognizer(ButtonsMapping mapping)
    {
        _actions = mapping.Buttons.ToArray();
        _isHeld = new bool[_actions.Length];
        _isIgnored = new bool[_actions.Length];
        _wentDown = new bool[_actions.Length];
        _pressCount = new long[_actions.Length];
        _pressedAt = new double[_actions.Length];
        _takenPress = new long[_actions.Length];
        _sequences = new SequenceState[mapping.Sequences.Count];
        for (int i = 0; i < _sequences.Length; i++)
        {
            _sequences[i] = new SequenceState(mapping.Sequences[i], this);
        }

        if (mapping.Directions is { } directions)
        {
            _rotation = new InputRotationTracker(
                _isHeld,
                IndexOf(directions.Up),
                IndexOf(directions.Down),
                IndexOf(directions.Left),
                IndexOf(directions.Right));
        }
    }

    /// <summary>Reads the actions, already updated, at the time <paramref name="now"/> of a clock in seconds.</summary>
    public void Update(double now)
    {
        _now = now;
        bool isAnyDown = false;
        for (int i = 0; i < _actions.Length; i++)
        {
            bool isPressed = _actions[i].Pressed;
            bool isHeldUnseen = !_isHeld[i] && _actions[i].PressedPreviousFrame;
            _isIgnored[i] = isPressed && (_isIgnored[i] || _isStarting || isHeldUnseen);
            bool isHeld = isPressed && !_isIgnored[i];
            _wentDown[i] = isHeld && !_isHeld[i];
            _isHeld[i] = isHeld;
            if (_actions[i].IsHeldOnGamePadAtReturn)
            {
                // The gamepad is read under a modal view too: the press still held was one for the interface (ADR-0430).
                TakePress(i, _pressCount[i]);
            }

            if (_wentDown[i])
            {
                isAnyDown = true;
                _pressCount[i]++;
                _pressedAt[i] = now;
            }
        }

        _isStarting = false;

        bool hasTurned = _rotation != null && _rotation.Update(now);
        for (int i = 0; i < _sequences.Length; i++)
        {
            _sequences[i].Update(now, isAnyDown || hasTurned, hasTurned);
        }
    }

    /// <summary>
    /// Forgets the progress of the sequences and the presses not taken. The actions held on the next update count once released.
    /// </summary>
    public void Forget()
    {
        if (_isStarting)
        {
            return;
        }

        _isStarting = true;
        Array.Clear(_isHeld);
        Array.Copy(_pressCount, _takenPress, _pressCount.Length);
        _rotation?.Forget();
        for (int i = 0; i < _sequences.Length; i++)
        {
            _sequences[i].Forget();
        }
    }

    /// <summary>
    /// Takes the last press of an action, or the last completion of a sequence, when it is at most <paramref name="within"/>
    /// seconds old at the last update and nobody took it. Taking a sequence takes its last press, so its action and the other
    /// sequences that the same press ended cannot be taken any more; taking the action does the same.
    /// </summary>
    /// <param name="isKnown">False when neither an action nor a sequence has this name.</param>
    public bool TryTake(string name, double within, out bool isKnown)
    {
        isKnown = true;
        for (int i = 0; i < _actions.Length; i++)
        {
            if (_actions[i].Name == name)
            {
                if (_pressCount[i] <= _takenPress[i] || _now - _pressedAt[i] > within + Tolerance)
                {
                    return false;
                }

                TakePress(i, _pressCount[i]);
                return true;
            }
        }

        for (int i = 0; i < _sequences.Length; i++)
        {
            if (_sequences[i].Name == name)
            {
                return _sequences[i].TryTake(within);
            }
        }

        isKnown = false;
        return false;
    }

    // An older press of the same action, which ended another sequence, can still be taken.
    private void TakePress(int action, long press)
    {
        _takenPress[action] = Math.Max(_takenPress[action], press);
        for (int i = 0; i < _sequences.Length; i++)
        {
            _sequences[i].OnPressTaken(action, press);
        }
    }

    /// <summary>The state of the sequence of that name (exact, ordinal match). False when there is none.</summary>
    public bool TryRead(string name, out bool isPressed, out bool isJustPressed)
    {
        for (int i = 0; i < _sequences.Length; i++)
        {
            if (_sequences[i].Name == name)
            {
                isPressed = _sequences[i].IsPressed;
                isJustPressed = _sequences[i].IsJustPressed;
                return true;
            }
        }

        isPressed = isJustPressed = false;
        return false;
    }

    private int IndexOf(string action)
    {
        for (int i = 0; i < _actions.Length; i++)
        {
            if (_actions[i].Name == action)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"Input sequences: the mapping has no action '{action}'.");
    }

    private struct Step
    {
        public int Action;

        /// <summary>One bit per different action of the sequence, to tell which presses of this update a try already used.</summary>
        public int ActionBit;

        public double Within;
    }

    private sealed class SequenceState
    {
        private readonly InputSequenceRecognizer _owner;
        private readonly InputSequenceStep _first;
        private readonly Step[] _steps;

        // For each step, the latest time at which the sequence was done up to it.
        private readonly double[] _doneAt;

        // The times of the last presses of a repeated press, as a ring.
        private readonly double[] _presses;
        private int _nextPress;

        // The turns up to this one belong to a sequence already reported.
        private long _lastUsedTurn;

        // The last completion: when, and the number of the press that ended it. A sequence ended by a rotation has no press.
        private double _completedAt;
        private long _lastPress;
        private bool _canBeTaken;

        public SequenceState(InputSequence sequence, InputSequenceRecognizer owner)
        {
            Name = sequence.Name;
            _owner = owner;
            _first = sequence.Steps[0];
            _steps = new Step[sequence.Steps.Count];
            _doneAt = new double[_steps.Length];
            _presses = new double[_first.Kind == InputSequenceStepKind.RepeatedPress ? _first.Count.Value : 0];
            for (int i = 0; i < _steps.Length; i++)
            {
                var step = sequence.Steps[i];
                int action = step.Kind == InputSequenceStepKind.Rotation ? -1 : owner.IndexOf(step.Action);
                int firstUse = i;
                for (int other = 0; other < i; other++)
                {
                    if (_steps[other].Action == action)
                    {
                        firstUse = other;
                        break;
                    }
                }

                _steps[i] = new Step { Action = action, ActionBit = 1 << firstUse, Within = (step.Within ?? 0f) + Tolerance };
            }

            ForgetProgress();
        }

        public string Name { get; }

        /// <summary>True on the update that completes the sequence, then while the action of its last press is held.</summary>
        public bool IsPressed { get; private set; }

        public bool IsJustPressed { get; private set; }

        public void Update(double now, bool mayAdvance, bool hasTurned)
        {
            int lastAction = _steps[^1].Action;
            IsJustPressed = mayAdvance && Advance(now, hasTurned);
            IsPressed = IsJustPressed || IsPressed && lastAction >= 0 && _owner._isHeld[lastAction];
            if (IsJustPressed)
            {
                _completedAt = now;
                _lastPress = lastAction >= 0 ? _owner._pressCount[lastAction] : 0;
                _canBeTaken = true;
                ForgetProgress();
            }
        }

        public bool TryTake(double within)
        {
            if (!_canBeTaken || _owner._now - _completedAt > within + Tolerance)
            {
                return false;
            }

            _canBeTaken = false;
            int lastAction = _steps[^1].Action;
            if (lastAction >= 0)
            {
                _owner.TakePress(lastAction, _lastPress);
            }

            return true;
        }

        public void OnPressTaken(int action, long press)
        {
            if (_steps[^1].Action == action && _lastPress == press)
            {
                _canBeTaken = false;
            }
        }

        public void Forget()
        {
            IsPressed = false;
            IsJustPressed = false;
            _canBeTaken = false;
            ForgetProgress();
        }

        // Several actions may go down on one update, in an order nobody knows: a press may then follow another press of the
        // same update, but each one serves once in a try. The bits tell which presses the try used on this update.
        private bool Advance(double now, bool hasTurned)
        {
            double previousDoneBefore = double.NegativeInfinity;
            bool isPreviousDoneNow = false;
            int previousBits = 0;
            for (int i = 0; i < _steps.Length; i++)
            {
                ref var step = ref _steps[i];
                bool isDoneNow = false;
                int bits = step.ActionBit;
                if (i == 0)
                {
                    isDoneNow = IsFirstStepDone(now, hasTurned);
                    bits |= hasTurned && _first.Kind == InputSequenceStepKind.Rotation ? FindBitsOfTurn() : 0;
                }
                else if (_owner._wentDown[step.Action])
                {
                    if (now - previousDoneBefore <= step.Within)
                    {
                        isDoneNow = true;
                    }
                    else if (isPreviousDoneNow && (previousBits & bits) == 0)
                    {
                        isDoneNow = true;
                        bits |= previousBits;
                    }
                }

                previousDoneBefore = _doneAt[i];
                isPreviousDoneNow = isDoneNow;
                previousBits = bits;
                if (isDoneNow)
                {
                    _doneAt[i] = now;
                }
            }

            return isPreviousDoneNow;
        }

        // The presses of directions on the update of a turn made that turn: they do not serve again as a later step.
        private int FindBitsOfTurn()
        {
            int bits = 0;
            for (int i = 1; i < _steps.Length; i++)
            {
                int action = _steps[i].Action;
                if (_owner._wentDown[action] && _owner._rotation.IsDirection(action))
                {
                    bits |= _steps[i].ActionBit;
                }
            }

            return bits;
        }

        private bool IsFirstStepDone(double now, bool hasTurned)
        {
            if (_first.Kind == InputSequenceStepKind.Rotation)
            {
                return hasTurned
                    && _owner._rotation.HasTurned(_first.Sense, _first.Degrees.Value, now - _first.Duration.Value - Tolerance, _lastUsedTurn);
            }

            if (!_owner._wentDown[_steps[0].Action])
            {
                return false;
            }

            if (_first.Kind == InputSequenceStepKind.Press)
            {
                return true;
            }

            // Once this press replaced the oldest one, the next to be replaced is the first of the last ones.
            _presses[_nextPress] = now;
            _nextPress = (_nextPress + 1) % _presses.Length;
            return now - _presses[_nextPress] <= _first.Duration.Value + Tolerance;
        }

        private void ForgetProgress()
        {
            Array.Fill(_doneAt, double.NegativeInfinity);
            Array.Fill(_presses, double.NegativeInfinity);
            _lastUsedTurn = _owner._rotation?.TurnCount ?? 0;
        }
    }
}
