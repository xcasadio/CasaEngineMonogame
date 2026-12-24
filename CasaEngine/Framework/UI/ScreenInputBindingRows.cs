using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;
using MGUI.Core.UI;
using MGUI.Shared.Input.Keyboard;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.UI;

/// <summary>
/// The <c>input_binding_rows</c> of a <see cref="DataDrivenScreen"/> (ADR-0464), resolved and checked once at load. A row is
/// a gamepad button and shows the action it carries. Confirming a row takes it, confirming another one exchanges their
/// actions, and a cancel or a reset of the setting by the screen releases the taken row. The images follow the setting whoever changes it. The two rows of an
/// exchange may each play an animation before their image changes, and one after.
/// </summary>
internal sealed class ScreenInputBindingRows
{
    private const string Field = "'input_binding_rows'";

    private readonly UserSettingsService _settings;
    private readonly string _setting;
    private readonly IReadOnlyList<string> _actions;

    // The image of each action, in the order of the actions of the setting.
    private readonly string[] _images;
    private readonly Row[] _rows;
    private readonly MGWindow _window;
    private readonly Func<bool> _acceptsInput;

    // What the player did since the last Update.
    private Row _confirmed;
    private bool _isCancelled;

    private Row _held;

    // The two rows of the exchange that plays, and what it plays.
    private Row _first;
    private Row _second;
    private Phase _phase;

    private ScreenInputBindingRows(
        UserSettingsService settings, UserSettingDefinition setting, string[] images, Row[] rows, MGWindow window, Func<bool> acceptsInput)
    {
        _settings = settings;
        _setting = setting.Name;
        _actions = setting.Actions;
        _images = images;
        _rows = rows;
        _window = window;
        _acceptsInput = acceptsInput;

        foreach (var row in rows)
        {
            row.Element.OnLeftClicked += (_, _) => RememberConfirm(row);

            // Hidden and not Collapsed: a marker keeps its place in the layout, like those of focus_markers.
            if (row.HeldMarker != null)
            {
                row.HeldMarker.Visibility = Visibility.Hidden;
            }
        }

        ShowActions();
        _settings.SettingChanged += OnSettingChanged;
    }

    /// <summary>True while a row is taken: a cancel releases it and does nothing else.</summary>
    public bool IsHolding => _held != null;

    /// <summary>True while the animations of an exchange play: the screen takes no input.</summary>
    public bool IsExchanging => _phase != Phase.None;

    /// <summary>Null when the envelope declares none.</summary>
    /// <param name="asset">The envelope.</param>
    /// <param name="window">The loaded window.</param>
    /// <param name="context">What the screen asks of the game.</param>
    /// <param name="parameters">The values the screen was opened with.</param>
    /// <param name="animations">The animations of <c>ui_animations</c> by name.</param>
    /// <param name="acceptsInput">False while the screen drops the clicks it gets.</param>
    /// <exception cref="InvalidOperationException">The rows are refused. The message does not name the envelope.</exception>
    public static ScreenInputBindingRows Read(
        UIScreenAsset asset,
        MGWindow window,
        UIScreenActionContext context,
        ScreenParameters parameters,
        IReadOnlyDictionary<string, DataDrivenScreen.ScreenAnimation> animations,
        Func<bool> acceptsInput)
    {
        if (asset.InputBindingRows is not { } data)
        {
            return null;
        }

        if (!context.HasUIInputMapping)
        {
            throw Refused("needs a project with a UIInputMapping: nothing else reports the Cancel that releases a row.");
        }

        // Every setting the rows can be on is checked, whatever this screen was opened with.
        UserSettingDefinition currentSetting = null;
        Row[] currentRows = null;
        string[] currentImages = null;

        foreach (var (_, name, isCurrent) in parameters.TextsOf($"{Field}: 'setting'", data.Setting, data.SettingByParameter))
        {
            var setting = ReadSetting(name, context.UserSettings);
            var rows = ReadRows(data, window, context.UserSettings, setting, animations);
            CheckTogether(asset, window, rows);
            string[] images = ReadImages(data, setting, rows[0].Image);

            if (isCurrent)
            {
                (currentSetting, currentRows, currentImages) = (setting, rows, images);
            }
        }

        return new ScreenInputBindingRows(context.UserSettings, currentSetting, currentImages, currentRows, window, acceptsInput);
    }

