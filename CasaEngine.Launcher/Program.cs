using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.UI;
#if CASAENGINE_DEBUG_TOOLS
using CasaEngine.Remote;
#endif

public static class Program
{
    // The code Windows gives a process that ends on an unhandled .NET exception: catching it changes nothing for a caller.
    private const int UnhandledExceptionExitCode = unchecked((int)0xE0434352);

    private static FileLogger _fileLog;
    private static string _logFile;

    [STAThread]
    static int Main(string[] args)
    {
        Logs.AddLogger(new DebugLogger());
        try
        {
            return Run(args);
        }
        // The filter logs before the game is disposed of, so that a failing disposal cannot hide the first error.
        catch (Exception exception) when (LogFailure(exception))
        {
            // The game is disposed of by now: nothing, a full screen included, stays in front of the dialog.
            TellThePlayer(LauncherStartupError.Failed(WrittenLogFile()));
            return UnhandledExceptionExitCode;
        }
    }

    private static bool LogFailure(Exception exception)
    {
        Logs.WriteException(exception);
        return true;
    }

    private static string WrittenLogFile() => _fileLog?.IsWriting == true ? _logFile : null;

    private static void TellThePlayer(string message)
    {
        Console.Error.WriteLine(message);
        if (LauncherStartupError.ShowsDialog(Environment.GetEnvironmentVariable))
        {
            var title = Path.GetFileNameWithoutExtension(Environment.ProcessPath);
            MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static int Run(string[] args)
    {
        var commandLine = LauncherCommandLine.Resolve(AppContext.BaseDirectory, args, File.Exists);
        var projectFileName = commandLine.ProjectFile;
        var projectName = projectFileName == null ? null : ProjectSettingsHelper.ReadProjectName(projectFileName);
        AddLogFile(projectName);
        // A game published without the debug tools keeps its log short.
#if CASAENGINE_DEBUG_TOOLS
        Logs.Verbosity = LogVerbosity.Trace;
        // A development build says which assets the scripts look up by name (ADR-0603).
        AssetCatalog.ReportNameLookups = true;
#else
        Logs.Verbosity = LogVerbosity.Info;
#endif
        if (LauncherLogFile.NameWarning(projectName) is { } nameWarning)
        {
            Logs.WriteWarning(nameWarning);
        }

        if (projectFileName == null)
        {
            const string usage = "No project file given. Usage: CasaEngine.Launcher <project.json> [game arguments...]";
            Logs.WriteError(usage);
            Console.Error.WriteLine(usage);
            TellThePlayer(LauncherStartupError.NoGame(WrittenLogFile()));
            return 1;
        }

        EngineEnvironment.ProjectPath = Path.GetFullPath(Path.GetDirectoryName(projectFileName));
        var runtimeContext = GameSettings.CreateRuntimeContext();
        runtimeContext.UIViewRuntimeFactory = new MguiViewRuntimeFactory();
        // ADR-0330, ADR-0601: the gameplay code receives the other arguments, as is and in order.
        runtimeContext.LaunchArguments = commandLine.GameArguments;

        using var game = new CasaEngineGame(projectFileName, runtimeContext: runtimeContext);
        // The debug tools are off unless the environment asks for them; a build without them writes a warning.
        if (Environment.GetEnvironmentVariable("CASAENGINE_DEBUG_TOOLS") == "1")
        {
            game.DebugTools.IsEnabled = true;
        }

        // The remote access is off unless the environment asks for it; it turns the tools on (ADR-0504).
#if CASAENGINE_DEBUG_TOOLS
        using var remote = GameRemoteHost.OpenIfAsked(game, Path.GetFullPath(projectFileName));
#else
        if (Environment.GetEnvironmentVariable("CASAENGINE_DEBUG_REMOTE") == "1")
        {
            game.DebugTools.IsEnabled = true;
        }
#endif

#if !FINAL
        // Set here so that the positional reading of CasaEngineGame never takes a game argument for the content folder.
        game.ContentPath = Path.Combine(AppContext.BaseDirectory, "Content");
#endif
        game.Run();
        return 0;
    }

    // The log is in the user's folder, never beside the game or in the current folder (ADR-0601).
    private static void AddLogFile(string projectName)
    {
        var chosenFile = Environment.GetEnvironmentVariable(LauncherLogFile.EnvironmentVariable);
        var logFile = LauncherLogFile.Resolve(
            chosenFile,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            projectName);
        if (logFile == null)
        {
            return;
        }

        // A file the caller chose is theirs: only the log of the user's folder keeps its predecessor.
        if (string.IsNullOrWhiteSpace(chosenFile))
        {
            LauncherLogFile.KeepPrevious(logFile);
        }

        Trace.WriteLine($"Log file: {logFile}");
        _logFile = Path.GetFullPath(logFile);
        _fileLog = new FileLogger(logFile);
        Logs.AddLogger(_fileLog);
    }
}