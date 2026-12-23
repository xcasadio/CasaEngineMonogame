using CasaEngine.Engine.Input;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Input.Semantic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.UI;

/// <summary>
/// Reads a desktop's navigation from a <see cref="ButtonsMapping"/> instead of MGUI's fixed tables (ADR-0080). It
/// turns MGUI's own reading off and sends the desktop an <see cref="InputAction"/> on each input edge.
/// <para/>
/// An entry of the mapping is a UI action when its name is that of a UI <see cref="InputAction"/>. Other entries are
/// not looked at, so a mapping can serve gameplay as well. An action reads every binding of its entry: the two
/// key buttons, then its <see cref="InputMapping.AdditionalBindings"/>, half axes of a stick included on the four
/// directions (ADR-0336).
/// <para/>
/// <b>Repeat:</b> a direction moves when it is pressed, then repeats. There is one timer for all of them, started
/// again whenever the set of held bindings changes. Every other action fires on its edge only.
/// <para/>
/// <b>Gamepads (ADR-0393):</b> by default the desktop's own, and an action that names another one is refused. With a
/// <see cref="UIGamePadSelection"/>, every action is read on each chosen gamepad, whatever gamepad it names. An action stays
/// held as long as one of them holds it, and an absent gamepad is one at rest.
/// <para/>
/// <b>Why the states are injected:</b> repeat has to be proved on a gamepad, and a test has none. See
/// <see cref="Update(TimeSpan, Func{PlayerIndex, GamePadState})"/>.
/// </summary>
public sealed class UINavigationInput
{
    /// <summary>The delay before a held direction repeats when the mapping does not say, in milliseconds.</summary>
    public const int DefaultRepeatInitialDelayMs = 350;

    /// <summary>The time between two repeats when the mapping does not say, in milliseconds.</summary>
    public const int DefaultRepeatIntervalMs = 120;

    // What the mapping may leave unbound and still have work, through InputActionMapper.
    private static readonly Keys[] FallbackKeys = { Keys.Tab, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown };

    private static readonly InputAction[] RequiredActions =
    {
        InputAction.Submit,
        InputAction.Cancel,
        InputAction.NavigateUp,
        InputAction.NavigateDown,
        InputAction.NavigateLeft,
        InputAction.NavigateRight,
    };

    private static readonly KeyButton LeftShift = new(Keys.LeftShift);
    private static readonly KeyButton RightShift = new(Keys.RightShift);

    // What a caller that injects key states only reads for an axis: a stick at rest.
    private static readonly Func<AnalogAxis, float> AxesAtRest = static _ => 0f;

    private readonly MGDesktop _desktop;
    private readonly Slot[] _slots;

    // Every named entry of the mapping, navigation or not, for WasEntryPressed. Built once.
    private readonly NamedEntry[] _namedEntries;
    private readonly TimeSpan _repeatInitialDelay;
    private readonly TimeSpan _repeatInterval;

    // Every binding of every slot, slot after slot: a binding is a key button or a half axis, never both. The states
    // below are indexed the same way; a state is a binding's, not an action's: the timer speaks of bindings.
    private readonly KeyButton[] _keyButtons;
    private readonly InputBinding[] _halfAxes;
    private readonly int[] _slotOfBinding;

    // Which gamepad a binding reads, an index in _gamePadStates. Not looked at for a key.
    private readonly int[] _gamePadOfBinding;

    // The chosen gamepads, null for the one the desktop reads. Their states are read once, at the start of an update.
    private readonly PlayerIndex[] _gamePads;
    private readonly GamePadState[] _gamePadStates;

    // The bindings held at the last change, and the ones read on this frame. Swapped when they differ.
    private bool[] _heldBindings;
    private bool[] _readBindings;

    // Held when this object first read the devices, or while it was suspended: a binding in here counts once it has
    // been released.
    private readonly bool[] _ignoredBindings;
    private bool _hasReadDevices;

    private TimeSpan _heldSince;
    private TimeSpan? _lastRepeatAt;

