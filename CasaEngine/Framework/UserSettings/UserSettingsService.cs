using CasaEngine.Core.Logging;
using CasaEngine.Framework.SaveGames;

namespace CasaEngine.Framework.UserSettings;

/// <summary>
/// The active values of the settings the project declares (ADR-0396), reached through <c>GameSettings.UserSettings</c>.
/// A change acts at once, and is written to the file of the player only by <see cref="Save"/>. An unknown name or a refused
/// value is a mistake of the caller and throws; a problem with the file never does.
/// Game thread only. Reading a value allocates nothing.
/// </summary>
public sealed class UserSettingsService
{
    private const string FileName = "settings";

    private readonly Dictionary<string, int> _indexByName = new(StringComparer.Ordinal);
    private UserSettingDefinition[] _settings = Array.Empty<UserSettingDefinition>();

    // The active value of each setting, as an index in UserSettingDefinition.Values.
    private int[] _values = Array.Empty<int>();

    // Null when the settings drive nothing in the engine.
    private UserSettingTargets _targets;

    // Null when no file is used: the last save is then kept in memory.
    private SaveGameFileStorage _storage;
    private byte[] _memoryFile;

    /// <summary>
    /// Raised after a value really changed, with the name of the setting. Setting the value it already has raises nothing.
    /// A subscriber that changes another setting during a <see cref="Reload"/> may have that one announced twice.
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
    /// Writes every active value to the file of the player,
    /// <c>LocalApplicationData/&lt;ProjectName&gt;/UserSettings/settings.json</c>, replaced in one go. A failure is logged.
    /// In a play session of the editor the values are kept in memory instead, until the session ends.
    /// </summary>
    public UserSettingsSaveStatus Save()
    {
        byte[] data = UserSettingsFile.Write(_settings, _values);

        if (_storage == null)
        {
            _memoryFile = data;
            return UserSettingsSaveStatus.Saved;
        }

        return _storage.Write(FileName, data).IsSuccess ? UserSettingsSaveStatus.Saved : UserSettingsSaveStatus.IoError;
    }

    /// <summary>
    /// Gives the settings the values of the last <see cref="Save"/>, all of them or none: a setting the file does not name
    /// takes its default. <see cref="SettingChanged"/> is raised for each value that changed, once all of them are active.
    /// A failure is logged.
    /// </summary>
    public UserSettingsLoadStatus Reload()
    {
        byte[] data = _memoryFile;

        if (_storage != null)
        {
            switch (_storage.TryRead(FileName, out data).Status)
            {
                case SaveGameStorageStatus.NotFound: return UserSettingsLoadStatus.NotFound;
                case SaveGameStorageStatus.TooLarge: return UserSettingsLoadStatus.Invalid;
                case SaveGameStorageStatus.IoError: return UserSettingsLoadStatus.IoError;
            }
        }

        if (data == null)
        {
            return UserSettingsLoadStatus.NotFound;
        }

        if (!UserSettingsFile.TryRead(data, _settings, out int[] values, out string error))
        {
            Logs.WriteError($"User-settings file '{_storage?.GetSlotPath(FileName)}' refused, nothing in it is applied: {error}");
            return UserSettingsLoadStatus.Invalid;
        }

        var settings = _settings;
        int[] previous = _values;
        _values = values;

        for (int i = 0; i < settings.Length; i++)
        {
            ApplyToEngine(i);
        }

        for (int i = 0; i < settings.Length; i++)
        {
            if (previous[i] != values[i])
            {
                SettingChanged?.Invoke(settings[i].Name);
            }
        }

        return UserSettingsLoadStatus.Loaded;
    }

    /// <summary>
    /// Declares the settings of the game that starts, then gives them the values of its file. A file that is absent or
    /// refused leaves the defaults. No file is read or written when nothing is declared.
    /// </summary>
    /// <param name="asset">Null declares none.</param>
    /// <param name="storage">Null keeps the saves in memory.</param>
    /// <param name="targets">What follows the settings that name an engine target, or null.</param>
    internal void Start(UserSettingsAsset asset, SaveGameFileStorage storage, UserSettingTargets targets = null)
    {
        _targets = targets;
        Declare(asset);
        _memoryFile = null;
        _storage = _settings.Length == 0 ? null : storage;

        if (_storage != null)
        {
            var status = Reload();
            var values = new string[_settings.Length];

            for (int i = 0; i < values.Length; i++)
            {
                values[i] = $"{_settings[i].Name}={_settings[i].Values[_values[i]]}";
            }

            Logs.WriteInfo($"User settings: file {status}, {string.Join(", ", values)}.");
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
            ApplyToEngine(i);
        }
    }

    private void Change(int setting, int value)
    {
        if (_values[setting] == value)
        {
            return;
        }

        _values[setting] = value;
        ApplyToEngine(setting);
        SettingChanged?.Invoke(_settings[setting].Name);
    }

    // Before the event, so that a subscriber finds the engine already in its new state.
    private void ApplyToEngine(int setting)
    {
        var definition = _settings[setting];

        if (_targets != null && definition.EngineTarget != null)
        {
            _targets.Apply(definition.EngineTarget, definition.Values[_values[setting]]);
        }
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
