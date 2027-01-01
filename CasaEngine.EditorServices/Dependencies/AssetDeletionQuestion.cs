using System.Text;

namespace CasaEngine.EditorServices.Dependencies;

/// <summary>What the editor asks before deleting files: the plain question, followed by who uses what would go.</summary>
public static class AssetDeletionQuestion
{
    private const int ShownUsers = 10;

    /// <param name="question">The question asked when nothing uses what is deleted.</param>
    /// <param name="deletedPaths">The full paths of the files and folders to delete.</param>
    /// <param name="unsavedDocuments">The modified documents, which the search has not seen.</param>
    public static string Build(
        string question, AssetDependencyGraph graph, string projectFolder, IReadOnlyList<string> deletedPaths,
        IReadOnlyList<string> unsavedDocuments)
    {
        var users = UsersOfDeleted(graph, projectFolder, deletedPaths);

        var text = new StringBuilder(question);
        if (users.Count > 0)
        {
            text.Append("\n\nUsed by:");
            foreach (var user in users.Take(ShownUsers))
            {
                text.Append("\n- ").Append(Describe(user));
            }

            if (users.Count > ShownUsers)
            {
                text.Append("\nand ").Append(users.Count - ShownUsers).Append(" more");
            }
        }

        Section("The search is incomplete, these files could not be read:", graph.UnreadableFiles);
        Section("Unsaved documents are not searched:", unsavedDocuments);
        return text.ToString();

        void Section(string title, IReadOnlyList<string> entries)
        {
            if (entries.Count > 0)
            {
                text.Append("\n\n").Append(title);
                foreach (var entry in entries.Take(ShownUsers))
                {
                    text.Append("\n- ").Append(entry);
                }

                if (entries.Count > ShownUsers)
                {
                    text.Append("\nand ").Append(entries.Count - ShownUsers).Append(" more");
                }
            }
        }
    }

    /// <summary>
    /// Who uses <paramref name="paths"/> (full paths of files and folders) and would be left without them: the certain ones
    /// first, then by path. What is among those paths is not a user.
    /// </summary>
    public static IReadOnlyList<AssetUser> UsersOfDeleted(
        AssetDependencyGraph graph, string projectFolder, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectFolder));
        // Prepared once: this runs on the thread of the interface, whatever the size of the project and of the selection.
        var deleted = paths
            .Select(path => AssetFileCitations.Normalize(Path.GetRelativePath(folder, Path.GetFullPath(path))))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var deletedSpans = deleted.GetAlternateLookup<ReadOnlySpan<char>>();

        var users = new Dictionary<string, AssetUser>(StringComparer.OrdinalIgnoreCase);
        foreach (var asset in graph.Assets.Where(asset => IsDeleted(AssetFileCitations.Normalize(asset.FileName))))
        {
            Add(graph.UsersOf(asset.Id));
        }

        // A file that is not catalogued, a screen source for instance, may be named by the file beside it.
        foreach (var file in graph.Files.Where(IsDeleted))
        {
            Add(graph.UsersOfFile(file));
        }

        return users.Values.OrderByDescending(user => user.Kind).ThenBy(user => user.Path, StringComparer.Ordinal).ToList();

        // The path itself or one of its folders.
        bool IsDeleted(string path)
        {
            if (deleted.Contains(path))
            {
                return true;
            }

            for (var slash = path.IndexOf('/'); slash >= 0; slash = path.IndexOf('/', slash + 1))
            {
                if (deletedSpans.Contains(path.AsSpan(0, slash)))
                {
                    return true;
                }
            }

            return false;
        }

        void Add(IReadOnlyList<AssetUser> found)
        {
            // What goes with the deletion does not count.
            foreach (var user in found.Where(user => user.IsAssembly || !IsDeleted(user.Path)))
            {
                if (!users.TryGetValue(user.Path, out var known) || known.Kind < user.Kind)
                {
                    users[user.Path] = user;
                }
            }
        }
    }

    /// <summary>A user as it is shown: an assembly by its file name, and how sure the link is.</summary>
    public static string Describe(AssetUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var path = user.IsAssembly ? Path.GetFileName(user.Path) : user.Path;
        return user.Kind == AssetCitationKind.Certain ? path : path + " (by name)";
    }
}
