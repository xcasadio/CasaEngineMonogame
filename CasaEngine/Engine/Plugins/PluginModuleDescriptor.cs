namespace CasaEngine.Engine.Plugins;

/// <summary>One assembly of a plugin: its runtime part or its editor part. Both paths are absolute.</summary>
/// <param name="AssemblyPath">The assembly to load, inside the folder of the plugin.</param>
/// <param name="CsprojPath">The C# project the editor builds it from, or null for an assembly used as it is.</param>
public sealed record PluginModuleDescriptor(string AssemblyPath, string CsprojPath)
{
    /// <summary>The simple name of the assembly, by which other modules reference it.</summary>
    public string AssemblyName => Path.GetFileNameWithoutExtension(AssemblyPath);
}
