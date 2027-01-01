using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.EditorServices.Scripting;

/// <summary>
/// Editor-side loader of the gameplay script assembly. The dll is shadow-copied to a
/// unique temp directory and loaded in a collectible context, so the original file
/// stays writable (rebuildable) while the project is open, and the assembly can be
/// unloaded/reloaded after a rebuild.
/// </summary>
public static class EditorScriptAssemblyService
{
    // How old a copy without marker must be before it is taken for one an earlier editor left.
    private static readonly TimeSpan UnmarkedCopyLifetime = TimeSpan.FromDays(7);

    private static readonly string DefaultCopiesRoot = Path.Combine(Path.GetTempPath(), "casaeditor-scripts");

    private static readonly ScriptAssemblyHost Host = new();

    private static string _copiesRoot = DefaultCopiesRoot;

    // The copies made by this editor; created with the first one, kept until the process ends.
    private static EditorScratchFolder? _copies;

    public static Assembly? LoadedAssembly => Host.LoadedAssembly;

    /// <summary>Original dll path the current shadow copy was made from.</summary>
    public static string? LoadedSourcePath { get; private set; }

    public static DateTime LoadedSourceWriteTimeUtc { get; private set; }

    /// <summary>
    /// The sources the loaded assembly was built from, read when it was loaded: another editor on the project may write its own list
    /// afterwards. Null when they are not known.
    /// </summary>
    internal static IReadOnlyList<string>? LoadedSources { get; private set; }

    public static bool IsLoaded => Host.IsLoaded;

    /// <summary>Changes where the copies are written, for the tests; null gives the folder of the temporary files back.</summary>
    internal static void SetCopiesRoot(string? root)
    {
        _copies?.Dispose();
        _copies = null;
        _copiesRoot = root ?? DefaultCopiesRoot;
    }

    /// <summary>
    /// Deletes, under <paramref name="root"/>, the copies written before <paramref name="writtenBefore"/> by the editors that did not
    /// mark their folder. Only a folder that looks like one of those copies is touched: a GUID name, no folder inside, and nothing but
    /// assemblies, symbols and dependency files. A copy that is in use is left.
    /// </summary>
    internal static void DeleteUnmarkedCopies(string root, DateTime writtenBefore)
    {
        try
        {
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (string folder in Directory.GetDirectories(root))
            {
                DeleteUnmarkedCopy(folder, writtenBefore);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Only temporary files: another start will delete them.
        }
    }

    private static void DeleteUnmarkedCopy(string folder, DateTime writtenBefore)
    {
        try
        {
            if (!Guid.TryParseExact(Path.GetFileName(folder), "N", out _)
                || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0
                || Directory.GetLastWriteTimeUtc(folder) >= writtenBefore
                || Directory.GetDirectories(folder).Length != 0)
            {
                return;
            }

            string[] files = Directory.GetFiles(folder);
            if (!Array.TrueForAll(files, IsCopiedFile))
            {
                return;
            }

            // The assemblies first: the one that is loaded cannot be deleted, and its folder then keeps all its files.
            foreach (string file in files.OrderBy(file => file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? 0 : 1))
            {
                File.Delete(file);
            }

            Directory.Delete(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // In use.
        }
    }

    private static bool IsCopiedFile(string file)
        => file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Loads a gameplay dll through a shadow copy. Any previously loaded script
    /// assembly is unregistered and unloaded first, so this is also the reload path.
    /// Plug it into <c>GameSettings.AssemblyManager.AssemblyLoader</c>.
    /// </summary>
    public static Assembly LoadShadowCopy(string dllPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dllPath);

        Unload();

        string fullPath = Path.GetFullPath(dllPath);
        if (_copies == null)
        {
            DeleteUnmarkedCopies(_copiesRoot, DateTime.UtcNow - UnmarkedCopyLifetime);
            _copies = new EditorScratchFolder(_copiesRoot, Guid.NewGuid().ToString("N"));
        }

        string shadowDirectory = Path.Combine(_copies.Path, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(shadowDirectory);

        string shadowPath = Path.Combine(shadowDirectory, Path.GetFileName(fullPath));
        File.Copy(fullPath, shadowPath);
        CopySiblingIfExists(fullPath, shadowDirectory, ".pdb");
        CopySiblingIfExists(fullPath, shadowDirectory, ".deps.json");

        var assembly = Host.Load(shadowPath);
        ElementFactory.RegisterScriptAssembly(assembly);

        LoadedSourcePath = fullPath;
        LoadedSourceWriteTimeUtc = File.GetLastWriteTimeUtc(fullPath);
        LoadedSources = EditorScriptReloadCoordinator.ReadSourceList(EngineEnvironment.ProjectPath, fullPath);
        return assembly;
    }

    /// <summary>
    /// Makes a closed world let go of its script: whatever still holds the world would keep the script assembly loaded.
    /// </summary>
    public static void ReleaseWorldScript(World? world) => world?.ReleaseGameplayProxy();

    /// <summary>
    /// Unregisters and unloads the current script assembly. Returns true when the
    /// collectible context was verifiably collected (or nothing was loaded).
    /// </summary>
    public static bool Unload()
    {
        if (!Host.IsLoaded)
        {
            return true;
        }

        UnregisterLoadedAssembly();
        LoadedSourcePath = null;
        LoadedSourceWriteTimeUtc = default;
        LoadedSources = null;

        bool collected = Host.Unload();
        if (!collected)
        {
            Logs.WriteWarning("The previous script assembly could not be fully unloaded; a script type is still referenced.");
        }

        return collected;
    }

    // In its own frame: a temporary of the caller would keep the assembly alive while its context is checked.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UnregisterLoadedAssembly() => ElementFactory.UnregisterScriptAssembly(Host.LoadedAssembly!);

    private static void CopySiblingIfExists(string dllPath, string shadowDirectory, string extension)
    {
        string source = Path.ChangeExtension(dllPath, extension);
        if (File.Exists(source))
        {
            File.Copy(source, Path.Combine(shadowDirectory, Path.GetFileName(source)));
        }
    }
}
