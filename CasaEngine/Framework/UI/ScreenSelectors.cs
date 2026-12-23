using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;
using MGUI.Core.UI;

namespace CasaEngine.Framework.UI;

/// <summary>
/// The <c>selectors</c> of a <see cref="DataDrivenScreen"/> (ADR-0397), resolved and checked once at load. A selector shows
/// its chosen option with that option's marker, and follows its setting whoever changes it.
/// </summary>
internal sealed class ScreenSelectors
{
    private readonly UserSettingsService _settings;
    private readonly Selector[] _selectors;
    private readonly Func<int, bool> _isGamePadConnected;
    private readonly Func<bool> _acceptsInput;

    // The option a click chose since the last ApplyClick, with its selector.
    private Selector _clickedSelector;
    private int _clickedOption;

    private ScreenSelectors(UIScreenActionContext context, Selector[] selectors, Func<bool> acceptsInput, Action<UIScreenCommandData> run,
        IReadOnlyDictionary<string, string> rememberedStates)
    {
        _settings = context.UserSettings;
        _isGamePadConnected = context.IsGamePadConnected;
        _selectors = selectors;
        _acceptsInput = acceptsInput;

        for (int i = 0; i < selectors.Length; i++)
        {
            var selector = selectors[i];
            Choose(selector, selector.Setting == null ? FirstOption(selector, rememberedStates) : selector.IndexOf(_settings.GetValue(selector.Setting)));

            bool hasCommand = false;

            for (int j = 0; j < selector.Options.Length; j++)
            {
                hasCommand |= selector.Options[j].Command != null;

                if (selector.Options[j].Button is { } button)
                {
                    int option = j;
                    button.OnLeftClicked += (_, _) => RememberClick(selector, option);
                }
            }

            // Only a button has options with a command: this was checked.
            if (hasCommand)
            {
                ((MGButton)selector.Element).OnLeftClicked += (_, _) => Confirm(selector, run);
            }
        }

        if (_settings != null)
        {
            _settings.SettingChanged += OnSettingChanged;
        }
    }

    /// <summary>Null when the envelope declares none.</summary>
    /// <param name="asset">The envelope.</param>
    /// <param name="window">The loaded window.</param>
    /// <param name="context">What the screen asks of the game.</param>
    /// <param name="parameters">The values the screen was opened with.</param>
    /// <param name="findCommand">The entry of <c>ui_commands</c> of a name, or null.</param>
    /// <param name="acceptsInput">False while the screen drops the clicks it gets.</param>
    /// <param name="run">Runs a command under the rule of a click.</param>
    /// <param name="rememberedStates">The value of each state the last time this screen closed, or null.</param>
    /// <exception cref="InvalidOperationException">A selector is refused. The message names it, not the envelope.</exception>
    public static ScreenSelectors Read(
        UIScreenAsset asset, MGWindow window, UIScreenActionContext context, ScreenParameters parameters, Func<string, UIScreenCommandData> findCommand,
        Func<bool> acceptsInput, Action<UIScreenCommandData> run, IReadOnlyDictionary<string, string> rememberedStates)
    {
        if (asset.Selectors.Count == 0)
        {
            return null;
        }

        if (!context.HasUIInputMapping)
        {
            throw new InvalidOperationException("'selectors' needs a project with a UIInputMapping: only its reader gives left and right to a selector.");
        }

        var selectors = new Selector[asset.Selectors.Count];
        for (int i = 0; i < selectors.Length; i++)
        {
            selectors[i] = ReadSelector(asset.Selectors[i], i, window, context, parameters, findCommand);
        }

        CheckTogether(asset, window, selectors);
        return new ScreenSelectors(context, selectors, acceptsInput, run, rememberedStates);
    }

    /// <summary>The value of each state of the screen, by its name.</summary>
    public Dictionary<string, string> ReadStates()
    {
        var states = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var selector in _selectors)
        {
            if (selector.State != null)
            {
                states.Add(selector.State, selector.Options[selector.Chosen].Value);
            }
        }