    /// <summary>Stops following the settings. To call when the screen goes away: the service outlives it.</summary>
    public void Detach() => _settings.SettingChanged -= OnSettingChanged;

    /// <summary>Remembers a cancel for the next <see cref="Update"/>. Only while <see cref="IsHolding"/>.</summary>
    public void RememberCancel() => _isCancelled = _acceptsInput();

    /// <summary>Forgets what the player did since the last <see cref="Update"/>: a modal screen now freezes this one. A taken row stays taken.</summary>
    public void ForgetInput()
    {
        _confirmed = null;
        _isCancelled = false;
    }

    /// <summary>
    /// Goes on with the exchange that plays, or acts on what the player confirmed or cancelled since the last call. Not inside the click: an exchange calls the game,
    /// and nothing of a screen runs inside MGUI's input handling. A confirm wins over a cancel of the same frame.
    /// </summary>
    /// <param name="givesFocus">True when this gave the focus to a row.</param>
    /// <returns>True when a row was taken or released: what the navigation can reach changed.</returns>
    public bool Update(out bool givesFocus)
    {
        var confirmed = _confirmed;
        bool isCancelled = _isCancelled;
        _confirmed = null;
        _isCancelled = false;
        givesFocus = false;

        if (IsExchanging)
        {
            GoOnWithExchange();
            return false;
        }

        if (confirmed != null)
        {
            if (_held == null)
            {
                givesFocus = TryTake(confirmed);
                return givesFocus;
            }

            // The mouse can still click the taken row, which is no target.
            if (confirmed == _held)
            {
                return false;
            }

            var held = _held;
            Release();
            Exchange(held, confirmed);
            return true;
        }

        if (isCancelled && _held != null)
        {
            var released = _held;
            Release();
            released.Element.Focus(KeyboardFocusSource.Programmatic);
            givesFocus = true;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Releases the taken row, with no exchange, after a <c>reset_setting</c> of this screen. The focus stays where the player
    /// has it. An exchange that plays goes on: its rows show the buttons of the reset once they left.
    /// </summary>
    /// <param name="setting">The setting the action reset, whether its value changed or not.</param>
    /// <returns>True when a row was released: what the navigation can reach changed.</returns>
    public bool ReleaseAfterReset(string setting)
    {
        if (_held == null || setting != _setting)
        {
            return false;
        }

        Release();
        return true;
    }

    private void RememberConfirm(Row row)
    {
        if (_acceptsInput())
        {
            _confirmed = row;
        }
    }

    /// <summary>Takes a row and gives the focus to the next one. False when no other row can take the focus: it would be stuck.</summary>
    private bool TryTake(Row row)
    {
        if (NextTarget(row) is not { } next)
        {
            return false;
        }

        _held = row;

        // What makes the navigation skip it.
        row.Element.IsFocusable = false;
        SetMarker(row, Visibility.Visible);
        next.Element.Focus(KeyboardFocusSource.Programmatic);
        return true;
    }

    /// <summary>The actions are exchanged at once, whatever happens to the screen meanwhile; only the images wait.</summary>
    private void Exchange(Row first, Row second)
    {
        _first = first;
        _second = second;
        _phase = Phase.Leaving;
        _settings.SwapButtons(_setting, ActionOf(first), ActionOf(second));
        first.Leave?.Play(_window);
        second.Leave?.Play(_window);
        GoOnWithExchange();
    }

    /// <summary>Each phase waits for both rows, so they change together whatever the length of their animations.</summary>
    private void GoOnWithExchange()
    {
        if (_phase == Phase.Leaving && !IsActive(_first.Leave) && !IsActive(_second.Leave))
        {
            _phase = Phase.Entering;
            ShowActions();
            _first.Enter?.Play(_window);
            _second.Enter?.Play(_window);
        }

        if (_phase == Phase.Entering && !IsActive(_first.Enter) && !IsActive(_second.Enter))
        {
            _phase = Phase.None;
            _first = null;
            _second = null;
        }
    }

    private static bool IsActive(DataDrivenScreen.ScreenAnimation animation) => animation is { IsActive: true };

    private void Release()
    {
        _held.Element.IsFocusable = true;
        SetMarker(_held, Visibility.Hidden);
        _held = null;
    }

    private Row NextTarget(Row row)
    {
        int index = Array.IndexOf(_rows, row);
        for (int i = 1; i < _rows.Length; i++)
        {
            var next = _rows[(index + i) % _rows.Length];
            if (next.Element.Visibility == Visibility.Visible && ((IKeyboardHandlerHost)next.Element).CanReceiveKeyboardInput())
            {
                return next;
            }
        }

        return null;
    }

    private static void SetMarker(Row row, Visibility visibility)
    {
        if (row.HeldMarker != null)
        {
            row.HeldMarker.Visibility = visibility;
        }
    }

    private void OnSettingChanged(string name)
    {
        // While the rows leave they still show their former actions. ShowActions reads the setting again when they left.
        if (name == _setting && _phase != Phase.Leaving)
        {
            ShowActions();
        }
    }

    private void ShowActions()
    {
        foreach (var row in _rows)
        {
            row.Image.SourceName = _images[IndexOfAction(row)];
        }
    }

    private string ActionOf(Row row) => _actions[IndexOfAction(row)];

    // The active buttons are always a permutation of the defaults, and the rows have all of them: one action is found.
    private int IndexOfAction(Row row)
    {
        for (int i = 0; i < _actions.Count; i++)
        {
            if (_settings.GetButton(_setting, _actions[i]) == row.Button)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"No action of the setting '{_setting}' is on the button {row.Button}.");
    }

    private static UserSettingDefinition ReadSetting(string name, UserSettingsService settings)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw Refused("names no setting.");
        }

        if (settings == null)
        {
            throw Refused($"is on the setting '{name}', but the project declares no player settings.");
        }

        if (!settings.IsDeclared(name))
        {
            throw Refused($"is on the setting '{name}', which the project does not declare.");
        }

        var setting = settings.GetDefinition(name);
        return setting.Type == UserSettingType.InputBindings
            ? setting
            : throw Refused($"is on the setting '{name}', which is not of the type 'input_bindings'.");
    }

