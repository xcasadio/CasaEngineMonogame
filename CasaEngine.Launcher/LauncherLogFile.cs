using System;
using System.Diagnostics;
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
    /// <summary>
    /// Renames the log of the previous start to <c>log.previous.txt</c>, over the one before it: a player who starts a
    /// crashed game again keeps the trace. A log held by a running game, or that cannot be moved, stays where it is.
    /// </summary>
    public static void KeepPrevious(string logFile)
    {
        var previous = Path.ChangeExtension(logFile, ".previous" + Path.GetExtension(logFile));
        try
        {
            if (File.Exists(logFile))
            {
                File.Move(logFile, previous, overwrite: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"The previous log '{logFile}' is not kept: {exception.Message}");
        }
    }

    /// <summary>What to log when a project name cannot name the folder of its game, or null.</summary>
    public static string NameWarning(string projectName)
    {
        return projectName == null || GameUserFolder.IsUsableName(projectName)
            ? null
            : $"The project name '{projectName}' cannot name a folder (1 to 64 ASCII letters, digits, spaces, '_' and '-'): " +
              "the log is shared with every such game under CasaEngine, and save games are refused. Change ProjectName.";
    }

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
