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
        DeleteUnused(parent);
        Path = System.IO.Path.Combine(parent, name);
        Directory.CreateDirectory(Path);
        _marker = new FileStream(System.IO.Path.Combine(Path, MarkerName), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
    }

    public string Path { get; }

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
                foreach (var child in Directory.GetDirectories(folder))
                {
                    Directory.Delete(child, recursive: true);
                }

                foreach (var file in Directory.GetFiles(folder))
                {
                    if (!string.Equals(System.IO.Path.GetFileName(file), MarkerName, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Delete(file);
                    }
                }
            }

            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // In use, or an assembly in it is still loaded.
        }
    }
}
