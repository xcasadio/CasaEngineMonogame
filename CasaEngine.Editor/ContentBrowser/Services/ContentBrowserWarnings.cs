using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;

namespace CasaEngine.Editor.ContentBrowser.Services;

/// <summary>Warns once about a file or a folder the content browser cannot read, then again only when it has changed.</summary>
internal static class ContentBrowserWarnings
{
    //  Thumbnails load off the main thread
    private static readonly object SyncRoot = new();
    private static readonly Dictionary<(string Path, string Cause), DateTime> Reported = new();

    public static void WarnOnce(string path, string cause, Exception exception)
    {
        DateTime written = GetWriteTime(path);
        lock (SyncRoot)
        {
            if (Reported.TryGetValue((path, cause), out var reportedWrite) && reportedWrite == written)
            {
                return;
            }

            Reported[(path, cause)] = written;
        }

        Logs.WriteWarning($"[ContentBrowser] {cause} '{path}': {exception.Message}");
    }

    private static DateTime GetWriteTime(string path)
    {
        try
        {
            return File.GetLastWriteTimeUtc(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return DateTime.MinValue;
        }
    }
}
