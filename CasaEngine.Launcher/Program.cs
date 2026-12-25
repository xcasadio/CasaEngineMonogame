using System;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.UI;
#if CASAENGINE_DEBUG_TOOLS
using CasaEngine.Remote;
#endif

public static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Logs.AddLogger(new DebugLogger());
        Logs.AddLogger(new FileLogger("log.txt"));
        Logs.Verbosity = LogVerbosity.Trace;

        if (args.Length == 0)
        {
            const string usage = "No project file given. Usage: CasaEngine.Launcher <project.json> [game arguments...]";
            Logs.WriteError(usage);
            Console.Error.WriteLine(usage);
            return 1;
        }

        var projectFileName = args[0];

        EngineEnvironment.ProjectPath = Path.GetFullPath(Path.GetDirectoryName(projectFileName));
        var runtimeContext = GameSettings.CreateRuntimeContext();
        runtimeContext.UIViewRuntimeFactory = new MguiViewRuntimeFactory();
        // ADR-0330: everything after the project file goes to the gameplay code, as is and in order.
        runtimeContext.LaunchArguments = args[1..];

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
}