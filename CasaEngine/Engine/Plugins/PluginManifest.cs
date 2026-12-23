namespace CasaEngine.Engine.Plugins;

/// <summary>A <c>.casaplugin</c> file as the game reads it (ADR-0393). The editor part is known to exist, and never described.</summary>
public sealed class PluginManifest
{
    internal PluginManifest(
        string filePath,
        string id,
        string displayName,
        IReadOnlyList<string> dependencies,
        PluginModuleDescriptor runtime,
        bool hasEditorModule)
    {
        FilePath = filePath;
        Id = id;
        DisplayName = displayName;
        Dependencies = dependencies;
        Runtime = runtime;
        HasEditorModule = hasEditorModule;
    }

    /// <summary>The absolute path of the manifest.</summary>
    public string FilePath { get; }

    /// <summary>The folder of the plugin.</summary>
    public string Directory => Path.GetDirectoryName(FilePath);

    /// <summary>The unique name of the plugin, compared without case.</summary>
    public string Id { get; }

    /// <summary>The name shown to people; the id when the manifest gives none.</summary>
    public string DisplayName { get; }

    /// <summary>The ids of the plugins loaded before this one, whose types it may use.</summary>
    public IReadOnlyList<string> Dependencies { get; }

    /// <summary>The part loaded in the game and in the editor, or null for a plugin of the editor only.</summary>
    public PluginModuleDescriptor Runtime { get; }

    /// <summary>True when the manifest has an <c>Editor</c> section, which the game never reads.</summary>
    public bool HasEditorModule { get; }
}
