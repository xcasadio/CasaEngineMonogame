using System.IO;
using CasaEngine.Framework.SaveGames;

/// <summary>Where the launcher writes its log (ADR-0601). Compiled into the tests too.</summary>
internal static class LauncherLogFile
{
    public const string EnvironmentVariable = "CASAENGINE_LOG_FILE";

    /// <summary>
    /// <paramref name="chosenFile"/> (the value of <see cref="EnvironmentVariable"/>) when it is set. Otherwise
    /// <c>LocalApplicationData/&lt;project name&gt;/Logs/log.txt</c>, with <c>CasaEngine</c> for a project without a usable
    /// name. Null when the system gives no user folder: the game then runs without a log file.
    /// </summary>
    public static string Resolve(string chosenFile, string localApplicationData, string projectName)
    {
        if (!string.IsNullOrWhiteSpace(chosenFile))
        {
            return chosenFile;
        }

        if (!Path.IsPathFullyQualified(localApplicationData))
        {
            return null;
        }

        var folder = GameUserFolder.IsUsableName(projectName) ? projectName : "CasaEngine";
        return Path.Combine(localApplicationData, folder, "Logs", "log.txt");
    }
}
