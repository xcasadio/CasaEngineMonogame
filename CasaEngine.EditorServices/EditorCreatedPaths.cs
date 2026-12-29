using System.Security.Cryptography;

namespace CasaEngine.EditorServices;

/// <summary>
/// The exact files and folders an operation created, noted as it writes them, so that taking the operation back removes
/// nothing else. A path that existed before is never noted; a write that is not noted only leaves a file behind.
/// Recording is per thread and lasts until the instance is disposed.
/// </summary>
public sealed class EditorCreatedPaths : IDisposable
{
    [ThreadStatic]
    private static EditorCreatedPaths? _current;

    private readonly EditorCreatedPaths? _previous;
    private readonly Dictionary<string, string> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase);

    private EditorCreatedPaths()
    {
        _previous = _current;
        _current = this;
    }

    public static EditorCreatedPaths Record() => new();

    /// <summary>The recording in progress on this thread; null when there is none.</summary>
    internal static EditorCreatedPaths? Current => _current;

    /// <summary>Whether this recording noted the file as created.</summary>
    internal bool Created(string filePath) => _files.ContainsKey(Path.GetFullPath(filePath));

    public IReadOnlyCollection<string> Files => _files.Keys;

    /// <summary>The created folders, the deepest first.</summary>
    public IReadOnlyList<string> Directories => _directories.OrderByDescending(path => path.Length).ToList();

    /// <summary>Whether the file still holds what the operation wrote in it last.</summary>
    public bool IsUnchanged(string filePath) => _files.TryGetValue(Path.GetFullPath(filePath), out var stamp) && stamp == Stamp(filePath);

    /// <summary>Forgets paths taken back before the end of the operation: they are no longer what it created.</summary>
    public void Forget(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            _files.Remove(Path.GetFullPath(path));
            _directories.Remove(Path.GetFullPath(path));
        }
    }

    public static void CreateDirectory(string directoryPath)
    {
        var missing = new List<string>();
        for (var path = Path.GetFullPath(directoryPath); path != null && !Directory.Exists(path); path = Path.GetDirectoryName(path))
        {
            missing.Add(path);
        }

        Directory.CreateDirectory(directoryPath);
        _current?._directories.UnionWith(missing);
    }

    /// <summary>Runs a write of one file, and notes the file when the write created it.</summary>
    public static void Write(string filePath, Action write)
    {
        var recorder = _current;
        if (recorder == null)
        {
            write();
            return;
        }

        var fullPath = Path.GetFullPath(filePath);
        bool isOwn = !File.Exists(fullPath) || recorder._files.ContainsKey(fullPath);
        write();
        if (isOwn)
        {
            recorder._files[fullPath] = Stamp(fullPath);
        }
    }

    public void Dispose() => _current = _previous;

    // A file that cannot be read back gets no stamp, so it is never taken for unchanged.
    private static string Stamp(string filePath)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Guid.NewGuid().ToString("N");
        }
    }
}