    // Kept so that reading the devices allocates no delegate per frame.
    private readonly Func<PlayerIndex, GamePadState> _readGamePadOnDevices;

    /// <summary>Builds the navigation of <paramref name="desktop"/> from <paramref name="mapping"/>, read on the desktop's own gamepad.</summary>
    /// <exception cref="InvalidOperationException">The mapping is refused. The message names it and the problem.</exception>
    public UINavigationInput(MGDesktop desktop, ButtonsMapping mapping)
        : this(desktop, mapping, null)
    {
    }

    /// <summary>Builds the navigation of <paramref name="desktop"/> from <paramref name="mapping"/>.</summary>
    /// <param name="desktop">The desktop to drive.</param>
    /// <param name="mapping">The actions and their inputs.</param>
    /// <param name="gamePads">
    /// The gamepads every action is read on, whatever gamepad it names. Null: the desktop's own, and an action that names
    /// another one is refused. When they leave the desktop's own out, the desktop reads the first of them from then on.
    /// </param>
    /// <exception cref="InvalidOperationException">The mapping is refused. The message names it and the problem.</exception>
    public UINavigationInput(MGDesktop desktop, ButtonsMapping mapping, UIGamePadSelection gamePads)
    {
        ArgumentNullException.ThrowIfNull(desktop);
        ArgumentNullException.ThrowIfNull(mapping);

        CheckRepeat(mapping);

        _desktop = desktop;
        _repeatInitialDelay = TimeSpan.FromMilliseconds(mapping.RepeatInitialDelayMs ?? DefaultRepeatInitialDelayMs);
        _repeatInterval = TimeSpan.FromMilliseconds(mapping.RepeatIntervalMs ?? DefaultRepeatIntervalMs);
        _readGamePadOnDevices = ReadGamePadOnDevices;
        _gamePads = gamePads?.PlayerIndices.ToArray();
        _gamePadStates = new GamePadState[_gamePads?.Length ?? 1];

        var bindings = new List<SlotBinding>();
        _slots = BuildSlots(desktop, mapping, bindings, _gamePads);
        _namedEntries = BuildNamedEntries(desktop, mapping, _gamePads);

        _keyButtons = new KeyButton[bindings.Count];
        _halfAxes = new InputBinding[bindings.Count];
        _slotOfBinding = new int[bindings.Count];
        _gamePadOfBinding = new int[bindings.Count];
        for (int i = 0; i < bindings.Count; i++)
        {
            _keyButtons[i] = bindings[i].KeyButton;
            _halfAxes[i] = bindings[i].HalfAxis;
            _slotOfBinding[i] = bindings[i].Slot;
            _gamePadOfBinding[i] = bindings[i].GamePad;
        }

        _heldBindings = new bool[bindings.Count];
        _readBindings = new bool[bindings.Count];
        _ignoredBindings = new bool[bindings.Count];

        desktop.UseRawNavigationInput = false;

        // MGUI still gives the focus and changes its input mode on the activity of its gamepad: it must be a chosen one.
        var tracker = desktop.InputTracker.GamePad;
        if (_gamePads != null && Array.IndexOf(_gamePads, tracker.PlayerIndex) < 0)
        {
            tracker.PlayerIndex = _gamePads[0];
        }
    }

    /// <summary>
    /// Called with no argument when <see cref="InputAction.Cancel"/> went through the desktop and nothing consumed it,
    /// such as an open combo box. What it means is up to the owner.
    /// </summary>
    public Action CancelNotHandled { get; set; }

    /// <summary>
    /// Called for each press of <see cref="InputAction.Submit"/> or <see cref="InputAction.Cancel"/> (phase
    /// <see cref="InputActionPhase.Pressed"/>, never a repeat), before the desktop sees the action. When it returns
    /// true the action is consumed: the desktop does not get it and <see cref="CancelNotHandled"/> is not called.
    /// </summary>
    public Func<bool> SubmitOrCancelPressed { get; set; }

