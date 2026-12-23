namespace CasaEngine.Framework.SaveGames;

/// <summary>
/// One kind of files <see cref="SaveGameFileStorage"/> keeps in the per-user folder of the project: the folder and the
/// extension that hold them, and the words its messages use. The saves (ADR-0044) and the player settings (ADR-0396)
/// share the storage, never a folder.
/// </summary>
internal sealed class UserFileKind
{
    public static UserFileKind SaveGames { get; } =
        new(SaveGameFileStorage.DefaultFolderName, SaveGameNames.SlotFileExtension, "Save games", "Save-game");

    public static UserFileKind UserSettings { get; } = new("UserSettings", ".json", "User settings", "User-settings");

    private UserFileKind(string folderName, string extension, string title, string label)
    {
        FolderName = folderName;
        Extension = extension;
        Title = title;
        Label = label;
    }

    /// <summary>The folder, under <c>LocalApplicationData/&lt;ProjectName&gt;</c>.</summary>
    public string FolderName { get; }

    /// <summary>The extension of the files, with its dot.</summary>
    public string Extension { get; }

    /// <summary>Starts the message of an error on the folder.</summary>
    public string Title { get; }

    /// <summary>Starts the message of an error on a file.</summary>
    public string Label { get; }
}
