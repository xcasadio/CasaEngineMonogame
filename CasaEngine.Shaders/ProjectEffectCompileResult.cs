using System.Collections.Generic;

namespace CasaEngine.Shaders;

/// <summary>
/// The outcome of <see cref="ProjectEffectCache.Compile"/> for one effect source of a project (ADR-0297).
/// </summary>
public sealed class ProjectEffectCompileResult
{
    internal ProjectEffectCompileResult(
        string sourceRelativePath,
        string cachePath,
        bool succeeded,
        string logs,
        IReadOnlyList<string> sources,
        IReadOnlyList<string> ignoredDependencies)
    {
        SourceRelativePath = sourceRelativePath;
        CachePath = cachePath;
        Succeeded = succeeded;
        Logs = logs ?? string.Empty;
        Sources = sources;
        IgnoredDependencies = ignoredDependencies;
    }

    /// <summary>The effect source, relative to the project root, with <c>/</c> as separator.</summary>
    public string SourceRelativePath { get; }

    /// <summary>The full path of the derived file, written only when <see cref="Succeeded"/> is true.</summary>
    public string CachePath { get; }

    /// <summary>True when the effect compiled and its derived file was written.</summary>
    public bool Succeeded { get; }

    /// <summary>The compiler's diagnostics (warnings on success, errors on failure); empty when it gave none.</summary>
    public string Logs { get; }

    /// <summary>
    /// The sources recorded in the derived file, relative to the project root: the effect source first, then its
    /// dependencies under the project root. Empty on failure.
    /// </summary>
    public IReadOnlyList<string> Sources { get; }

    /// <summary>The dependencies the compiler reported outside the project root, not recorded in the derived file.</summary>
    public IReadOnlyList<string> IgnoredDependencies { get; }
}
