namespace CasaEngine.EditorServices.Plugins;

public enum PluginModuleKind
{
    Runtime,

    /// <summary>The gameplay assembly of the project, loaded after the plugins.</summary>
    Gameplay,

    Editor,
}

/// <summary>A module the editor builds.</summary>
/// <param name="OwnerId">The id of the plugin, or the name of the gameplay assembly.</param>
/// <param name="AssemblyPath">Where the project expects the assembly.</param>
public sealed record PluginBuildModule(string OwnerId, PluginModuleKind Kind, string CsprojPath, string AssemblyPath)
{
    /// <summary>The folder of the project of the module.</summary>
    internal string ProjectPath { get; init; } = string.Empty;
}

/// <summary>The outcome of building every module of a project. After a failure nothing was installed.</summary>
public sealed class PluginBuildResult
{
    public required bool Success { get; init; }

    /// <summary>The module whose build failed, or null.</summary>
    public PluginBuildModule? FailedModule { get; init; }

    /// <summary>The sources of each built module, listed before its build.</summary>
    internal IReadOnlyDictionary<PluginBuildModule, IReadOnlyList<string>> Sources { get; init; } =
        new Dictionary<PluginBuildModule, IReadOnlyList<string>>();

    /// <summary>True when the build did not run at all: <c>dotnet</c> could not be started.</summary>
    internal bool CompilerNotStarted { get; init; }

    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    /// <summary>The folder of the built modules, until the build is installed or discarded.</summary>
    internal EditorScratchFolder? Folder { get; init; }

    /// <summary>Deletes what a build that will not be installed left.</summary>
    public void Discard() => Folder?.Dispose();

    /// <summary>The built assembly of each module, in build order.</summary>
    public IReadOnlyList<(PluginBuildModule Module, string BuiltAssemblyPath)> Outputs { get; init; } = Array.Empty<(PluginBuildModule, string)>();
}
