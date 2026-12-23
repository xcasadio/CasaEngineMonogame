using CasaEngine.Engine.Plugins;

namespace CasaEngine.EditorServices.Plugins;

/// <summary>
/// Checks what the modules reference, from their files, so that the author learns about a module that cannot work in the delivered
/// game (ADR-0393).
/// </summary>
internal static class PluginReferenceValidator
{
    private const string EditorAssembly = "CasaEngine.Editor";

    private static readonly string[] EditorOnlyAssemblies = { EditorAssembly, "CasaEngine.Editor.Extensibility", "CasaEngine.EditorServices" };

    /// <summary>Why a runtime module cannot be loaded, or null.</summary>
    /// <param name="editorModules">The names of the editor modules of every plugin.</param>
    public static string? FindRuntimeProblem(string assemblyPath, IReadOnlyCollection<string> editorModules)
    {
        foreach (var reference in PluginAssemblyReferences.Read(assemblyPath))
        {
            if (EditorOnlyAssemblies.Contains(reference, StringComparer.OrdinalIgnoreCase) || editorModules.Contains(reference, StringComparer.OrdinalIgnoreCase))
            {
                return $"the runtime module '{Path.GetFileNameWithoutExtension(assemblyPath)}' references '{reference}', which only exists in the editor.";
            }
        }

        return null;
    }

    /// <summary>Why an editor module cannot be loaded, or null.</summary>
    /// <param name="owners">The plugin of each module, by assembly name.</param>
    /// <param name="usesEditorExecutable">True when the module goes past the contract of the plugins.</param>
    public static string? FindEditorProblem(
        PluginManifest plugin,
        string assemblyPath,
        IReadOnlyDictionary<string, PluginManifest> owners,
        out bool usesEditorExecutable)
    {
        usesEditorExecutable = false;
        foreach (var reference in PluginAssemblyReferences.Read(assemblyPath))
        {
            usesEditorExecutable |= string.Equals(reference, EditorAssembly, StringComparison.OrdinalIgnoreCase);
            if (owners.TryGetValue(reference, out var owner)
                && !string.Equals(owner.Id, plugin.Id, StringComparison.OrdinalIgnoreCase)
                && !plugin.Dependencies.Contains(owner.Id, StringComparer.OrdinalIgnoreCase))
            {
                return $"'{Path.GetFileNameWithoutExtension(assemblyPath)}' references '{reference}' of plugin '{owner.Id}', which is not in its Dependencies.";
            }
        }

        return null;
    }
}
