using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;
using MGUI.Core.UI;
using MGUI.Shared.Input.Keyboard;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.UI;

/// <summary>
/// The <c>input_binding_rows</c> of a <see cref="DataDrivenScreen"/> (ADR-0398), resolved and checked once at load. A row is
/// a gamepad button and shows the action it carries. Confirming a row takes it, confirming another one exchanges their
/// actions, and a cancel releases the taken row. The images follow the setting whoever changes it.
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
    private readonly Func<bool> _acceptsInput;

    // What the player did since the last Update.
    private Row _confirmed;
    private bool _isCancelled;

    private Row _held;

    private ScreenInputBindingRows(UserSettingsService settings, UserSettingDefinition setting, string[] images, Row[] rows, Func<bool> acceptsInput)
    {
        _settings = settings;
        _setting = setting.Name;
        _actions = setting.Actions;
        _images = images;
        _rows = rows;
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

    /// <summary>Null when the envelope declares none.</summary>
    /// <param name="asset">The envelope.</param>
    /// <param name="window">The loaded window.</param>
    /// <param name="context">What the screen asks of the game.</param>
    /// <param name="acceptsInput">False while the screen drops the clicks it gets.</param>
    /// <exception cref="InvalidOperationException">The rows are refused. The message does not name the envelope.</exception>
    public static ScreenInputBindingRows Read(UIScreenAsset asset, MGWindow window, UIScreenActionContext context, Func<bool> acceptsInput)
    {
        if (asset.InputBindingRows is not { } data)
        {
            return null;
        }

        if (!context.HasUIInputMapping)
        {
            throw Refused("needs a project with a UIInputMapping: nothing else reports the Cancel that releases a row.");
        }

        var setting = ReadSetting(data, context.UserSettings);
        var rows = ReadRows(data, window, context.UserSettings, setting);
        CheckTogether(asset, rows);
        return new ScreenInputBindingRows(context.UserSettings, setting, ReadImages(data, setting, rows[0].Image), rows, acceptsInput);
    }

    /// <summary>Stops following the settings. To call when the screen goes away: the service outlives it.</summary>
    public void Detach() => _settings.SettingChanged -= OnSettingChanged;

    /// <summary>Remembers a cancel for the next <see cref="Update"/>. Only while <see cref="IsHolding"/>.</summary>
    public void RememberCancel() => _isCancelled = _acceptsInput();

    /// <summary>
    /// Acts on what the player confirmed or cancelled since the last call. Not inside the click: an exchange calls the game,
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
            _settings.SwapButtons(_setting, ActionOf(held), ActionOf(confirmed));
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
        if (name == _setting)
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

    private static UserSettingDefinition ReadSetting(UIScreenInputBindingRowsData data, UserSettingsService settings)
    {
        if (string.IsNullOrWhiteSpace(data.Setting))
        {
            throw Refused("names no setting.");
        }

        if (settings == null)
        {
            throw Refused($"is on the setting '{data.Setting}', but the project declares no player settings.");
        }

        if (!settings.IsDeclared(data.Setting))
        {
            throw Refused($"is on the setting '{data.Setting}', which the project does not declare.");
        }

        var setting = settings.GetDefinition(data.Setting);
        return setting.Type == UserSettingType.InputBindings
            ? setting
            : throw Refused($"is on the setting '{data.Setting}', which is not of the type 'input_bindings'.");
    }

    /// <summary>
    /// One row per button of the setting, no more and no less: an action whose button has no row could not be moved, and
    /// could disappear from the screen.
    /// </summary>
    private static Row[] ReadRows(UIScreenInputBindingRowsData data, MGWindow window, UserSettingsService settings, UserSettingDefinition setting)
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

            rows[i] = new Row(element, button, image, string.IsNullOrWhiteSpace(row.HeldMarker) ? null : FindElement(window, row.HeldMarker, where, "held marker"));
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
    /// Refuses the shapes that would make a row lie with no error: two rows on one element or one image, an element that a
    /// confirm would make do two things, a marker two owners would drive, and one that hides a row or its image with it.
    /// </summary>
    private static void CheckTogether(UIScreenAsset asset, Row[] rows)
    {
        var elements = new HashSet<string>(StringComparer.Ordinal);
        var images = new HashSet<string>(StringComparer.Ordinal);
        var markers = new HashSet<string>(StringComparer.Ordinal);

        foreach (var pair in asset.FocusMarkers)
        {
            markers.Add(pair.Marker);
        }

        foreach (var selector in asset.Selectors)
        {
            elements.Add(selector.Element);
            foreach (var option in selector.Options)
            {
                elements.Add(option.Button);
                markers.Add(option.Marker);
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

    private static MGElement FindElement(MGWindow window, string name, string where, string role)
        => window.TryGetElementByName(name, out MGElement element)
            ? element
            : throw Refused($"{where} names {role} '{name}', which the XAML does not declare.");

    private static InvalidOperationException Refused(string problem) => new($"{Field} {problem}");

    private sealed record Row(MGButton Element, Buttons Button, MGImage Image, MGElement HeldMarker);
}
