namespace CasaEngine.EditorServices;

/// <summary>
/// Writes a file of the project beside the old one, then exchanges them (ADR-0528): a write that fails or is stopped leaves
/// the old content whole. The folder of the file must exist.
/// </summary>
internal static class SafeFileWrite
{
    // The Content Browser hides this extension (ContentBrowserConfig.ExcludedExtensions).
    private const string TemporaryExtension = ".tmp";

    /// <summary>
    /// True for what a stopped write leaves behind: exactly <c>&lt;name&gt;.&lt;32 hexadecimal digits&gt;.tmp</c>. Any other .tmp
    /// file is the author's.
    /// </summary>
    internal static bool IsLeftover(string path)
    {
        if (!path.EndsWith(TemporaryExtension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string stagedName = Path.GetFileNameWithoutExtension(path);
        string mark = Path.GetExtension(stagedName);
        return mark.Length == 33 && mark.Length < stagedName.Length && Guid.TryParseExact(mark[1..], "N", out _);
    }

    internal static void Write(string path, byte[] content) => Write(path, stream => stream.Write(content));

    internal static void Write(string path, Action<Stream> writeContent)
    {
        string staged = Stage(path, writeContent);
        try
        {
            Exchange(staged, path);
        }
        catch (UnauthorizedAccessException exception) when (IsWritable(path))
        {
            // The move says "access denied" for a file another program holds, where a write in place said IOException:
            // the callers of a save expect the latter.
            TryDelete(staged);
            throw new IOException($"'{path}' is held by another program.", exception);
        }
        catch
        {
            TryDelete(staged);
            throw;
        }
    }

    private static bool IsWritable(string path) => File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) == 0;

    internal static string Stage(string path, byte[] content) => Stage(path, stream => stream.Write(content));

    /// <summary>
    /// The new content, forced to the disk in a temporary file beside <paramref name="path"/>, whose path is returned. Nothing
    /// is left when it cannot be written.
    /// </summary>
    internal static string Stage(string path, Action<Stream> writeContent)
    {
        string staged = $"{path}.{Guid.NewGuid():N}{TemporaryExtension}";
        bool isCreated = false;
        try
        {
            using var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            isCreated = true;
            writeContent(stream);
            stream.Flush(flushToDisk: true);
        }
        catch
        {
            if (isCreated)
            {
                TryDelete(staged);
            }

            throw;
        }

        return staged;
    }

    /// <summary>Puts a staged content in the place of the file, which may not exist yet.</summary>
    internal static void Exchange(string staged, string path) => File.Move(staged, path, true);

    internal static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Left behind: the failure that led here is the one that matters.
        }
    }
}
