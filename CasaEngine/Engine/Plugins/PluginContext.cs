namespace CasaEngine.Engine.Plugins;

/// <summary>
/// What the engine gives the gameplay code when it initializes its plugin (ADR-0330): the arguments that followed the project
/// file on the command line of the launcher, and the folder of the project.
/// </summary>
public sealed class PluginContext
{
    public PluginContext(IReadOnlyList<string> launchArguments, string projectPath)
    {
        ArgumentNullException.ThrowIfNull(launchArguments);

        LaunchArguments = launchArguments;
        ProjectPath = projectPath ?? string.Empty;
    }

    /// <summary>The launch arguments, in order and uninterpreted. Empty in the editor and when no argument was given.</summary>
    public IReadOnlyList<string> LaunchArguments { get; }

    /// <summary>The folder of the project file.</summary>
    public string ProjectPath { get; }
}
