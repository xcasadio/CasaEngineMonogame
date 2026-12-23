namespace CasaEngine.Engine.Plugins;

/// <summary>One entry of the <c>Plugins</c> list of a project file (ADR-0393).</summary>
public sealed class ProjectPluginReference
{
    /// <summary>Path of the <c>.casaplugin</c> manifest, relative to the folder of the project.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>False keeps the entry in the project without loading the plugin.</summary>
    public bool Enabled { get; set; } = true;
}
