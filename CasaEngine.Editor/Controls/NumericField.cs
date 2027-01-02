using System;
using System.Globalization;
using CasaEngine.Editor.Inspector;
using MGUI.Core.UI;
using Thickness = MonoGame.Extended.Thickness;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Helpers;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// A compound numeric field composed of an optional label, a text box, and two +/- buttons.
/// Supports float values with configurable Min, Max, Step and scroll-wheel increment.
/// </summary>
public class NumericField : MGStackPanel
{
    private readonly MGTextBlock _labelElement;
    private readonly MGTextBox _textBox;
    private readonly MGButton _downButton;
    private readonly MGButton _upButton;

    private float _value;
    private bool _suppressTextChanged;
    private bool _hasFocus;

    // -------------------------------------------------------------------------
    // Properties
    // -------------------------------------------------------------------------

    public float Min { get; set; } = float.MinValue;
    public float Max { get; set; } = float.MaxValue;
    public float Step { get; set; } = 1f;
    internal bool AcceptsMouseScrollWheel { get; set; } = true;

    public float Value
    {
        get => _value;
        set => SetValue(value, notify: true);
    }

    public string Label
    {
        get => _labelElement.Text;
        set
        {
            _labelElement.Text = value;
            _labelElement.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    // -------------------------------------------------------------------------
    // Events
    // -------------------------------------------------------------------------

    public event EventHandler<float> ValueChanged;

    internal MGTextBox TextBox => _textBox;

    /// <summary>The field holds an integer: a typed text that is not one ("1,5") is refused. While the field has the keyboard focus its
    /// text is read only when Enter is pressed or the field is left, and Escape puts the value back, so that the "1" typed before a refused comma changes nothing.</summary>
    internal bool IsInteger { get; set; }

    // -------------------------------------------------------------------------
    // Constructor
    // -------------------------------------------------------------------------

    public NumericField(MGWindow window, string label = "", float min = float.MinValue, float max = float.MaxValue, float step = 1f)
        : base(window, Orientation.Horizontal)
    {
        Min = min;
        Max = max;
        Step = step;
        Spacing = 2;

        // Label
        _labelElement = new MGTextBlock(window, label)
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
            Visibility = string.IsNullOrEmpty(label) ? Visibility.Collapsed : Visibility.Visible
        };

        // Down button (−)
        _downButton = new MGButton(window, _ =>
        {
            SetValue(_value - Step, notify: true);
        });
        _downButton.SetContent(new MGTextBlock(window, "−") { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
        _downButton.MinWidth = 20;
        _downButton.PreferredWidth = 20;

        // Text box
        _textBox = new NumberTextBox(window, OnFocusChanged, TryCancelTyping)
        {
            MinWidth = 60,
            HasStableTextFootprint = true,
            AcceptsReturn = false,
            AcceptsTab = false,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        _textBox.TextChanged += OnTextBoxTextChanged;
        _textBox.KeyboardHandler.Pressed += OnKeyPressed;

        // Scroll wheel on text box
        _textBox.MouseHandler.Scrolled += OnScrolled;

        // Up button (+)
        _upButton = new MGButton(window, _ =>
        {
            SetValue(_value + Step, notify: true);
        });
        _upButton.SetContent(new MGTextBlock(window, "+") { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
        _upButton.MinWidth = 20;
        _upButton.PreferredWidth = 20;

        TryAddChild(_labelElement);
        TryAddChild(_downButton);
        TryAddChild(_textBox);
        TryAddChild(_upButton);

        // Initialise display
        SetValue(0f, notify: false);
    }

    // -------------------------------------------------------------------------
    // Internal helpers
    // -------------------------------------------------------------------------

    private void SetValue(float raw, bool notify)
    {
        float clamped = Math.Clamp(raw, Min, Max);
        string text = clamped.ToString("G7", CultureInfo.InvariantCulture);
        if (_value == clamped && string.Equals(_textBox.Text, text, StringComparison.Ordinal))
        {
            return;
        }

        float previousValue = _value;
        _value = clamped;

        _suppressTextChanged = true;
        _textBox.SetText(text, SuppressLayoutChanged: true);
        _suppressTextChanged = false;

        if (notify && previousValue != _value)
        {
            ValueChanged?.Invoke(this, _value);
        }
    }

    private void OnTextBoxTextChanged(object sender, EventArgs<string> e)
    {
        if (_suppressTextChanged || (IsInteger && _hasFocus))
        {
            return;
        }

        if (TryRead(e.NewValue, out float parsed))
        {
            float clamped = Math.Clamp(parsed, Min, Max);
            if (_value != clamped)
            {
                _value = clamped;
                ValueChanged?.Invoke(this, _value);
            }
        }
        // Invalid text: silently ignore — value stays unchanged
    }

    private bool TryRead(string text, out float value)
    {
        if (!IsInteger)
        {
            return EditorNumberText.TryReadFloat(text, out value);
        }

        bool read = EditorNumberText.TryReadInt(text, out int integer);
        value = integer;
        return read;
    }

    private void OnFocusChanged(bool gained)
    {
        _hasFocus = gained;
        if (gained)
        {
            return;
        }

        if (IsInteger)
        {
            CommitText();
        }
        else if (_textBox.Text.Contains(','))
        {
            // A field that is left shows its value with a point, whatever separator was typed, and a refused comma goes away.
            SetValue(_value, notify: false);
        }
    }

    private void OnKeyPressed(object sender, BaseKeyPressedEventArgs e)
    {
        if (IsInteger && _hasFocus && e.Key == Keys.Enter && (!e.IsHandled || ReferenceEquals(e.HandledBy, _textBox)))
        {
            CommitText();
            e.SetHandledBy(_textBox, false);
        }
    }

    // Escape on an integer being typed: the number is not taken yet, put the value of before back.
    private bool TryCancelTyping()
    {
        if (!IsInteger || !_hasFocus || string.Equals(_textBox.Text, _value.ToString("G7", CultureInfo.InvariantCulture), StringComparison.Ordinal))
        {
            return false;
        }

        SetValue(_value, notify: false);
        return true;
    }

    // Takes the typed text of an integer field, or puts the value back when it is not an integer.
    private void CommitText()
    {
        SetValue(TryRead(_textBox.Text, out float parsed) ? parsed : _value, notify: true);
    }

    private void OnScrolled(object sender, BaseMouseScrolledEventArgs e)
    {
        if (!AcceptsMouseScrollWheel)
        {
            return;
        }

        float delta = e.ScrollWheelDelta > 0 ? Step : -Step;
        SetValue(_value + delta, notify: true);
    }

    /// <summary>The box of the field, which says when it gets or loses the keyboard focus.</summary>
    private sealed class NumberTextBox(MGWindow window, Action<bool> focusChanged, Func<bool> tryCancelTyping) : MGTextBox(window)
    {
        public override bool TryHandleNavigationAction(UINavigationAction action)
            => (action == UINavigationAction.Cancel && tryCancelTyping()) || base.TryHandleNavigationAction(action);

        protected internal override void OnKeyboardFocusChanged(bool gained)
        {
            base.OnKeyboardFocusChanged(gained);
            focusChanged(gained);
        }
    }
}