    /// <summary>
    /// One row per button of the setting, no more and no less: an action whose button has no row could not be moved, and
    /// could disappear from the screen.
    /// </summary>
    private static Row[] ReadRows(UIScreenInputBindingRowsData data, MGWindow window, UserSettingsService settings, UserSettingDefinition setting,
        IReadOnlyDictionary<string, DataDrivenScreen.ScreenAnimation> animations)
    {
        var buttons = setting.Actions.ToDictionary(action => settings.GetButton(setting.Name, action).ToString(), action => settings.GetButton(setting.Name, action), StringComparer.Ordinal);
        string permitted = string.Join(", ", buttons.Keys);
        var rows = new Row[data.Rows.Count];

        for (int i = 0; i < rows.Length; i++)
        {
            var row = data.Rows[i];
            if (string.IsNullOrWhiteSpace(row.Element))
            {
                throw Refused($"has a row, rows[{i}], that names no element.");
            }

            string where = $"has the row '{row.Element}', which";

            if (string.IsNullOrWhiteSpace(row.Button))
            {
                throw Refused($"{where} names no button.");
            }

            if (!buttons.TryGetValue(row.Button, out var button))
            {
                throw Refused($"{where} names button '{row.Button}', which the setting '{setting.Name}' does not exchange (it has: {permitted}).");
            }

            if (Array.Exists(rows, other => other != null && other.Button == button))
            {
                throw Refused($"{where} names button '{row.Button}', which another row already has.");
            }

            var named = FindElement(window, row.Element, where, "element");
            var element = named as MGButton ?? throw Refused($"{where} is a {named.GetType().Name}: only a button is confirmed.");

            if (!element.CanHandleKeyboardInput)
            {
                throw Refused($"{where} cannot take the focus.");
            }

            if (!string.IsNullOrEmpty(element.CommandName))
            {
                throw Refused($"{where} already runs the command '{element.CommandName}'.");
            }

            if (string.IsNullOrWhiteSpace(row.Image))
            {
                throw Refused($"{where} names no image.");
            }

            var shown = FindElement(window, row.Image, where, "image");
            var image = shown is MGImage and not MGVideo
                ? (MGImage)shown
                : throw Refused($"{where} names image '{row.Image}', which is a {shown.GetType().Name}.");

            rows[i] = new Row(
                element,
                button,
                image,
                string.IsNullOrWhiteSpace(row.HeldMarker) ? null : FindElement(window, row.HeldMarker, where, "held marker"),
                FindAnimation(animations, row.LeaveAnimation, where, "leave_animation"),
                FindAnimation(animations, row.EnterAnimation, where, "enter_animation"));
        }

        foreach (var (name, button) in buttons)
        {
            if (!Array.Exists(rows, row => row.Button == button))
            {
                throw Refused($"has no row for the button '{name}' of the setting '{setting.Name}'.");
            }
        }

        return rows;
    }

