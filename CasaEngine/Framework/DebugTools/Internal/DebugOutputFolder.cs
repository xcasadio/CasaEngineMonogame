namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>Where the debug tools write their files: beside the captures of the editor, under the temporary folder.</summary>
internal static class DebugOutputFolder
{
    public static string Path => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CasaEngine", "debug-tools");

    /// <summary>A path without a file yet, named from the time; a client never names a file.</summary>
    public static string NewFile(string folder, string prefix, DateTime time, params string[] extensions)
    {
        Directory.CreateDirectory(folder);
        string stem = System.IO.Path.Combine(folder, $"{prefix}-{time:yyyyMMdd-HHmmss}");
        string candidate = stem;
        for (int copy = 2; extensions.Any(extension => File.Exists(candidate + extension)); copy++)
        {
            candidate = $"{stem}-{copy}";
        }

        return candidate;
    }
}