    /// <summary>
    /// While true, nothing goes from here to the desktop, so a focus that exists stays where it is (ADR-0081). The
    /// desktop's own auto-focus does not stop: with nothing focused, a key or a button of the gamepad MGUI reads gives the focus. The devices are
    /// still read: an input held here counts as one held when this object was built, so it fires nothing once this
    /// turns false, until it is released.
    /// </summary>
    public bool IsSuspended { get; set; }

    /// <summary>
    /// The directions that move the focus (ADR-0337). A binding of another direction sends nothing and does not repeat;
    /// one held while its direction is left out counts once it has been released, as through a suspension.
    /// <see cref="UIScreenNavigationDirections.All"/> by default.
    /// </summary>
    public UIScreenNavigationDirections NavigationDirections { get; set; }

    /// <summary>
    /// While true, left and right go to <see cref="HorizontalStep"/> and never to the desktop, whatever
    /// <see cref="NavigationDirections"/> leaves out (ADR-0397). They still repeat as the mapping says.
    /// </summary>
    public bool IsHorizontalCaptured { get; set; }

    /// <summary>Called with -1 for left and 1 for right, on a press and on each repeat, while <see cref="IsHorizontalCaptured"/>.</summary>
    public Action<int> HorizontalStep { get; set; }

    /// <summary>
    /// True when <paramref name="name"/> is that of a UI <see cref="InputAction"/>: the entries a mapping reads as
    /// navigation. Any other entry is not looked at by navigation, and a mapping can serve gameplay as well.
    /// </summary>
    public static bool IsNavigationEntryName(string name) => TryGetUIAction(name, out _);

    /// <summary>True when the mapping has an entry of that exact name, navigation or not.</summary>
    public bool HasEntry(string name) => FindNamedEntry(name) != null;

    /// <summary>
    /// True only on the frame of the last <see cref="Update(TimeSpan)"/> where the named entry went from released to
    /// pressed: never on a repeat, never while it is held. An entry held when this object was built, or during a
    /// suspension, gives nothing until it is released and pressed again, as for navigation. False when there is no
    /// such entry. Only the keys and buttons of an entry count, from the keyboard or a gamepad of the UI: a half axis or a
    /// mouse button of the entry is never pressed here.
    /// </summary>
    public bool WasEntryPressed(string name) => FindNamedEntry(name)?.Pressed == true;

    /// <summary>Reads the devices through the desktop's input tracker, and acts on what changed.</summary>
    /// <param name="now">The total elapsed time of the frame.</param>
    public void Update(TimeSpan now) => Update(now, _readGamePadOnDevices);

    /// <summary>The same, with the state of each gamepad read through <paramref name="readGamePad"/>, once.</summary>
    /// <param name="now">The total elapsed time of the frame.</param>
    /// <param name="readGamePad">The state of a gamepad. A caller on a frame path passes a delegate it keeps.</param>
    internal void Update(TimeSpan now, Func<PlayerIndex, GamePadState> readGamePad)
    {
        for (int i = 0; i < _gamePadStates.Length; i++)
        {
            _gamePadStates[i] = readGamePad(_gamePads != null ? _gamePads[i] : _desktop.InputTracker.GamePad.PlayerIndex);
        }

        UpdateFrom(now, null, null);
    }

    /// <summary>The same, with the key buttons read through <paramref name="isHeld"/> and every axis at rest.</summary>
    /// <param name="now">The total elapsed time of the frame.</param>
    /// <param name="isHeld">Whether a key button is held. A caller on a frame path passes a delegate it keeps.</param>
    internal void Update(TimeSpan now, Func<KeyButton, bool> isHeld) => UpdateFrom(now, isHeld, AxesAtRest);

    /// <summary>The same, with the key buttons read through <paramref name="isHeld"/> and the axes through <paramref name="readAxis"/>.</summary>
    /// <param name="now">The total elapsed time of the frame.</param>
    /// <param name="isHeld">Whether a key button is held. A caller on a frame path passes a delegate it keeps.</param>
    /// <param name="readAxis">The value of a gamepad axis, from -1 to 1. A caller on a frame path passes a delegate it keeps.</param>
    internal void Update(TimeSpan now, Func<KeyButton, bool> isHeld, Func<AnalogAxis, float> readAxis) => UpdateFrom(now, isHeld, readAxis);

