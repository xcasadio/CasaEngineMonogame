using System;

/// <summary>
/// What the player is told when the game does not start or stops on an error (ADR-0601). Compiled into the tests too.
/// </summary>
internal static class LauncherStartupError
{
    public const string NoDialogVariable = "CASAENGINE_NO_ERROR_DIALOG";

    /// <summary>
    /// False for a launch nobody watches: <see cref="NoDialogVariable"/> set to 1, a log file chosen by a tool
    /// (<see cref="LauncherLogFile.EnvironmentVariable"/>) or a game driven from outside. A dialog would hold it forever.
    /// </summary>
    public static bool ShowsDialog(Func<string, string> environment)
    {
        return environment(NoDialogVariable) != "1"
            && string.IsNullOrWhiteSpace(environment(LauncherLogFile.EnvironmentVariable))
            && environment("CASAENGINE_DEBUG_REMOTE") != "1";
    }

    public static string Failed(string logFile) => Message("The game stopped because of an error.", logFile);

    public static string NoGame(string logFile) => Message("No game was found beside this program.", logFile);

    private static string Message(string what, string logFile)
    {
        return logFile == null
            ? $"{what}\n\nNo log file could be written."
            : $"{what}\n\nThe details are in the log file:\n{logFile}";
    }
}
