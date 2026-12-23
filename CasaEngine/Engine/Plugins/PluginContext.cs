using CasaEngine.Framework.Assets.Data;

namespace CasaEngine.Engine.Plugins;

/// <summary>
/// What the engine gives the gameplay code when it initializes its plugin (ADR-0330): the arguments that followed the project
/// file on the command line of the launcher, the folder of the project, and the registry of its typed data schemas.
/// </summary>
public sealed class PluginContext
{
    /// <summary>A context with a schema registry of its own, that no content manager reads.</summary>
    public PluginContext(IReadOnlyList<string> launchArguments, string projectPath)
        : this(launchArguments, projectPath, new TypedDataSchemaRegistry())
    {
    }

    public PluginContext(IReadOnlyList<string> launchArguments, string projectPath, TypedDataSchemaRegistry typedDataSchemas)
    {
        ArgumentNullException.ThrowIfNull(launchArguments);
        ArgumentNullException.ThrowIfNull(typedDataSchemas);

        LaunchArguments = launchArguments;
        ProjectPath = projectPath ?? string.Empty;
        TypedDataSchemas = typedDataSchemas;
    }

    /// <summary>The launch arguments, in order and uninterpreted. Empty in the editor and when no argument was given.</summary>
    public IReadOnlyList<string> LaunchArguments { get; }

    /// <summary>The folder of the project file.</summary>
    public string ProjectPath { get; }

    /// <summary>
    /// Where the plugin declares the types of its <c>.typeddata</c> documents. Declare them during
    /// <see cref="IPluginWithContext.Initialize(PluginContext)"/>: the engine removes these schemas before it loads the
    /// plugin again, and when the plugin throws.
    /// </summary>
    public TypedDataSchemaRegistry TypedDataSchemas { get; }
}