    // Null delegates: the keyboard of the desktop, and the gamepad states read at the start of the update.
    private void UpdateFrom(TimeSpan now, Func<KeyButton, bool> isHeld, Func<AnalogAxis, float> readAxis)
    {
        var read = _readBindings;
        ReadBindings(read, _heldBindings, isHeld, readAxis);

        bool ignoresWhatIsHeld = !_hasReadDevices || IsSuspended;
        UpdateNamedEntries(isHeld, ignoresWhatIsHeld);
        _hasReadDevices = true;

        bool hasChanged = false;
        bool isRepeatingHeld = false;
        var held = _heldBindings;

        for (int i = 0; i < read.Length; i++)
        {
            if (read[i] && (ignoresWhatIsHeld || !IsAccepted(_slots[_slotOfBinding[i]])))
            {
                _ignoredBindings[i] = true;
            }

            _ignoredBindings[i] &= read[i];
            read[i] &= !_ignoredBindings[i];

            hasChanged |= read[i] != held[i];
            isRepeatingHeld |= read[i] && _slots[_slotOfBinding[i]].Repeats;
        }

        if (hasChanged)
        {
            // The new state becomes the held one before the actions fire: a desktop that throws leaves no stale state.
            _heldBindings = read;
            _readBindings = held;
            _heldSince = now;
            _lastRepeatAt = null;
            FireEdges(read, held, now, isHeld);
            return;
        }

        if (isRepeatingHeld
            && KeyboardTracker.IsRepeatDue(now, _heldSince, _lastRepeatAt, _repeatInitialDelay, _repeatInterval))
        {
            _lastRepeatAt = now;
            FireRepeats(held, now, isHeld);
        }
    }

    private void UpdateNamedEntries(Func<KeyButton, bool> isHeld, bool resetIgnored)
    {
        for (int i = 0; i < _namedEntries.Length; i++)
        {
            var entry = _namedEntries[i];
            bool counted = false;
            for (int gamePad = 0; gamePad < entry.IsIgnored.Length; gamePad++)
            {
                bool held = IsEntryHeld(entry, gamePad, isHeld);
                entry.IsIgnored[gamePad] = (entry.IsIgnored[gamePad] || resetIgnored) && held;
                counted |= held && !entry.IsIgnored[gamePad];
            }

            entry.Pressed = counted && !entry.WasCounted;
            entry.WasCounted = counted;
        }
    }

    private bool IsEntryHeld(NamedEntry entry, int gamePad, Func<KeyButton, bool> isHeld)
    {
        for (int i = 0; i < entry.Inputs.Length; i++)
        {
            if (entry.Inputs[i].GamePad == gamePad && IsHeld(entry.Inputs[i].KeyButton, gamePad, isHeld))
            {
                return true;
            }
        }

        return false;
    }

    private NamedEntry FindNamedEntry(string name)
    {
        for (int i = 0; i < _namedEntries.Length; i++)
        {
            if (string.Equals(_namedEntries[i].Name, name, StringComparison.Ordinal))
            {
                return _namedEntries[i];
            }
        }

        return null;
    }

    private bool IsAccepted(Slot slot)
        => slot.Axis == DirectionAxis.None
           || (IsHorizontalCaptured && slot.Axis == DirectionAxis.Horizontal)
           || UIScreenNavigationDirectionsNames.Accepts(NavigationDirections, slot.Axis == DirectionAxis.Vertical);

    private void ReadBindings(bool[] read, bool[] held, Func<KeyButton, bool> isHeld, Func<AnalogAxis, float> readAxis)
    {
        for (int i = 0; i < read.Length; i++)
        {
            // A half axis held on the last frame, or ignored until released, is released below its release point (ADR-0338).
            var halfAxis = _halfAxes[i];
            read[i] = halfAxis != null
                ? halfAxis.IsHeldAt(ReadAxis(halfAxis.AnalogAxis, _gamePadOfBinding[i], readAxis), held[i] || _ignoredBindings[i])
                : IsHeld(_keyButtons[i], _gamePadOfBinding[i], isHeld);
        }
    }

