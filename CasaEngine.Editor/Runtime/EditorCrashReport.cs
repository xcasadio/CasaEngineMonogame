using System;
using System.IO;
using System.Text;

namespace CasaEngine.Editor.Runtime;

/// <summary>Writes the report of a crash of the editor. Writing it never replaces the error it reports.</summary>
public static class EditorCrashReport
{
    public const string FileName = "editor-automation-error.txt";

    /// <summary>
    /// Writes <paramref name="error"/> to <paramref name="preferredPath"/>, or to <see cref="FileName"/> in
    /// <paramref name="fallbackDirectory"/> when that path refuses the write. When both refuse, the report goes to the
    /// error output. Nothing is thrown, so the caller can rethrow the original error.
    /// </summary>
    /// <returns>The path of the written report, or null when no file could be written.</returns>
    public static string Write(Exception error, string preferredPath, string fallbackDirectory)
    {
        ArgumentNullException.ThrowIfNull(error);

        var builder = new StringBuilder();
        builder.AppendLine("CasaEngine Editor automation failure");
        builder.AppendLine($"Captured at: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
        builder.AppendLine();
        builder.AppendLine(error.ToString());
        string report = builder.ToString();

        return TryWrite(preferredPath, report)
               ?? TryWrite(Path.Combine(fallbackDirectory, FileName), report)
               ?? WriteToErrorOutput(report);
    }

    private static string TryWrite(string path, string report)
    {
        try
        {
            string fullPath = Path.GetFullPath(path);
            string directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(fullPath, report);
            return fullPath;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or ArgumentException or NotSupportedException
                                              or System.Security.SecurityException)
        {
            Console.Error.WriteLine($"The crash report could not be written to '{path}': {exception.Message}");
            return null;
        }
    }

    private static string WriteToErrorOutput(string report)
    {
        Console.Error.WriteLine(report);
        return null;
    }
}
