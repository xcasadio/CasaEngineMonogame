namespace CasaEngine.EditorServices.Dependencies;

/// <summary>What <c>Find Users</c> writes in the console of the editor.</summary>
public static class AssetUsersListing
{
    /// <param name="path">The full path of the file asked about.</param>
    /// <param name="unsavedDocuments">The modified documents, which the search has not seen.</param>
    public static IReadOnlyList<string> Lines(
        AssetDependencyGraph graph, string projectFolder, string path, IReadOnlyList<string> unsavedDocuments)
    {
        var users = AssetDeletionQuestion.UsersOfDeleted(graph, projectFolder, [path]);
        var name = Name(projectFolder, path);
        var lines = new List<string>
        {
            users.Count == 0 ? $"[Find Users] {name}: no user found." : $"[Find Users] {name}: {users.Count} user(s).",
        };
        lines.AddRange(users.Select(user => "[Find Users]   " + AssetDeletionQuestion.Describe(user)));
        lines.AddRange(graph.UnreadableFiles.Select(file => "[Find Users]   not read: " + file));
        lines.AddRange(unsavedDocuments.Select(document => "[Find Users]   unsaved, not searched: " + document));
        return lines;
    }

    /// <summary>The file as the listing names it: relative to the project folder, with <c>/</c>.</summary>
    public static string Name(string projectFolder, string path)
    {
        return Path.GetRelativePath(projectFolder, path).Replace('\\', '/');
    }
}
