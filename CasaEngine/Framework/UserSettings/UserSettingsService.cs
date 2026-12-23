namespace CasaEngine.Framework.UserSettings;

/// <summary>
/// The active values of the settings the project declares (ADR-0396), reached through <c>GameSettings.UserSettings</c>.
/// A change acts at once. An unknown name or a refused value is a mistake of the caller and throws.
/// Game thread only. Reading a value allocates nothing.
/// </summary>
public sealed class UserSettingsService
{
    private readonly Dictionary<string, int> _indexByName = new(StringComparer.Ordinal);
    private UserSettingDefinition[] _settings = Array.Empty<UserSettingDefinition>();

    // The active value of each setting, as an index in UserSettingDefinition.Values.
    private int[] _values = Array.Empty<int>();

    /// <summary>
    /// Raised after a value really changed, with the name of the setting. Setting the value it already has raises nothing.
    /// The subscribers are dropped when the settings are declared again: they belong to the game that ended.
    /// </summary>
    public event Action<string> SettingChanged;

    /// <summary>The declared settings, in the order of the asset. Empty when the project declares none.</summary>
    public IReadOnlyList<UserSettingDefinition> Settings => _settings;

    public bool IsDeclared(string name) => name != null && _indexByName.ContainsKey(name);

    /// <exception cref="ArgumentException">No setting has this name.</exception>
    public UserSettingDefinition GetDefinition(string name) => _settings[IndexOfSetting(name)];

    /// <summary>The active value, as one of <see cref="UserSettingDefinition.Values"/>: "true" or "false" for a boolean.</summary>
    /// <exception cref="ArgumentException">No setting has this name.</exception>
    public string GetValue(string name)
    {
        int setting = IndexOfSetting(name);
        return _settings[setting].Values[_values[setting]];
    }

    /// <exception cref="ArgumentException">No setting has this name, or it is not a boolean.</exception>
    public bool GetBoolean(string name) => _values[IndexOfBoolean(name)] == 1;

    /// <summary>Changes the active value. Nothing is written to disk.</summary>
    /// <exception cref="ArgumentException">No setting has this name, or it does not permit this value.</exception>
    public void SetValue(string name, string value)
    {
        int setting = IndexOfSetting(name);
        int index = _settings[setting].IndexOf(value);

        if (index < 0)
        {
            throw new ArgumentException(
                $"The user setting '{name}' does not permit the value '{value}' (permitted: {string.Join(", ", _settings[setting].Values)}).",
                nameof(value));
        }

        Change(setting, index);
    }

    /// <summary>Changes the active value. Nothing is written to disk.</summary>
    /// <exception cref="ArgumentException">No setting has this name, or it is not a boolean.</exception>
    public void SetBoolean(string name, bool value) => Change(IndexOfBoolean(name), value ? 1 : 0);

    /// <summary>Gives a setting its declared default back. The other settings do not change.</summary>
    /// <exception cref="ArgumentException">No setting has this name.</exception>
    public void Reset(string name)
    {
        int setting = IndexOfSetting(name);
        Change(setting, _settings[setting].DefaultIndex);
    }

    /// <summary>Gives every setting its declared default back.</summary>
    public void ResetAll()
    {
        for (int i = 0; i < _settings.Length; i++)
        {
            Change(i, _settings[i].DefaultIndex);
        }
    }

    /// <summary>
    /// Replaces the declared settings, each at its default, and drops the subscribers of <see cref="SettingChanged"/>.
    /// Null declares none.
    /// </summary>
    internal void Declare(UserSettingsAsset asset)
    {
        SettingChanged = null;
        _indexByName.Clear();
        int count = asset?.Settings.Count ?? 0;
        _settings = count == 0 ? Array.Empty<UserSettingDefinition>() : new UserSettingDefinition[count];
        _values = count == 0 ? Array.Empty<int>() : new int[count];

        for (int i = 0; i < count; i++)
        {
            _settings[i] = asset.Settings[i];
            _values[i] = _settings[i].DefaultIndex;
            _indexByName.Add(_settings[i].Name, i);
        }
    }

    private void Change(int setting, int value)
    {
        if (_values[setting] == value)
        {
            return;
        }

        _values[setting] = value;
        SettingChanged?.Invoke(_settings[setting].Name);
    }

    private int IndexOfSetting(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return _indexByName.TryGetValue(name, out int index)
            ? index
            : throw new ArgumentException($"No user setting is named '{name}'.", nameof(name));
    }

    private int IndexOfBoolean(string name)
    {
        int setting = IndexOfSetting(name);

        return _settings[setting].Type == UserSettingType.Boolean
            ? setting
            : throw new ArgumentException($"The user setting '{name}' is not a boolean.", nameof(name));
    }
}
