using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CasaEngine.EditorServices.Dependencies;

namespace CasaEngine.Editor.Controls;

/// <summary>The <c>Find Users</c> searches in progress; each writes its result once, on the thread that calls <see cref="Update"/>.</summary>
internal sealed class AssetUsersLookup
{
    private readonly Action<string> _write;
    private readonly List<Pending> _pending = new();

    private sealed record Pending(
        Task<AssetDependencyGraph> Search, string ProjectFolder, string Path, IReadOnlyList<string> Unsaved);

    public AssetUsersLookup(Action<string> write)
    {
        _write = write;
    }

    public void Find(Task<AssetDependencyGraph> search, string projectFolder, string path, IReadOnlyList<string> unsavedDocuments)
    {
        _write($"[Find Users] Looking for the files that use {AssetUsersListing.Name(projectFolder, path)}...");
        _pending.Add(new Pending(search, projectFolder, path, unsavedDocuments));
    }

    /// <summary>Once a frame; a test of one count when no search is awaited.</summary>
    public void Update()
    {
        for (var i = 0; i < _pending.Count; i++)
        {
            var pending = _pending[i];
            if (!pending.Search.IsCompleted)
            {
                continue;
            }

            _pending.RemoveAt(i--);
            Write(pending);
        }
    }

    private void Write(Pending pending)
    {
        try
        {
            var graph = pending.Search.GetAwaiter().GetResult();
            foreach (var line in AssetUsersListing.Lines(graph, pending.ProjectFolder, pending.Path, pending.Unsaved))
            {
                _write(line);
            }
        }
        catch (Exception exception)
        {
            var name = AssetUsersListing.Name(pending.ProjectFolder, pending.Path);
            _write($"[Find Users] {name} could not be searched: {exception.Message}");
        }
    }
}
