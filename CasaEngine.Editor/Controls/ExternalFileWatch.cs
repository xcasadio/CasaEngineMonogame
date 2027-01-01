#nullable enable

using System;
using System.IO;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Tells whether another program changed a file a document read. The content is compared, not the date: a write that
/// leaves the same bytes, or a write of the editor followed by <see cref="Follow"/>, is not a change.
/// </summary>
internal sealed class ExternalFileWatch : IDisposable
{
    private FileSystemWatcher? _watcher;
    private string? _path;
    private byte[]? _known;
    private volatile bool _signalled;

    /// <summary>Whether the file system reported something since the last <see cref="TakeSignal"/>.</summary>
    public bool TakeSignal()
    {
        if (!_signalled)
        {
            return false;
        }

        _signalled = false;
        return true;
    }

    /// <summary>Reports again at the next <see cref="TakeSignal"/>, for a file that could not be read yet.</summary>
    public void SignalAgain() => _signalled = true;

    /// <summary>Takes the present content of <paramref name="fullPath"/> as the one the document holds.</summary>
    public void Follow(string fullPath)
    {
        string path = Path.GetFullPath(fullPath);
        bool samePath = string.Equals(path, _path, StringComparison.OrdinalIgnoreCase);
        _path = path;
        _known = TryRead();
        if (!samePath)
        {
            Watch();
        }
    }

    /// <summary>Follows the same content to the path its file was renamed to.</summary>
    public void MoveTo(string fullPath)
    {
        string path = Path.GetFullPath(fullPath);
        if (!string.Equals(path, _path, StringComparison.OrdinalIgnoreCase))
        {
            _path = path;
            Watch();
        }
    }

    /// <summary>The present content when it differs from the one the document holds; null when it is the same, or when the
    /// file cannot be read (it is gone, or still being written).</summary>
    public byte[]? ReadChange()
    {
        byte[]? content = TryRead();
        return content == null || (_known != null && content.AsSpan().SequenceEqual(_known)) ? null : content;
    }

    /// <summary>Takes <paramref name="content"/> as known: the author accepted to lose it, or was told about it.</summary>
    public void Accept(byte[] content) => _known = content;

    public void Dispose()
    {
        _watcher?.Dispose();
        _watcher = null;
    }

    private byte[]? TryRead()
    {
        if (_path == null)
        {
            return null;
        }

        try
        {
            return File.ReadAllBytes(_path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Watch()
    {
        Dispose();

        string? directory = Path.GetDirectoryName(_path);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return;
        }

        // Dispose releases the handlers with the watcher.
        _watcher = new FileSystemWatcher(directory, Path.GetFileName(_path!))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.Size,
        };
        _watcher.Changed += (_, _) => _signalled = true;
        _watcher.Created += (_, _) => _signalled = true;
        _watcher.Renamed += (_, _) => _signalled = true;
        _watcher.EnableRaisingEvents = true;
    }
}