        return states;
    }

    private static int FirstOption(Selector selector, IReadOnlyDictionary<string, string> rememberedStates)
        => rememberedStates != null && rememberedStates.TryGetValue(selector.State, out string value)
            ? Math.Max(0, selector.IndexOf(value))
            : 0;

    /// <summary>Stops following the settings. To call when the screen goes away: the service outlives it.</summary>
    public void Detach()
    {
        if (_settings != null)
        {
            _settings.SettingChanged -= OnSettingChanged;
        }
    }

    /// <summary>True when a selector is on this element. Allocates nothing: it is asked every frame.</summary>
    public bool IsOn(MGElement element) => Find(element) != null;

    /// <summary>
    /// Chooses the first available option before (-1) or after (1) the chosen one, for the selector on
    /// <paramref name="element"/>. Past an end it goes on from the other one, or stops when the selector does not wrap. The
    /// choice stays when no other option is available.
    /// </summary>
    public void Step(MGElement element, int direction)
    {
        if (Find(element) is not { } selector)
        {
            return;
        }

        int count = selector.Options.Length;
        int option = selector.Chosen;

        for (int i = 1; i < count; i++)
        {
            option += direction;

            if (selector.Wraps)
            {
                option = (option + count) % count;
            }
            else if (option < 0 || option >= count)
            {
                return;
            }

            if (IsAvailable(selector.Options[option]))
            {
                Pick(selector, option);
                return;
            }
        }
    }

    /// <summary>
    /// Chooses the option whose button was clicked since the last call. Not inside the click: a change of setting calls the
    /// game, and nothing of a screen runs inside MGUI's input handling.
    /// </summary>
    public void ApplyClick()
    {
        if (_clickedSelector is { } selector)
        {
            _clickedSelector = null;

            if (IsAvailable(selector.Options[_clickedOption]))
            {
                Pick(selector, _clickedOption);
            }
        }
    }

    /// <summary>Drops the last click: the screen is frozen under a modal one, where a click does nothing, then or later.</summary>
    public void ForgetClick() => _clickedSelector = null;

    /// <summary>An option that became unavailable while it was chosen stays shown, and its command does not run.</summary>
    private void Confirm(Selector selector, Action<UIScreenCommandData> run)
    {
        var option = selector.Options[selector.Chosen];
        if (option.Command != null && IsAvailable(option))
        {
            run(option.Command);
        }
    }

    // Asked when the player acts, so a gamepad plugged in while the screen is open counts at once.
    private bool IsAvailable(Option option) => option.RequiredGamePad is not { } number || _isGamePadConnected(number);

    private void RememberClick(Selector selector, int option)
    {
        if (_acceptsInput())
        {
            _clickedSelector = selector;
            _clickedOption = option;
        }
    }

    private Selector Find(MGElement element)
    {
        if (element != null)
        {
            for (int i = 0; i < _selectors.Length; i++)
            {
                if (_selectors[i].Element == element)
                {
                    return _selectors[i];
                }
            }
        }

        return null;
    }

    private void Pick(Selector selector, int option)
    {
        if (selector.Setting == null)
        {
            Choose(selector, option);
        }
        else
        {
            // The markers follow through the event.
            _settings.SetValue(selector.Setting, selector.Options[option].Value);
        }
    }

    private void OnSettingChanged(string name)
    {
        for (int i = 0; i < _selectors.Length; i++)
        {
            if (_selectors[i].Setting == name)
            {
                Choose(_selectors[i], _selectors[i].IndexOf(_settings.GetValue(name)));
            }
        }
    }

    /// <summary>Hidden and not Collapsed: a marker keeps its place in the layout, like those of <c>focus_markers</c>.</summary>
    private static void Choose(Selector selector, int chosen)
    {
        selector.Chosen = chosen;

        for (int i = 0; i < selector.Options.Length; i++)
        {
            if (selector.Options[i].Marker is { } marker)
            {
                marker.Visibility = i == chosen ? Visibility.Visible : Visibility.Hidden;
            }
        }
    }

    private static Selector ReadSelector(
        UIScreenSelectorData data, int index, MGWindow window, UIScreenActionContext context, ScreenParameters parameters,
        Func<string, UIScreenCommandData> findCommand)
    {
        if (string.IsNullOrWhiteSpace(data.Element))
        {
            throw new InvalidOperationException($"selectors[{index}] names no element.");
        }

        string where = $"The selector of '{data.Element}'";
        var element = FindElement(window, data.Element, where, "element");

        if (!element.CanHandleKeyboardInput)
        {
            throw new InvalidOperationException($"{where} is on a {element.GetType().Name}, which cannot take the focus.");
        }

        bool hasSetting = data.SettingByParameter != null || !string.IsNullOrWhiteSpace(data.Setting);
        if (hasSetting == !string.IsNullOrWhiteSpace(data.State))
        {
            throw new InvalidOperationException($"{where} needs either a 'setting' or a 'state', and not both.");
        }

        if (data.Options.Count < 2)
        {
            throw new InvalidOperationException($"{where} needs at least two options, but has {data.Options.Count}.");
        }

        var settings = parameters.TextsOf($"{where}: 'setting'", data.Setting, data.SettingByParameter);
        string setting = hasSetting ? parameters.TextOf(data.Setting, data.SettingByParameter) : null;
        var selector = new Selector(data.Element, element, setting, hasSetting ? null : data.State, data.Wrap, data.Options.Count);

        for (int i = 0; i < selector.Options.Length; i++)
        {
            var option = data.Options[i];

            if (string.IsNullOrWhiteSpace(option.Value))
            {
                throw new InvalidOperationException($"{where}: option {i} has no value.");
            }

            if (selector.IndexOf(option.Value) >= 0)
            {
                throw new InvalidOperationException($"{where} has the option '{option.Value}' twice.");
            }

            if (option.RequiredGamePad != null && context.IsGamePadConnected == null)
            {
                throw new InvalidOperationException($"{where}, option '{option.Value}' asks for a gamepad, but this host reads none.");
            }

            selector.Options[i] = ReadOption(option, $"{where}, option '{option.Value}'", element, window, findCommand);
        }

        if (hasSetting)
        {
            foreach (var (_, name, _) in settings)
            {
                CheckValues(selector, name, where, context.UserSettings);
            }
        }

        return selector;
    }

    private static Option ReadOption(
        UIScreenSelectorOptionData data, string where, MGElement element, MGWindow window, Func<string, UIScreenCommandData> findCommand)
    {
        var marker = string.IsNullOrWhiteSpace(data.Marker) ? null : FindElement(window, data.Marker, where, "marker");
        MGButton button = null;
        UIScreenCommandData command = null;

        if (!string.IsNullOrWhiteSpace(data.Button))
        {
            var named = FindElement(window, data.Button, where, "button");
            button = named as MGButton
                ?? throw new InvalidOperationException($"{where} names button '{data.Button}', which is a {named.GetType().Name}.");

            if (!string.IsNullOrEmpty(button.CommandName))
            {
                throw new InvalidOperationException($"{where} names button '{data.Button}', which already runs the command '{button.CommandName}'.");
            }
        }

        if (!string.IsNullOrWhiteSpace(data.Command))
        {
            command = findCommand(data.Command)
                ?? throw new InvalidOperationException($"{where} names command '{data.Command}', which 'ui_commands' does not declare.");

            if (element is not MGButton confirmed)
            {
                throw new InvalidOperationException($"{where} names a command, but its selector is on a {element.GetType().Name}: only a button is confirmed.");
            }

            if (!string.IsNullOrEmpty(confirmed.CommandName))
            {
                throw new InvalidOperationException($"{where} names a command, but the button of its selector already runs the command '{confirmed.CommandName}'.");
            }
        }

        return new Option(data.Value, marker, button, command, data.RequiredGamePad);
    }

    /// <param name="setting">One of the settings the selector can be on, whatever this screen was opened with.</param>
    private static void CheckValues(Selector selector, string setting, string where, UserSettingsService settings)
    {
        if (settings == null)
        {
            throw new InvalidOperationException($"{where} is on the setting '{setting}', but the project declares no player settings.");
        }

        if (!settings.IsDeclared(setting))
        {
            throw new InvalidOperationException($"{where} is on the setting '{setting}', which the project does not declare.");
        }

        var definition = settings.GetDefinition(setting);
        foreach (var option in selector.Options)
        {
            if (definition.IndexOf(option.Value) < 0)
            {
                throw new InvalidOperationException(
                    $"{where} has the option '{option.Value}', which the setting '{setting}' does not permit (permitted: {string.Join(", ", definition.Values)}).");
            }
        }

        foreach (string value in definition.Values)
        {
            if (selector.IndexOf(value) < 0)
            {
                throw new InvalidOperationException($"{where} has no option for the value '{value}' of the setting '{setting}'.");
            }
        }
    }

    /// <summary>
    /// Refuses the shapes that would make a selector lie with no error: two selectors on one element or one state, a marker
    /// two owners would drive, one that hides a selector or a button with it, and a button that chooses two things.
    /// </summary>
    private static void CheckTogether(UIScreenAsset asset, MGWindow window, Selector[] selectors)
    {
        var elements = new HashSet<MGElement>();
        var states = new HashSet<string>(StringComparer.Ordinal);

        foreach (var selector in selectors)
        {
            if (!elements.Add(selector.Element))
            {
                throw new InvalidOperationException($"Two selectors are on the element '{selector.Name}'.");
            }

            if (selector.State != null && !states.Add(selector.State))
            {
                throw new InvalidOperationException($"Two selectors have the state '{selector.State}'.");
            }
        }

        var buttons = new HashSet<MGElement>();
        foreach (var selector in selectors)
        {
            foreach (var option in selector.Options)
            {
                if (option.Button != null && (elements.Contains(option.Button) || !buttons.Add(option.Button)))
                {
                    throw new InvalidOperationException(
                        $"The selector of '{selector.Name}', option '{option.Value}' names button '{option.Button.Name}', which is a selector or already chooses another option.");
                }
            }
        }

        elements.UnionWith(buttons);
        var markers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pair in asset.FocusMarkers)
        {
            markers.Add(pair.Marker);

            // The pairs were resolved before the selectors, so the name is one of the window.
            window.TryGetElementByName(pair.Marker, out MGElement focusMarker);
            foreach (var element in elements)
            {
                if (focusMarker.IsSelfOrAncestorOf(element))
                {
                    throw new InvalidOperationException(
                        $"'focus_markers' names marker '{pair.Marker}', which is '{element.Name}' of a selector or contains it: hiding the marker would hide that element too.");
                }
            }
        }

        foreach (var selector in selectors)
        {
            foreach (var option in selector.Options)
            {
                if (option.Marker == null)
                {
                    continue;
                }

                string where = $"The selector of '{selector.Name}', option '{option.Value}' names marker '{option.Marker.Name}'";

                if (!markers.Add(option.Marker.Name))
                {
                    throw new InvalidOperationException($"{where}, which another option or 'focus_markers' already shows and hides.");
                }

                foreach (var element in elements)
                {
                    if (option.Marker.IsSelfOrAncestorOf(element))
                    {
                        throw new InvalidOperationException($"{where}, which is '{element.Name}' or contains it: hiding the marker would hide that element too.");
                    }
                }
            }
        }
    }

    private static MGElement FindElement(MGWindow window, string name, string where, string role)
        => window.TryGetElementByName(name, out MGElement element)
            ? element
            : throw new InvalidOperationException($"{where} names {role} '{name}', which the XAML does not declare.");

    private sealed class Selector
    {
        public Selector(string name, MGElement element, string setting, string state, bool wraps, int optionCount)
        {
            Name = name;
            Element = element;
            Setting = setting;
            State = state;
            Wraps = wraps;
            Options = new Option[optionCount];
        }

        public string Name { get; }

        public MGElement Element { get; }

        /// <summary>Null for a state of the screen.</summary>
        public string Setting { get; }

        /// <summary>Null for a setting of the player.</summary>
        public string State { get; }

        public bool Wraps { get; }

        public Option[] Options { get; }

        public int Chosen { get; set; }

        /// <summary>The index of the option of that value, or -1.</summary>
        public int IndexOf(string value)
        {
            for (int i = 0; i < Options.Length; i++)
            {
                if (Options[i] != null && string.Equals(Options[i].Value, value, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }
    }

    private sealed record Option(string Value, MGElement Marker, MGButton Button, UIScreenCommandData Command, int? RequiredGamePad);
}
