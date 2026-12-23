namespace CasaEngine.Framework.UserSettings;

/// <summary>Outcome of <see cref="UserSettingsService.Reload"/>. Only <see cref="Loaded"/> changes the active values.</summary>
public enum UserSettingsLoadStatus
{
    /// <summary>The active values are the ones of the file.</summary>
    Loaded,

    /// <summary>The player never saved. Not logged: nothing went wrong.</summary>
    NotFound,

    /// <summary>The file is too large, is not readable JSON, or holds a value its setting does not permit.</summary>
    Invalid,

    /// <summary>The file system refused the read (locked file, access denied).</summary>
    IoError,
}
