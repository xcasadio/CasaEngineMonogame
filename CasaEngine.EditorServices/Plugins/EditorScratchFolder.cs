namespace CasaEngine.EditorServices.Plugins;

/// <summary>
/// A temporary folder of this editor, such as the copies of the modules it loaded. A marker file kept open says that it is in use;
/// the system closes it when the editor ends, even after a crash, and the next editor deletes the folder.
/// </summary>
internal sealed class EditorScratchFolder : IDisposable
{
    private const string MarkerName = ".casaeditor-in-use";

    private readonly FileStream _marker;

    /// <summary>Creates <paramref name="name"/> in <paramref name="parent"/>, after having deleted the folders no editor uses there.</summary>
    public EditorScratchFolder(string parent, string name)
    {
        // Absolute, because the current folder may change before the end.
        parent = System.IO.Path.GetFullPath(parent);
        DeleteUnused(parent);
        Path = System.IO.Path.Combine(parent, name);
        Directory.CreateDirectory(Path);
        _marker = new FileStream(System.IO.Path.Combine(Path, MarkerName), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
    }

    public string Path { get; }

    // Eight characters, because the paths of a build are already long; drawn again when a folder has them already.
    internal const int BuildIdLength = 8;

    /// <summary>A folder of <paramref name="parent"/> that does not exist: <paramref name="prefix"/> followed by a short identifier.</summary>
    /// <param name="draw">Replaces the identifiers in the tests.</param>
    internal static string NewFolderPath(string parent, string prefix, Func<string>? draw = null)
    {
        string path;
        do
        {
            var id = draw != null ? draw() : Guid.NewGuid().ToString("N")[..BuildIdLength];
            path = System.IO.Path.Combine(parent, prefix + id);
        }
        while (Directory.Exists(path));

        return path;
    }

    /// <summary>Deletes the folder. What is still open in it is left for the next editor.</summary>
    public void Dispose()
    {
        _marker.Dispose();
        TryDelete(Path);
    }

    private static void DeleteUnused(string parent)
    {
        try
        {
            if (!Directory.Exists(parent))
            {
                return;
            }

            foreach (var folder in Directory.GetDirectories(parent))
            {
                TryDelete(folder);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Only temporary files: another start will delete them.
        }
    }

    // A folder without marker was not made here, and one whose marker cannot be opened is in use: neither is touched.
    private static void TryDelete(string folder)
    {
        var markerPath = System.IO.Path.Combine(folder, MarkerName);
        try
        {
            if (!File.Exists(markerPath))
            {
                return;
            }

            // Held until the rest is gone, so that a deletion that fails half-way is taken up again later.
            using (new FileStream(markerPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                DeleteContent(folder, markerPath);
            }

            File.Delete(markerPath);
            Directory.Delete(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // In use, or an assembly in it is still loaded.
        }
    }

    // Not Directory.Delete with recursive: it stops at a link inside the folder. The link is deleted, never what it points to.
    private static void DeleteContent(string folder, string? keptFile)
    {
        foreach (var child in Directory.GetDirectories(folder))
        {
            if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0)
            {
                DeleteContent(child, keptFile: null);
            }

            Directory.Delete(child);
        }

        foreach (var file in Directory.GetFiles(folder))
        {
            if (!string.Equals(file, keptFile, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(file);
            }
        }
    }
}
