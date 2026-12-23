namespace CasaEngine.Framework.UserSettings;

/// <summary>Outcome of <see cref="UserSettingsService.Save"/>. The active values never change.</summary>
public enum UserSettingsSaveStatus
{
    /// <summary>Every active value is in the file.</summary>
    Saved,

    /// <summary>The file system refused the write (locked file, access denied, disk full). The previous file is unchanged.</summary>
    IoError,
}
