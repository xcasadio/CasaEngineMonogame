using System;
using System.IO;

/// <summary>Which project the launcher opens and what the game receives. Compiled into the tests too.</summary>
internal readonly record struct LauncherCommandLine(string ProjectFile, string[] GameArguments)
{
    /// <summary>
    /// A published game has its project in <c>Game/project.json</c> under <paramref name="baseDirectory"/>, the folder of
    /// the executable: it is opened, and every argument goes to the game (ADR-0601). Otherwise the first argument is the
    /// project file and the others go to the game (ADR-0330). The project file is null when there is none.
    /// </summary>
    public static LauncherCommandLine Resolve(string baseDirectory, string[] arguments, Func<string, bool> fileExists)
    {
        var published = Path.Combine(baseDirectory, "Game", "project.json");
        if (fileExists(published))
        {
            return new(published, arguments);
        }

        return arguments.Length == 0 ? new(null, arguments) : new(arguments[0], arguments[1..]);
    }
}
