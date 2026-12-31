using CasaEngine.Engine.Input;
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
/// <b>Why the states are injected:</b> repeat has to be proved on a gamepad, and a test has none. See
/// <see cref="Update(TimeSpan, Func{KeyButton, bool}, Func{AnalogAxis, float})"/>.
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
    private readonly Func<KeyButton, bool> _isHeldOnDevices;
    private readonly Func<AnalogAxis, float> _readAxisOnDevices;

    /// <summary>Builds the navigation of <paramref name="desktop"/> from <paramref name="mapping"/>.</summary>
    /// <exception cref="InvalidOperationException">The mapping is refused. The message names it and the problem.</exception>
    public UINavigationInput(MGDesktop desktop, ButtonsMapping mapping)
    {
        ArgumentNullException.ThrowIfNull(desktop);
        ArgumentNullException.ThrowIfNull(mapping);

        CheckRepeat(mapping);

        _desktop = desktop;
        _repeatInitialDelay = TimeSpan.FromMilliseconds(mapping.RepeatInitialDelayMs ?? DefaultRepeatInitialDelayMs);
        _repeatInterval = TimeSpan.FromMilliseconds(mapping.RepeatIntervalMs ?? DefaultRepeatIntervalMs);
        _isHeldOnDevices = IsHeldOnDevices;
        _readAxisOnDevices = ReadAxisOnDevices;

        var bindings = new List<SlotBinding>();
        _slots = BuildSlots(desktop, mapping, bindings);
        _namedEntries = BuildNamedEntries(desktop, mapping);

        _keyButtons = new KeyButton[bindings.Count];
        _halfAxes = new InputBinding[bindings.Count];
        _slotOfBinding = new int[bindings.Count];
        for (int i = 0; i < bindings.Count; i++)
        {
            _keyButtons[i] = bindings[i].KeyButton;
            _halfAxes[i] = bindings[i].HalfAxis;
            _slotOfBinding[i] = bindings[i].Slot;
        }

        _heldBindings = new bool[bindings.Count];
        _readBindings = new bool[bindings.Count];
        _ignoredBindings = new bool[bindings.Count];

        desktop.UseRawNavigationInput = false;
    }

    /// <summary>
    /// Called with no argument when <see cref="InputAction.Cancel"/> went through the desktop and nothing consumed it,
    /// such as an open combo box. What it means is up to the owner: <see cref="UIRoot"/> tells a data-driven top screen or a
    /// screen written in code that is an <see cref="IUIScreenCancelHandler"/> (ADR-0420).
    /// </summary>
    public Action CancelNotHandled { get; set; }

    /// <summary>
    /// Called for each press of <see cref="InputAction.Submit"/> or <see cref="InputAction.Cancel"/> (phase
    /// <see cref="InputActionPhase.Pressed"/>, never a repeat), before the desktop sees the action. When it returns
    /// true the action is consumed: the desktop does not get it and <see cref="CancelNotHandled"/> is not called.
    /// </summary>
    public Func<bool> SubmitOrCancelPressed { get; set; }

    /// <summary>
    /// The same, called with the action after <see cref="SubmitOrCancelPressed"/> when that one did not consume it (ADR-0446).
    /// When it returns true the action is consumed. A caller passes a delegate it keeps: it is called on a frame path.
    /// </summary>
    public Func<InputAction, bool> SubmitOrCancelActionPressed { get; set; }

    /// <summary>The key or button of the press being sent, for <see cref="SubmitOrCancelActionPressed"/>; null outside of it.</summary>
    internal KeyButton PressedInput { get; private set; }

    /// <summary>Set by <see cref="SubmitOrCancelActionPressed"/> for the press being sent: the devices to hide it from when the
    /// desktop handles it.</summary>
    internal InputComponent HideFromWhenHandled { get; set; }

    /// <summary>The gamepad the UI reads.</summary>
    internal PlayerIndex GamePad => _desktop.InputTracker.GamePad.PlayerIndex;

    /// <summary>
    /// While true, nothing goes from here to the desktop, so a focus that exists stays where it is (ADR-0081). The
    /// desktop's own auto-focus does not stop: with nothing focused, a key for the interface or a button gives the focus
    /// (MGUI ADR-0062). The devices are
    /// still read: an input held here counts as one held when this object was built, so it fires nothing once this
    /// turns false, until it is released.
    /// </summary>
    public bool IsSuspended { get; set; }

    /// <summary>The same for <see cref="InputAction.Submit"/> alone. Null, the default: it follows <see cref="IsSuspended"/>.</summary>
    internal bool? IsSubmitSuspended { get; set; }

    /// <summary>
    /// The directions that move the focus (ADR-0337). A binding of another direction sends nothing and does not repeat;
    /// one held while its direction is left out counts once it has been released, as through a suspension.
    /// <see cref="UIScreenNavigationDirections.All"/> by default.
    /// </summary>
    public UIScreenNavigationDirections NavigationDirections { get; set; }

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
    /// such entry. Only the keys and buttons of an entry count, from the keyboard or the UI's gamepad: a half axis or a
    /// mouse button of the entry is never pressed here.
    /// </summary>
    public bool WasEntryPressed(string name) => FindNamedEntry(name)?.Pressed == true;

    /// <summary>Reads the devices through the desktop's input tracker, and acts on what changed.</summary>
    /// <param name="now">The total elapsed time of the frame.</param>
    public void Update(TimeSpan now) => Update(now, _isHeldOnDevices, _readAxisOnDevices);

    /// <summary>The same, with the key buttons read through <paramref name="isHeld"/> and every axis at rest.</summary>
    /// <param name="now">The total elapsed time of the frame.</param>
    /// <param name="isHeld">Whether a key button is held. A caller on a frame path passes a delegate it keeps.</param>
    internal void Update(TimeSpan now, Func<KeyButton, bool> isHeld) => Update(now, isHeld, AxesAtRest);

    /// <summary>The same, with the key buttons read through <paramref name="isHeld"/> and the axes through <paramref name="readAxis"/>.</summary>
    /// <param name="now">The total elapsed time of the frame.</param>
    /// <param name="isHeld">Whether a key button is held. A caller on a frame path passes a delegate it keeps.</param>
    /// <param name="readAxis">The value of a gamepad axis, from -1 to 1. A caller on a frame path passes a delegate it keeps.</param>
    internal void Update(TimeSpan now, Func<KeyButton, bool> isHeld, Func<AnalogAxis, float> readAxis)
    {
        var read = _readBindings;
        ReadBindings(read, _heldBindings, isHeld, readAxis);

        bool ignoresWhatIsHeld = !_hasReadDevices || IsSuspended;
        bool ignoresHeldSubmit = !_hasReadDevices || (IsSubmitSuspended ?? IsSuspended);
        UpdateNamedEntries(isHeld, ignoresWhatIsHeld);
        _hasReadDevices = true;

        bool hasChanged = false;
        bool isRepeatingHeld = false;
        var held = _heldBindings;

        for (int i = 0; i < read.Length; i++)
        {
            var slot = _slots[_slotOfBinding[i]];
            bool isIgnored = slot.Action == InputAction.Submit ? ignoresHeldSubmit : ignoresWhatIsHeld;
            if (read[i] && (isIgnored || !IsAccepted(slot)))
            {
                _ignoredBindings[i] = true;
            }

            _ignoredBindings[i] &= read[i];
            read[i] &= !_ignoredBindings[i];

            hasChanged |= read[i] != held[i];
            isRepeatingHeld |= read[i] && slot.Repeats;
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
            bool held = false;
            for (int j = 0; j < entry.Inputs.Length && !held; j++)
            {
                held = isHeld(entry.Inputs[j]);
            }

            entry.IsIgnored = (entry.IsIgnored || resetIgnored) && held;
            bool counted = held && !entry.IsIgnored;
            entry.Pressed = counted && !entry.WasCounted;
            entry.WasCounted = counted;
        }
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
           || UIScreenNavigationDirectionsNames.Accepts(NavigationDirections, slot.Axis == DirectionAxis.Vertical);

    private void ReadBindings(bool[] read, bool[] held, Func<KeyButton, bool> isHeld, Func<AnalogAxis, float> readAxis)
    {
        for (int i = 0; i < read.Length; i++)
        {
            // A half axis held on the last frame, or ignored until released, is released below its release point (ADR-0338).
            var halfAxis = _halfAxes[i];
            read[i] = halfAxis != null
                ? halfAxis.IsHeldAt(readAxis(halfAxis.AnalogAxis), held[i] || _ignoredBindings[i])
                : isHeld(_keyButtons[i]);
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
        if (slot.FollowsShift && key is { } shifted)
        {
            InputActionMapper.TryMapKeyboardAction(shifted, isHeld(LeftShift) || isHeld(RightShift), out action);
        }

        if (!isRepeat && action is InputAction.Submit or InputAction.Cancel)
        {
            PressedInput = input;
            bool isConsumed = SubmitOrCancelPressed?.Invoke() == true || SubmitOrCancelActionPressed?.Invoke(action) == true;
            PressedInput = null;
            if (isConsumed)
            {
                return;
            }
        }

        var context = new InputActionContext(
            key.HasValue ? InputActionSource.Keyboard : InputActionSource.GamePad,
            isRepeat ? InputActionPhase.Repeated : InputActionPhase.Pressed,
            now,
            isRepeat,
            key);

        InputComponent hideFrom = HideFromWhenHandled;
        HideFromWhenHandled = null;
        bool isHandled = _desktop.TryHandleInputAction(new InputActionEvent(action, context));
        if (isHandled)
        {
            hideFrom?.HideUntilReleased(input, GamePad);
        }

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

    private bool IsHeldOnDevices(KeyButton input)
        => input.InputDevice switch
        {
            InputDevices.Keyboard => _desktop.InputTracker.Keyboard.CurrentState.IsKeyDown(input.KeyOnLayout()),
            InputDevices.GamePad => _desktop.InputTracker.GamePad.CurrentState.IsButtonDown(input.GamePadButton),
            _ => false,
        };

    private float ReadAxisOnDevices(AnalogAxis axis)
        => InputBinding.ReadGamePadAxis(axis, _desktop.InputTracker.GamePad.CurrentState);

    private static Slot[] BuildSlots(MGDesktop desktop, ButtonsMapping mapping, List<SlotBinding> bindings)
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
            AddKeyButton(bindings, slots.Count, ReadInput(desktop, mapping, entry, action, entry.KeyButton));
            AddKeyButton(bindings, slots.Count, ReadInput(desktop, mapping, entry, action, entry.AlternativeKeyButton));

            for (int i = 0; i < entry.AdditionalBindings.Count; i++)
            {
                var binding = entry.AdditionalBindings[i];
                if (binding.IsHalfAxis)
                {
                    bindings.Add(new SlotBinding(slots.Count, null, ReadHalfAxis(desktop, mapping, entry, action, binding, i)));
                }
                else
                {
                    AddKeyButton(bindings, slots.Count, ReadInput(desktop, mapping, entry, action, binding.KeyButton));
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
                bindings.Add(new SlotBinding(slots.Count, new KeyButton(key), null));
                slots.Add(new Slot(action, bindings.Count - 1, 1, false, key == Keys.Tab));
            }
        }

        return slots.ToArray();
    }

    private static NamedEntry[] BuildNamedEntries(MGDesktop desktop, ButtonsMapping mapping)
    {
        var entries = new List<NamedEntry>(mapping.Buttons.Count);
        var inputs = new List<KeyButton>();

        foreach (var entry in mapping.Buttons)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            inputs.Clear();
            AddNamedInput(inputs, desktop, entry, entry.KeyButton);
            AddNamedInput(inputs, desktop, entry, entry.AlternativeKeyButton);
            foreach (var binding in entry.AdditionalBindings)
            {
                if (!binding.IsHalfAxis)
                {
                    AddNamedInput(inputs, desktop, entry, binding.KeyButton);
                }
            }

            entries.Add(new NamedEntry(entry.Name, inputs.ToArray()));
        }

        return entries.ToArray();
    }

    /// <summary>Adds the input when the UI reads it: not when it binds nothing, is a mouse button, or reads another gamepad than the UI's.</summary>
    private static void AddNamedInput(List<KeyButton> inputs, MGDesktop desktop, InputMapping entry, KeyButton input)
    {
        bool isRead = input?.InputDevice switch
        {
            InputDevices.Keyboard => input.Key != Keys.None,
            InputDevices.GamePad => input.GamePadButton != 0 && entry.GamePadNumber == desktop.InputTracker.GamePad.PlayerIndex,
            _ => false,
        };

        if (isRead)
        {
            inputs.Add(input);
        }
    }

    private static void AddKeyButton(List<SlotBinding> bindings, int slot, KeyButton input)
    {
        if (input != null)
        {
            bindings.Add(new SlotBinding(slot, input, null));
        }
    }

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
    private static KeyButton ReadInput(MGDesktop desktop, ButtonsMapping mapping, InputMapping entry, InputAction action, KeyButton input)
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

                CheckGamePad(desktop, mapping, entry, action);
                return input;

            case InputDevices.Mouse:
                throw Refused(mapping, $"UI action '{action}' binds a mouse button, which the UI does not read as an action.");

            default:
                return null;
        }
    }

    /// <summary>A half axis moves the focus: only a direction takes one.</summary>
    private static InputBinding ReadHalfAxis(MGDesktop desktop, ButtonsMapping mapping, InputMapping entry, InputAction action, InputBinding binding, int index)
    {
        if (!IsDirection(action))
        {
            throw Refused(
                mapping,
                $"UI action '{action}' binds the half axis {binding.AnalogAxis} in additional_bindings[{index}]: only a direction takes a half axis.");
        }

        CheckGamePad(desktop, mapping, entry, action);
        return binding;
    }

    private static void CheckGamePad(MGDesktop desktop, ButtonsMapping mapping, InputMapping entry, InputAction action)
    {
        if (entry.GamePadNumber != desktop.InputTracker.GamePad.PlayerIndex)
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

    /// <summary>One binding while the slots are built: a key button or a half axis, and the slot it gives.</summary>
    /// <summary>One named entry of the mapping and what was read of it on the last update.</summary>
    private sealed class NamedEntry
    {
        public NamedEntry(string name, KeyButton[] inputs)
        {
            Name = name;
            Inputs = inputs;
        }

        public string Name { get; }

        /// <summary>The keys and buttons the UI reads for this entry.</summary>
        public KeyButton[] Inputs { get; }

        /// <summary>Held at the start, or during a suspension: it counts once it has been released.</summary>
        public bool IsIgnored { get; set; }

        public bool WasCounted { get; set; }

        public bool Pressed { get; set; }
    }

    private readonly record struct SlotBinding(int Slot, KeyButton KeyButton, InputBinding HalfAxis);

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