    /// <summary>
    /// The screen takes no input until the animation ends, so one without end would freeze it, and its completed command
    /// would be dropped as any command is meanwhile.
    /// </summary>
    private static DataDrivenScreen.ScreenAnimation FindAnimation(
        IReadOnlyDictionary<string, DataDrivenScreen.ScreenAnimation> animations, string name, string where, string field)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        if (!animations.TryGetValue(name, out var animation))
        {
            throw Refused($"{where} names '{name}' as its '{field}', which 'ui_animations' does not declare.");
        }

        if (animation.IsEndless)
        {
            throw Refused($"{where} names '{name}' as its '{field}', which never ends: the screen waits for it.");
        }

        return animation.HasCompletedCommand
            ? throw Refused($"{where} names '{name}' as its '{field}', which has a 'completed_command': the screen runs no command during an exchange.")
            : animation;
    }

    /// <summary>
    /// The image of each action of the setting. Each one is resolved here, on <paramref name="probe"/>: a missing one would
    /// only show as an empty row after some exchange.
    /// </summary>
    private static string[] ReadImages(UIScreenInputBindingRowsData data, UserSettingDefinition setting, MGImage probe)
    {
        var images = new string[setting.Actions.Count];

        foreach (var pair in data.ActionImages)
        {
            int action = -1;
            for (int i = 0; i < images.Length; i++)
            {
                if (setting.Actions[i] == pair.Action)
                {
                    action = i;
                }
            }

            if (action < 0)
            {
                throw Refused($"gives an image to the action '{pair.Action}', which the setting '{setting.Name}' does not have (it has: {string.Join(", ", setting.Actions)}).");
            }

            if (string.IsNullOrWhiteSpace(pair.Image))
            {
                throw Refused($"gives an empty image to the action '{pair.Action}'.");
            }

            probe.SourceName = pair.Image;
            if (probe.ActualSource == null)
            {
                throw Refused($"gives the action '{pair.Action}' the image '{pair.Image}', which cannot be found.");
            }

            images[action] = pair.Image;
        }

        int missing = Array.IndexOf(images, null);
        return missing < 0 ? images : throw Refused($"gives no image to the action '{setting.Actions[missing]}'.");
    }

    /// <summary>
    /// Refuses the shapes that would make a row lie with no error: two rows on one element, one image or one animation, an element that a
    /// confirm would make do two things, a marker two owners would drive, and one that hides a row or its image with it.
    /// </summary>
    private static void CheckTogether(UIScreenAsset asset, MGWindow window, Row[] rows)
    {
        var elements = new HashSet<string>(StringComparer.Ordinal);
        var images = new HashSet<string>(StringComparer.Ordinal);
        var markers = new HashSet<string>(StringComparer.Ordinal);
        var animations = new HashSet<DataDrivenScreen.ScreenAnimation>();

        foreach (var pair in asset.FocusMarkers)
        {
            markers.Add(pair.Marker);
            CheckMarkerHidesNoRow(window, rows, pair.Marker, "'focus_markers'");
        }

        foreach (var selector in asset.Selectors)
        {
            elements.Add(selector.Element);
            foreach (var option in selector.Options)
            {
                elements.Add(option.Button);
                markers.Add(option.Marker);
                CheckMarkerHidesNoRow(window, rows, option.Marker, $"the selector of '{selector.Element}'");
            }
        }

        foreach (var parameter in asset.Parameters)
        {
            foreach (string marker in parameter.Options.SelectMany(option => option.Markers))
            {
                CheckMarkerHidesNoRow(window, rows, marker, $"the parameter '{parameter.Name}'");
            }
        }

        foreach (var row in rows)
        {
            if (!elements.Add(row.Element.Name))
            {
                throw Refused($"has the row '{row.Element.Name}', which another row or a selector already uses.");
            }

            if (!images.Add(row.Image.Name))
            {
                throw Refused($"has two rows with the image '{row.Image.Name}'.");
            }

            // One row may leave and enter with the same animation: they do not play together.
            if ((row.Leave != null && !animations.Add(row.Leave)) || (row.Enter != null && row.Enter != row.Leave && !animations.Add(row.Enter)))
            {
                throw Refused($"has the row '{row.Element.Name}', which names an animation of another row: an animation plays once at a time.");
            }

            if (row.HeldMarker == null)
            {
                continue;
            }

            string where = $"has the row '{row.Element.Name}', which names held marker '{row.HeldMarker.Name}'";
            if (!markers.Add(row.HeldMarker.Name))
            {
                throw Refused($"{where}, which another row, 'focus_markers' or a selector already shows and hides.");
            }

            foreach (var other in rows)
            {
                if (row.HeldMarker.IsSelfOrAncestorOf(other.Element) || row.HeldMarker.IsSelfOrAncestorOf(other.Image))
                {
                    throw Refused($"{where}, which is or contains the button or the image of the row '{other.Element.Name}': hiding the marker would hide it too.");
                }
            }
        }
    }

    /// <summary>The markers of the focus, of the selectors and of the parameters: they are resolved before the rows, and an option may have none.</summary>
    private static void CheckMarkerHidesNoRow(MGWindow window, Row[] rows, string name, string owner)
    {
        if (string.IsNullOrWhiteSpace(name) || !window.TryGetElementByName(name, out MGElement marker))
        {
            return;
        }

        foreach (var row in rows)
        {
            if (marker.IsSelfOrAncestorOf(row.Element) || marker.IsSelfOrAncestorOf(row.Image))
            {
                throw Refused($"has the row '{row.Element.Name}', whose button or image is, or is inside, the marker '{name}' of {owner}: hiding the marker would hide it too.");
            }
        }
    }

    private static MGElement FindElement(MGWindow window, string name, string where, string role)
        => window.TryGetElementByName(name, out MGElement element)
            ? element
            : throw Refused($"{where} names {role} '{name}', which the XAML does not declare.");

    private static InvalidOperationException Refused(string problem) => new($"{Field} {problem}");

    private enum Phase
    {
        None,
        Leaving,
        Entering,
    }

    private sealed record Row(
        MGButton Element,
        Buttons Button,
        MGImage Image,
        MGElement HeldMarker,
        DataDrivenScreen.ScreenAnimation Leave,
        DataDrivenScreen.ScreenAnimation Enter);
}