    private void FireEdges(bool[] held, bool[] previous, TimeSpan now, Func<KeyButton, bool> isHeld)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            int first = FirstHeld(slot, held);

            if (first >= 0 && FirstHeld(slot, previous) < 0)
            {
                Fire(slot, first, isRepeat: false, now, isHeld);
            }
        }
    }

    private void FireRepeats(bool[] held, TimeSpan now, Func<KeyButton, bool> isHeld)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (!slot.Repeats)
            {
                continue;
            }

            int first = FirstHeld(slot, held);
            if (first >= 0)
            {
                Fire(slot, first, isRepeat: true, now, isHeld);
            }
        }
    }

    /// <summary>The index of the first binding of <paramref name="slot"/> held in <paramref name="states"/>, -1 for none.</summary>
    private static int FirstHeld(Slot slot, bool[] states)
    {
        int end = slot.FirstBinding + slot.BindingCount;
        for (int i = slot.FirstBinding; i < end; i++)
        {
            if (states[i])
            {
                return i;
            }
        }

        return -1;
    }

    private void Fire(Slot slot, int binding, bool isRepeat, TimeSpan now, Func<KeyButton, bool> isHeld)
    {
        var input = _keyButtons[binding];
        Keys? key = input is { InputDevice: InputDevices.Keyboard } ? input.KeyOnLayout() : null;

        if (key is { } typed && IsTextForAFocusedTextBox(typed))
        {
            return;
        }

        var action = slot.Action;
        if (IsHorizontalCaptured && slot.Axis == DirectionAxis.Horizontal)
        {
            HorizontalStep?.Invoke(action == InputAction.NavigateLeft ? -1 : 1);
            return;
        }

        if (slot.FollowsShift && key is { } shifted)
        {
            InputActionMapper.TryMapKeyboardAction(shifted, IsHeld(LeftShift, 0, isHeld) || IsHeld(RightShift, 0, isHeld), out action);
        }

        if (!isRepeat && action is InputAction.Submit or InputAction.Cancel && SubmitOrCancelPressed?.Invoke() == true)
        {
            return;
        }

        var context = new InputActionContext(
            key.HasValue ? InputActionSource.Keyboard : InputActionSource.GamePad,
            isRepeat ? InputActionPhase.Repeated : InputActionPhase.Pressed,
            now,
            isRepeat,
            key);

        bool isHandled = _desktop.TryHandleInputAction(new InputActionEvent(action, context));

        if (!isHandled && action == InputAction.Cancel && !IsKeptByAFocusedTextBox(key))
        {
            CancelNotHandled?.Invoke();
        }
    }

    /// <summary>
    /// MGUI protects the keys it knows from a text box, and a mapping can bind any key: without this, a letter bound
    /// to Cancel would cancel while the player types it.
    /// </summary>
    private bool IsTextForAFocusedTextBox(Keys key)
        => _desktop.FocusedKeyboardHandler is ITextEntryHost { IsReadonly: false }
           && !InputActionMapper.TryMapKeyboardAction(key, false, out _);

    /// <summary>
    /// MGUI drops a key the focused text box reserves before any control sees the action, and answers false as it does
    /// for a Cancel nothing consumed. That key was never a Cancel: a space bound to it is still a space.
    /// </summary>
    private bool IsKeptByAFocusedTextBox(Keys? key)
        => key is { } typed
           && _desktop.FocusedKeyboardHandler is ITextEntryHost textBox
           && textBox.ShouldPreserveTextEntryKey(typed);

    private bool IsHeld(KeyButton input, int gamePad, Func<KeyButton, bool> injected)
    {
        if (injected != null)
        {
            return injected(input);
        }

        return input.InputDevice switch
        {
            InputDevices.Keyboard => _desktop.InputTracker.Keyboard.CurrentState.IsKeyDown(input.KeyOnLayout()),
            InputDevices.GamePad => _gamePadStates[gamePad].IsButtonDown(input.GamePadButton),
            _ => false,
        };
    }

    private float ReadAxis(AnalogAxis axis, int gamePad, Func<AnalogAxis, float> injected)
        => injected != null ? injected(axis) : InputBinding.ReadGamePadAxis(axis, _gamePadStates[gamePad]);

    /// <summary>
    /// The gamepad the desktop reads is taken from its tracker, which has this frame's state. The game's own
    /// <c>GamePadManager</c> is no source for the others: it is updated after the UI, so it holds the last frame's.
    /// </summary>
    private GamePadState ReadGamePadOnDevices(PlayerIndex playerIndex)
    {
        var tracker = _desktop.InputTracker.GamePad;
        return playerIndex == tracker.PlayerIndex || !tracker.Enabled
            ? tracker.CurrentState
            : Microsoft.Xna.Framework.Input.GamePad.GetState(playerIndex, tracker.DeadZone);
    }

    private static Slot[] BuildSlots(MGDesktop desktop, ButtonsMapping mapping, List<SlotBinding> bindings, PlayerIndex[] gamePads)
    {
        var slots = new List<Slot>(RequiredActions.Length + FallbackKeys.Length);

        // Apart from the slots: an entry that binds nothing builds none, and it still is the one a name resolves to.
        var declared = new HashSet<InputAction>();

        foreach (var entry in mapping.Buttons)
        {
            if (!TryGetUIAction(entry.Name, out var action))
            {
                continue;
            }

            if (!declared.Add(action))
            {
                throw Refused(mapping, $"UI action '{action}' is declared twice.");
            }

            if (entry.ButtonBehavior == ButtonBehaviors.AnalogInput)
            {
                throw Refused(mapping, $"UI action '{action}' is an analog input.");
            }

            int first = bindings.Count;
            AddKeyButton(bindings, slots.Count, ReadInput(desktop, mapping, entry, action, entry.KeyButton, gamePads), gamePads);
            AddKeyButton(bindings, slots.Count, ReadInput(desktop, mapping, entry, action, entry.AlternativeKeyButton, gamePads), gamePads);

            for (int i = 0; i < entry.AdditionalBindings.Count; i++)
            {
                var binding = entry.AdditionalBindings[i];
                if (binding.IsHalfAxis)
                {
                    var halfAxis = ReadHalfAxis(desktop, mapping, entry, action, binding, i, gamePads);
                    for (int gamePad = 0; gamePad < GamePadCount(gamePads); gamePad++)
                    {
                        bindings.Add(new SlotBinding(slots.Count, null, halfAxis, gamePad));
                    }
                }
                else
                {
                    AddKeyButton(bindings, slots.Count, ReadInput(desktop, mapping, entry, action, binding.KeyButton, gamePads), gamePads);
                }
            }

            if (bindings.Count > first)
            {
                slots.Add(new Slot(action, first, bindings.Count - first, IsDirection(action), false));
            }
        }

        foreach (var action in RequiredActions)
        {
            if (!slots.Exists(slot => slot.Action == action))
            {
                throw Refused(mapping, $"UI action '{action}' is required and binds no input.");
            }
        }

        foreach (var key in FallbackKeys)
        {
            if (!IsKeyBound(bindings, key))
            {
                InputActionMapper.TryMapKeyboardAction(key, false, out var action);
                bindings.Add(new SlotBinding(slots.Count, new KeyButton(key), null, 0));
                slots.Add(new Slot(action, bindings.Count - 1, 1, false, key == Keys.Tab));
            }
        }

        return slots.ToArray();
    }

    private static NamedEntry[] BuildNamedEntries(MGDesktop desktop, ButtonsMapping mapping, PlayerIndex[] gamePads)
    {
        var entries = new List<NamedEntry>(mapping.Buttons.Count);
        var inputs = new List<NamedInput>();

        foreach (var entry in mapping.Buttons)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            inputs.Clear();
            AddNamedInput(inputs, desktop, entry, entry.KeyButton, gamePads);
            AddNamedInput(inputs, desktop, entry, entry.AlternativeKeyButton, gamePads);
            foreach (var binding in entry.AdditionalBindings)
            {
                if (!binding.IsHalfAxis)
                {
                    AddNamedInput(inputs, desktop, entry, binding.KeyButton, gamePads);
                }
            }

            entries.Add(new NamedEntry(entry.Name, inputs.ToArray(), GamePadCount(gamePads)));
        }

        return entries.ToArray();
    }

    /// <summary>
    /// Adds the input when the UI reads it: not when it binds nothing or is a mouse button. A gamepad button is added once per
    /// chosen gamepad; with no choice, only when the entry names the UI's gamepad.
    /// </summary>
    private static void AddNamedInput(List<NamedInput> inputs, MGDesktop desktop, InputMapping entry, KeyButton input, PlayerIndex[] gamePads)
    {
        bool isRead = input?.InputDevice switch
        {
            InputDevices.Keyboard => input.Key != Keys.None,
            InputDevices.GamePad => input.GamePadButton != 0 && (gamePads != null || entry.GamePadNumber == desktop.InputTracker.GamePad.PlayerIndex),
            _ => false,
        };

        if (!isRead)
        {
            return;
        }

        int count = ReadCount(input, gamePads);
        for (int gamePad = 0; gamePad < count; gamePad++)
        {
            inputs.Add(new NamedInput(input, gamePad));
        }
    }

    private static void AddKeyButton(List<SlotBinding> bindings, int slot, KeyButton input, PlayerIndex[] gamePads)
    {
        if (input == null)
        {
            return;
        }

        int count = ReadCount(input, gamePads);
        for (int gamePad = 0; gamePad < count; gamePad++)
        {
            bindings.Add(new SlotBinding(slot, input, null, gamePad));
        }
    }

    private static int GamePadCount(PlayerIndex[] gamePads) => gamePads?.Length ?? 1;

    /// <summary>How many times an input is read: once per gamepad for a button, once for a key.</summary>
    private static int ReadCount(KeyButton input, PlayerIndex[] gamePads)
        => input.InputDevice == InputDevices.GamePad ? GamePadCount(gamePads) : 1;

    private static bool IsKeyBound(List<SlotBinding> bindings, Keys key)
    {
        foreach (var binding in bindings)
        {
            if (binding.KeyButton is { InputDevice: InputDevices.Keyboard } input && input.KeyOnLayout() == key)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>An exact name of a UI action: a number parses as an enum too, and <c>Pause</c> is not for the UI.</summary>
    private static bool TryGetUIAction(string name, out InputAction action)
    {
        action = default;
        return !string.IsNullOrEmpty(name)
               && Enum.IsDefined(typeof(InputAction), name)
               && Enum.TryParse(name, out action)
               && action.IsUIAction();
    }

    /// <summary>The input, or null when it binds nothing.</summary>
    private static KeyButton ReadInput(MGDesktop desktop, ButtonsMapping mapping, InputMapping entry, InputAction action, KeyButton input, PlayerIndex[] gamePads)
    {
        switch (input?.InputDevice)
        {
            case InputDevices.Keyboard:
                return input.Key != Keys.None ? input : null;

            case InputDevices.GamePad:
                if (input.GamePadButton == 0)
                {
                    return null;
                }

                CheckGamePad(desktop, mapping, entry, action, gamePads);
                return input;

            case InputDevices.Mouse:
                throw Refused(mapping, $"UI action '{action}' binds a mouse button, which the UI does not read as an action.");

            default:
                return null;
        }
    }

    /// <summary>A half axis moves the focus: only a direction takes one.</summary>
    private static InputBinding ReadHalfAxis(MGDesktop desktop, ButtonsMapping mapping, InputMapping entry, InputAction action, InputBinding binding, int index, PlayerIndex[] gamePads)
    {
        if (!IsDirection(action))
        {
            throw Refused(
                mapping,
                $"UI action '{action}' binds the half axis {binding.AnalogAxis} in additional_bindings[{index}]: only a direction takes a half axis.");
        }

        CheckGamePad(desktop, mapping, entry, action, gamePads);
        return binding;
    }

    /// <summary>Once the project chose its gamepads, the one an action names says nothing: it is read on all of them.</summary>
    private static void CheckGamePad(MGDesktop desktop, ButtonsMapping mapping, InputMapping entry, InputAction action, PlayerIndex[] gamePads)
    {
        if (gamePads == null && entry.GamePadNumber != desktop.InputTracker.GamePad.PlayerIndex)
        {
            throw Refused(
                mapping,
                $"UI action '{action}' reads gamepad {entry.GamePadNumber}, but the UI reads gamepad {desktop.InputTracker.GamePad.PlayerIndex}.");
        }
    }

    private static bool IsDirection(InputAction action)
        => action is InputAction.NavigateUp or InputAction.NavigateDown or InputAction.NavigateLeft or InputAction.NavigateRight;

    private static void CheckRepeat(ButtonsMapping mapping)
    {
        if (mapping.RepeatInitialDelayMs < 0)
        {
            throw Refused(mapping, $"'repeat_initial_delay_ms' is {mapping.RepeatInitialDelayMs}, and cannot be negative.");
        }

        if (mapping.RepeatIntervalMs <= 0)
        {
            throw Refused(mapping, $"'repeat_interval_ms' is {mapping.RepeatIntervalMs}, and must be positive.");
        }
    }

    private static InvalidOperationException Refused(ButtonsMapping mapping, string problem)
        => new($"UI input mapping '{(string.IsNullOrEmpty(mapping.FileName) ? mapping.Name : mapping.FileName)}': {problem}");

    /// <summary>One named entry of the mapping and what was read of it on the last update.</summary>
    private sealed class NamedEntry
    {
        public NamedEntry(string name, NamedInput[] inputs, int gamePadCount)
        {
            Name = name;
            Inputs = inputs;
            IsIgnored = new bool[gamePadCount];
        }

        public string Name { get; }

        /// <summary>The keys and buttons the UI reads for this entry.</summary>
        public NamedInput[] Inputs { get; }

        /// <summary>
        /// For each gamepad, held at the start, or during a suspension: it counts once it has been released. The keys go with
        /// the first gamepad.
        /// </summary>
        public bool[] IsIgnored { get; }

        public bool WasCounted { get; set; }

        public bool Pressed { get; set; }
    }

    /// <summary>A key or a button of a named entry, and the index of the gamepad it is read on, 0 for a key.</summary>
    private readonly record struct NamedInput(KeyButton KeyButton, int GamePad);

    /// <summary>
    /// One binding while the slots are built: a key button or a half axis, the slot it gives, and the index of the gamepad it
    /// is read on, 0 for a key.
    /// </summary>
    private readonly record struct SlotBinding(int Slot, KeyButton KeyButton, InputBinding HalfAxis, int GamePad);

    /// <summary>One action and the range of bindings that give it. <see cref="BindingCount"/> is never 0.</summary>
    private sealed class Slot
    {
        public Slot(InputAction action, int firstBinding, int bindingCount, bool repeats, bool followsShift)
        {
            Action = action;
            FirstBinding = firstBinding;
            BindingCount = bindingCount;
            Repeats = repeats;
            FollowsShift = followsShift;
            Axis = action switch
            {
                InputAction.NavigateUp or InputAction.NavigateDown => DirectionAxis.Vertical,
                InputAction.NavigateLeft or InputAction.NavigateRight => DirectionAxis.Horizontal,
                _ => DirectionAxis.None,
            };
        }

        public InputAction Action { get; }

        public int FirstBinding { get; }

        public int BindingCount { get; }

        public bool Repeats { get; }

        /// <summary>True when the mapper decides the action from Shift, which is the case of a fallback Tab.</summary>
        public bool FollowsShift { get; }

        /// <summary>The axis of a direction, <see cref="DirectionAxis.None"/> for every other action.</summary>
        public DirectionAxis Axis { get; }
    }

    private enum DirectionAxis
    {
        None,
        Vertical,
        Horizontal,
    }
}
