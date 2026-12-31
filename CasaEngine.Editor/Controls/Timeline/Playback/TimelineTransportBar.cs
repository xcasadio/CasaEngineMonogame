#nullable enable

using System;
using System.Globalization;
using CasaEngine.EditorServices.Cutscenes;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls.Timeline.Playback;

/// <summary>
/// The playback bar above a timeline (ADR-0550): start, previous image, play or pause, next image, end, loop, the time (typed
/// in seconds or in images), the duration, the speed and the state with its cancel button. It wraps when the width is missing.
/// <see cref="Update"/> is called on every frame and allocates nothing while nothing changes.
/// </summary>
internal sealed class TimelineTransportBar
{
    private const string NoDocumentReason = "No document is open.";

    /// <summary>The height of the playback buttons (a 14 pixel icon, its padding and border): every element of the bar takes it.</summary>
    internal const int ControlHeight = 20;

    private readonly MGWindow _window;
    private readonly MGWrapPanel _root;
    private readonly MGWrapPanel _extras;
    private readonly MGButton _start;
    private readonly MGButton _previous;
    private readonly MGButton _play;
    private readonly MGButton _next;
    private readonly MGButton _end;
    private readonly MGToggleButton _loop;
    private readonly MGTextBox _time;
    private readonly MGButton _unit;
    private readonly MGTextBlock _unitText;
    private readonly MGTextBlock _duration;
    private readonly MGContentPresenter _durationHost;
    private readonly MGComboBox<string> _speed;
    private readonly MGTextBlock _state;
    private readonly MGButton _cancel;
    private readonly string[] _speedLabels;
    private readonly MGElement _playIcon;
    private readonly MGElement _pauseIcon;

    private ITimelineTransport? _transport;
    private TimelineControl? _timeline;
    private bool _framesUnit;
    private bool _syncing;
    private string _message = string.Empty;

    // What is shown, to rebuild a text only when it changes.
    private bool _stale = true;
    private string? _shownReason;
    private TimelineTransportStatus _shownStatus;
    private long _shownTime;
    private long _shownDuration;
    private bool _shownFramesUnit;
    private string _durationText = string.Empty;
    private bool _wasTyping;
    private bool _shownLoop;
    private float _shownSpeed;
    private int _shownProgress;
    private string? _shownMessage;

