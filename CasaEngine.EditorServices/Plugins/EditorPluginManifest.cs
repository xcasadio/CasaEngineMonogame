using CasaEngine.Engine.Plugins;

namespace CasaEngine.EditorServices.Plugins;

/// <summary>A <c>.casaplugin</c> file as the editor reads it: the part of the game, and the editor module it leaves out (ADR-0393).</summary>
public sealed class EditorPluginManifest
{
    private EditorPluginManifest(PluginManifest plugin, PluginModuleDescriptor? editor)
    {
        Plugin = plugin;
        Editor = editor;
    }

    public PluginManifest Plugin { get; }

    /// <summary>The module loaded in the editor only, or null.</summary>
    public PluginModuleDescriptor? Editor { get; }

    /// <exception cref="InvalidDataException">The manifest is invalid, or its two modules share a folder.</exception>
    public static EditorPluginManifest Read(string filePath) => Read(PluginManifestReader.Read(filePath));

    /// <summary>Reads the editor section of a manifest the game part of which is already read.</summary>
    /// <exception cref="InvalidDataException">The editor section is invalid, or the two modules share a folder.</exception>
    public static EditorPluginManifest Read(PluginManifest plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        if (!plugin.HasEditorModule)
        {
            return new EditorPluginManifest(plugin, null);
        }

        var section = PluginManifestReader.ReadRoot(plugin.FilePath)[PluginManifestReader.EditorSection]!;
        var editor = PluginManifestReader.ReadModule(plugin.FilePath, section, PluginManifestReader.EditorSection);
        if (plugin.Runtime != null)
        {
            var editorFolder = Path.GetDirectoryName(editor.AssemblyPath)!;
            var runtimeFolder = Path.GetDirectoryName(plugin.Runtime.AssemblyPath)!;
            if (string.Equals(editorFolder, runtimeFolder, StringComparison.OrdinalIgnoreCase)
                || PluginManifestReader.IsInside(editorFolder, runtimeFolder)
                || PluginManifestReader.IsInside(runtimeFolder, editorFolder))
            {
                // A game leaves the editor modules out by folder: a shared one would deliver them, or lose the game part.
                throw PluginManifestReader.Error(plugin.FilePath, PluginManifestReader.EditorSection + ".Assembly",
                    $"its folder must be apart from the one of '{plugin.Runtime.AssemblyPath}'.");
            }
        }

        return new EditorPluginManifest(plugin, editor);
    }
}
