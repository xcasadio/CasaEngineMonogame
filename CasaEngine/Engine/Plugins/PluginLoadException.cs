namespace CasaEngine.Engine.Plugins;

/// <summary>Stops a game whose enabled plugins did not all load, after every plugin was tried (ADR-0393).</summary>
public sealed class PluginLoadException : Exception
{
    public PluginLoadException(IReadOnlyList<PluginFailure> failures)
        : base("The project has plugins that cannot be loaded:" + System.Environment.NewLine + string.Join(System.Environment.NewLine, failures),
            failures.FirstOrDefault(failure => failure.Exception != null)?.Exception)
    {
        Failures = failures;
    }

    /// <summary>Every failure, in the order the plugins were tried.</summary>
    public IReadOnlyList<PluginFailure> Failures { get; }
}