    public TimelineTransportBar(MGWindow window)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _root = new MGWrapPanel(window)
        {
            Spacing = 4,
            Margin = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        _start = AddButton(Icon(EditorIcons.SkipBack, "|<"), "Start (Home)", t => t.GoToStart());
        _previous = AddButton(Icon(EditorIcons.StepBack, "<|"), "Previous image (Left)", t => t.StepFrame(-1));
        _playIcon = Icon(EditorIcons.Play, "Play");
        _pauseIcon = Icon(EditorIcons.Pause, "Pause");
        _play = AddButton(_playIcon, "Play or pause (Space)", TimelineTransportCommands.PlayPause);
        _next = AddButton(Icon(EditorIcons.StepForward, "|>"), "Next image (Right)", t => t.StepFrame(1));
        _end = AddButton(Icon(EditorIcons.SkipForward, ">|"), "End (End)", TimelineTransportCommands.GoToEnd);

        _loop = new MGToggleButton(window) { Padding = new Thickness(6, 2, 6, 2) };
        Fit(_loop);
        _loop.SetContent(Icon(EditorIcons.Repeat, "Loop"));
        SetToolTip(_loop, "Loop the preview");
        _loop.OnCheckStateChanged += (_, args) =>
        {
            if (!_syncing && _transport is { UnavailableReason: null } transport)
            {
                transport.SetLoop(args.NewValue);
                Refresh();
                FocusTimeline();
            }
        };
        _root.TryAddChild(_loop);

        _time = new MGTextBox(window)
        {
            MinWidth = 64,
            AcceptsReturn = false,
            AcceptsTab = false,
            HasStableTextFootprint = true,
            // One pixel up: with the editor's font the text of a box sits one pixel lower than the text of its neighbours.
            Padding = new Thickness(4, -1, 4, 1),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        Fit(_time);
        _time.KeyboardHandler.Pressed += OnTimeKeyPressed;
        SetToolTip(_time, "Current time: type a value and press Enter");
        _root.TryAddChild(_time);

        _unitText = new MGTextBlock(window, "s");
        _unit = AddButton(_unitText, "Show seconds or images", null);
        FitText(_unit);
        _unit.AddCommandHandler((_, _) =>
        {
            _framesUnit = !_framesUnit;
            Refresh(force: true);
            FocusTimeline();
        });

        _duration = new MGTextBlock(window, string.Empty) { VerticalAlignment = VerticalAlignment.Center };
        _durationHost = new MGContentPresenter(window);
        _durationHost.SetContent(_duration);
        Fit(_durationHost);
        _root.TryAddChild(_durationHost);

        var speeds = CutscenePreviewTransport.SupportedSpeeds;
        _speedLabels = new string[speeds.Count];
        for (int index = 0; index < speeds.Count; index++)
        {
            _speedLabels[index] = string.Create(CultureInfo.InvariantCulture, $"x{speeds[index]}");
        }

        _speed = new MGComboBox<string>(window) { MinWidth = 72, Padding = new Thickness(0) };
        Fit(_speed);
        _speed.DropdownItemTemplate = item =>
        {
            var button = _speed.CreateDefaultDropdownButton();
            button.SetContent(item);
            return button;
        };
        _speed.SelectedItemTemplate = item => new MGTextBlock(window, item)
        {
            Padding = new Thickness(4, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _speed.SetItemsSource(_speedLabels);
        _speed.SelectedItemChanged += (_, args) => OnSpeedChanged(args.NewValue);
        SetToolTip(_speed, "Preview speed");
        _root.TryAddChild(_speed);

        _extras = new MGWrapPanel(window) { Spacing = 4 };
        _root.TryAddChild(_extras);

        _state = new MGTextBlock(window, string.Empty) { VerticalAlignment = VerticalAlignment.Center, WrapText = true };
        // A long reason wraps: the line may then be taller than the buttons, never cut.
        var stateHost = new MGContentPresenter(window) { MinHeight = ControlHeight };
        stateHost.SetContent(_state);
        _root.TryAddChild(stateHost);
        _cancel = AddButton(new MGTextBlock(window, "Cancel seek"), "Stop the move (Escape)", t => t.CancelSeek());
        FitText(_cancel);
        _cancel.Visibility = Visibility.Collapsed;

        Refresh(force: true);
    }

    public MGElement Element => _root;

    /// <summary>The preview of the active document, or null.</summary>
    public ITimelineTransport? Transport
    {
        get => _transport;
        set
        {
            _transport = value;
            Refresh(force: true);
        }
    }

    /// <summary>The timeline under the bar: it takes the focus back after a click, so that Space does not press a button again.</summary>
    public TimelineControl? Timeline
    {
        set => _timeline = value;
    }

    /// <summary>What a panel wants to say (a refused edit), shown when the preview has nothing else to say.</summary>
    public string Message
    {
        get => _message;
        set
        {
            _message = value ?? string.Empty;
            Refresh();
        }
    }

    /// <summary>The place for what belongs to one document only (the sound of a cutscene, its armed inputs).</summary>
    public MGWrapPanel Extras => _extras;

    /// <summary>Adds an element of one document to <see cref="Extras"/>, at the height of the playback buttons.</summary>
    public void AddExtra(MGElement element)
    {
        if (element is MGTextBlock text)
        {
            text.VerticalAlignment = VerticalAlignment.Center;
            var host = new MGContentPresenter(_window);
            host.SetContent(text);
            element = host;
        }

        Fit(element);
        if (element is MGButton { Content: MGTextBlock } button)
        {
            FitText(button);
        }

        _extras.TryAddChild(element);
    }

    // A line of text with the paddings of a button and of a text block is taller than the inside of the bar: it was cut at
    // the bottom. Both vertical paddings go, and the text is centred.
    private static void FitText(MGButton button)
    {
        button.Padding = new Thickness(button.Padding.Left, 0, button.Padding.Right, 0);
        var text = (MGTextBlock)button.Content;
        text.Padding = new Thickness(0);
        text.VerticalAlignment = VerticalAlignment.Center;
    }

    private static void Fit(MGElement element)
    {
        element.Margin = new Thickness(0);
        element.MinHeight = ControlHeight;
        element.PreferredHeight = ControlHeight;
        element.VerticalAlignment = VerticalAlignment.Center;
    }

    internal string TimeText => _time.Text;
    internal MGElement DurationElement => _durationHost;
    internal MGTextBox TimeBox => _time;
    internal string DurationText => _durationHost.Visibility == Visibility.Visible ? _duration.Text : string.Empty;
    internal string StateText => _state.Text;
    internal MGButton StartButton => _start;
    internal MGButton PreviousButton => _previous;
    internal MGButton PlayButton => _play;
    internal MGButton NextButton => _next;
    internal MGButton EndButton => _end;
    internal MGToggleButton LoopButton => _loop;
    internal MGButton UnitButton => _unit;
    internal MGButton CancelButton => _cancel;
    internal MGComboBox<string> SpeedCombo => _speed;
    internal bool ShowsPause => ReferenceEquals(_play.Content, _pauseIcon);

    public void Update()
    {
        // A field left without Enter shows the time of the preview again.
        bool typing = IsTyping;
        if (_wasTyping && !typing)
        {
            _stale = true;
        }

        _wasTyping = typing;
        Refresh();
    }

    private void Refresh(bool force = false)
    {
        // Called from the constructor before the last fields exist.
        if (_cancel == null)
        {
            return;
        }

        var transport = _transport;
        string? reason = transport == null ? NoDocumentReason : transport.UnavailableReason;
        var status = reason == null ? transport!.Status : TimelineTransportStatus.Paused;
        double frame = reason == null ? Math.Max(transport!.FrameSeconds, 1e-6) : 1d;
        double time = reason == null ? transport!.TimeSeconds : 0d;
        double? duration = reason == null ? transport!.DurationSeconds : null;
        long shownTime = Displayed(time, frame);
        long shownDuration = duration is { } d ? Displayed(d, frame) : -1;
        bool loop = reason == null && transport!.Loop;
        float speed = reason == null ? transport!.Speed : CutscenePreviewTransport.NormalSpeed;
        int progress = status == TimelineTransportStatus.Seeking ? (int)(Math.Clamp(transport!.SeekProgress, 0f, 1f) * 100) : -1;

        if (!force && !_stale && ReferenceEquals(reason, _shownReason) && status == _shownStatus && shownTime == _shownTime
            && shownDuration == _shownDuration && loop == _shownLoop && speed == _shownSpeed && progress == _shownProgress
            && ReferenceEquals(_message, _shownMessage))
        {
            return;
        }

        // The duration text does not follow the time: it is built again only when its own value or unit changes.
        if (shownDuration != _shownDuration || _framesUnit != _shownFramesUnit)
        {
            _durationText = shownDuration < 0 ? string.Empty : "/ " + Format(shownDuration);
            _shownFramesUnit = _framesUnit;
        }

        _stale = false;
        _shownReason = reason;
        _shownStatus = status;
        _shownTime = shownTime;
        _shownDuration = shownDuration;
        _shownLoop = loop;
        _shownSpeed = speed;
        _shownProgress = progress;
        _shownMessage = _message;

        bool available = reason == null;
        _start.IsEnabled = available;
        _previous.IsEnabled = available;
        _play.IsEnabled = available;
        _next.IsEnabled = available;
        _end.IsEnabled = available && duration != null;
        _loop.IsEnabled = available;
        _time.IsEnabled = available;
        _unit.IsEnabled = available;
        _speed.IsEnabled = available;

        var icon = status == TimelineTransportStatus.Paused ? _playIcon : _pauseIcon;
        if (!ReferenceEquals(_play.Content, icon))
        {
            _play.SetContent(icon);
        }

        _syncing = true;
        _loop.IsChecked = loop;
        _speed.SelectedItem = SpeedLabel(speed)!;
        _syncing = false;

        _unitText.Text = _framesUnit ? "frames" : "s";
        // What the user is typing is not replaced.
        if (!IsTyping)
        {
            _time.SetText(available ? Format(shownTime) : string.Empty);
        }

        _durationHost.Visibility = shownDuration < 0 ? Visibility.Collapsed : Visibility.Visible;
        _duration.Text = _durationText;
        _cancel.Visibility = progress >= 0 ? Visibility.Visible : Visibility.Collapsed;
        _state.Text = FTTokenizer.EscapeMarkdown(reason
            ?? (progress >= 0 ? string.Create(CultureInfo.InvariantCulture, $"Seeking {progress} %") : _message));
    }

    private bool IsTyping => _window.Desktop.FocusedKeyboardHandler == _time;

    /// <summary>The time in the unit shown: milliseconds or an image number.</summary>
    private long Displayed(double seconds, double frame)
        => (long)Math.Round(_framesUnit ? seconds / frame : seconds * 1000d);

    private string Format(long displayed)
        => _framesUnit ? displayed.ToString(CultureInfo.InvariantCulture) : (displayed / 1000d).ToString("0.000", CultureInfo.InvariantCulture);

    private string? SpeedLabel(float speed)
    {
        var speeds = CutscenePreviewTransport.SupportedSpeeds;
        for (int index = 0; index < speeds.Count; index++)
        {
            if (speeds[index] == speed)
            {
                return _speedLabels[index];
            }
        }

        return null;
    }

    private void OnSpeedChanged(string? label)
    {
        if (_syncing || label == null || _transport is not { UnavailableReason: null } transport)
        {
            return;
        }

        int index = Array.IndexOf(_speedLabels, label);
        if (index >= 0)
        {
            transport.SetSpeed(CutscenePreviewTransport.SupportedSpeeds[index]);
            Refresh();
            FocusTimeline();
        }
    }

    private void OnTimeKeyPressed(object? sender, MGUI.Shared.Input.Keyboard.BaseKeyPressedEventArgs e)
    {
        if (e.Key is not (Keys.Enter or Keys.Escape) || _transport is not { UnavailableReason: null } transport)
        {
            return;
        }

        if (e.Key == Keys.Enter && TryParseTime(_time.Text, transport, out double seconds))
        {
            transport.SeekTo(seconds);
        }

        e.SetHandledBy(_time, false);
        // The box shows the time of the preview again, whether the value was used or not.
        _time.SetText(Format(Displayed(transport.TimeSeconds, Math.Max(transport.FrameSeconds, 1e-6))));
        _stale = true;
        FocusTimeline();
    }

    private bool TryParseTime(string text, ITimelineTransport transport, out double seconds)
    {
        if (!double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
        {
            seconds = 0;
            return false;
        }

        seconds = Math.Max(0d, _framesUnit ? value * transport.FrameSeconds : value);
        if (transport.DurationSeconds is { } duration)
        {
            seconds = Math.Min(seconds, duration);
        }

        return true;
    }

    private void FocusTimeline() => _timeline?.Focus();

    private MGElement Icon(Texture2D? texture, string fallback)
    {
        var image = EditorIcons.AsImage(texture);
        return image == null
            ? new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(fallback)) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            : new MGImage(_window, image, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 14,
                PreferredHeight = 14,
                VerticalAlignment = VerticalAlignment.Center,
            };
    }

    private MGButton AddButton(MGElement content, string toolTip, Action<ITimelineTransport>? click)
    {
        var button = new MGButton(_window, _ =>
        {
            if (click != null && _transport is { UnavailableReason: null } transport)
            {
                click(transport);
                Refresh();
                FocusTimeline();
            }
        })
        {
            Padding = new Thickness(6, 2, 6, 2),
        };
        Fit(button);
        button.SetContent(content);
        SetToolTip(button, toolTip);
        _root.TryAddChild(button);
        return button;
    }

    private void SetToolTip(MGElement element, string text)
    {
        var toolTip = new MGToolTip(_window, element, 0, 0);
        toolTip.SetContent(new MGTextBlock(toolTip, text));
        element.ToolTip = toolTip;
    }
}
