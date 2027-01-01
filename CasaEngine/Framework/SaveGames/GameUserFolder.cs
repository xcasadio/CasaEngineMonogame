namespace CasaEngine.Framework.SaveGames;

/// <summary>
/// The rule that names the folder of a game under <c>LocalApplicationData</c>: its save games (ADR-0044) and the log of
/// the launcher (ADR-0601) are kept there.
/// </summary>
public static class GameUserFolder
{
    // ProjectSettings.ProjectName's default value (ProjectSettings.cs): a project that never set its name must
    // not share a folder with every other such project.
    internal const string UndefinedProjectName = "Project name undefined";

    /// <summary>
    /// Whether <paramref name="projectName"/> can name the folder of its game: set, 1 to 64 ASCII letters, digits, spaces,
    /// '_' and '-', starting with a letter or a digit, not ending with a space, and not a Windows reserved device name.
    /// </summary>
    public static bool IsUsableName(string projectName)
    {
        return !string.Equals(projectName, UndefinedProjectName, StringComparison.Ordinal)
            && SaveGameNames.IsValidProjectFolderName(projectName);
    }
}
