using System.Security.Cryptography;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>
/// Generates again the graphs whose effect comes from an older template (design D8). It runs only on request: opening a
/// project rewrites nothing. The graphs are compiled one after the other beside the calling thread, and
/// <see cref="Update"/> writes the files of each on the thread that calls it, as a save does.
/// </summary>
public sealed class MaterialGraphRegeneration
{
    private readonly Queue<string> _remaining;
    private readonly Func<MaterialGraph, string, string, CancellationToken, Task<MaterialGraphBuild>> _build;
    private readonly string _projectPath = EngineEnvironment.ProjectPath;
    private readonly List<string> _edited = [];
    private readonly List<string> _failed = [];
    private Task<MaterialGraphBuild> _pending;
    private string _pendingFile;
    private string _pendingVersion;
    private int _generated;
    private int _left;

    /// <param name="graphFiles">The graph files, relative to the project, as <see cref="FindOutdated"/> gives them.</param>
    public MaterialGraphRegeneration(IReadOnlyList<string> graphFiles,
        Func<MaterialGraph, string, string, CancellationToken, Task<MaterialGraphBuild>> build = null)
    {
        ArgumentNullException.ThrowIfNull(graphFiles);

        _remaining = new Queue<string>(graphFiles);
        _build = build ?? MaterialGraphBuild.CreateAsync;
        Count = graphFiles.Count;
    }

    public int Count { get; }

    /// <summary>The graphs of the project whose effect was generated from an older template. Nothing is written.</summary>
    public static IReadOnlyList<string> FindOutdated()
    {
        var found = new List<string>();
        string root = EngineEnvironment.ProjectPath;
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        {
            return found;
        }

        var options = new EnumerationOptions { RecurseSubdirectories = true };
        foreach (string path in Directory.EnumerateFiles(root, "*" + Constants.FileNameExtensions.MaterialGraph, options))
        {
            string relative = Path.GetRelativePath(root, path);
            // Folders whose name starts with a dot are the editor's own (the cache, the trash).
            if (relative.Split(Path.DirectorySeparatorChar).Any(part => part.StartsWith('.')))
            {
                continue;
            }

            try
            {
                var graph = MaterialGraphJsonSerializer.Load(File.ReadAllText(path), relative);
                // A graph that is only shown is never written.
                if (graph.ReadOnlyReason == null && MaterialGraphFiles.IsFromOlderTemplate(graph))
                {
                    found.Add(relative);
                }
            }
            catch (Exception exception) when (IsRecoverable(exception))
            {
                Logs.WriteWarning($"Material graph '{relative}' cannot be read: {exception.Message}");
            }
        }

        found.Sort(StringComparer.Ordinal);
        return found;
    }

    /// <summary>True once every graph is done, or the project was left.</summary>
    public bool Update()
    {
        if (_projectPath != EngineEnvironment.ProjectPath)
        {
            _left += _remaining.Count + (_pending == null ? 0 : 1);
            _remaining.Clear();
            _pending = null;
            return true;
        }

        if (_pending != null)
        {
            if (!_pending.IsCompleted)
            {
                return false;
            }

            Write();
        }

        while (_pending == null && _remaining.Count > 0)
        {
            Start(_remaining.Dequeue());
        }

        return _pending == null;
    }

    /// <summary>Does every graph left before returning.</summary>
    public void Complete()
    {
        while (!Update())
        {
            try
            {
                _pending.Wait();
            }
            catch (AggregateException)
            {
                // Write reports it.
            }
        }
    }

    /// <summary>What was done, and what was left and why.</summary>
    public string Summary
    {
        get
        {
            var summary = new StringBuilder($"Regenerated {_generated} of {Count} material graphs.");
            if (_left > 0)
            {
                summary.Append($"\n\nThe project was changed: the {_left} graphs that were left were not regenerated.");
            }

            if (_edited.Count > 0)
            {
                summary.Append("\n\nChanged by hand, so kept as they are (save the graph to be asked about them):\n")
                    .AppendJoin('\n', _edited);
            }

            if (_failed.Count > 0)
            {
                summary.Append("\n\nNot generated:\n").AppendJoin('\n', _failed);
            }

            return summary.ToString();
        }
    }

    private void Start(string file)
    {
        string path = Path.Combine(_projectPath, file);
        try
        {
            _pendingFile = file;
            _pendingVersion = Version(path);
            var graph = MaterialGraphJsonSerializer.Load(File.ReadAllText(path), file);
            _pending = _build(graph, file, Path.Combine(_projectPath, ".cache", "material-graphs"), CancellationToken.None);
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            _failed.Add($"{file}: {exception.Message}");
        }
    }

    private void Write()
    {
        var pending = _pending;
        _pending = null;
        try
        {
            var build = pending.GetAwaiter().GetResult();
            string path = Path.Combine(_projectPath, _pendingFile);
            if (!File.Exists(path) || Version(path) != _pendingVersion)
            {
                _failed.Add($"{_pendingFile}: the file changed while it compiled.");
                return;
            }

            var result = MaterialGraphFiles.Save(build);
            if (!build.Succeeded)
            {
                _failed.Add($"{_pendingFile}: {string.Join(" ", build.Errors.Select(error => error.Message))}");
            }
            else if (result.Refusal != null)
            {
                _failed.Add(result.Refusal);
            }
            else if (result.EditedByHand.Count > 0)
            {
                _edited.AddRange(result.EditedByHand);
            }
            else
            {
                _generated++;
            }
        }
        catch (Exception exception) when (IsRecoverable(exception))
        {
            _failed.Add($"{_pendingFile}: {exception.Message}");
        }
    }

    private static string Version(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    // A file, the disk or the compiler must not close the editor.
    private static bool IsRecoverable(Exception exception) => exception is not (OutOfMemoryException or StackOverflowException);
}
