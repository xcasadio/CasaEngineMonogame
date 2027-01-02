using System.Text.RegularExpressions;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Every dialog of the editor goes through <c>EditorDialog</c> (ADR-0537): no other file makes its own window.</summary>
public sealed class EditorDialogGuardTests
{
    // The files that may make or show a window themselves, and why.
    private static readonly Dictionary<string, string> Allowed = new()
    {
        ["EditorDialog.cs"] = "the one way to open a dialog",
        ["GameEditor.cs"] = "the main window",
        ["InlineRenameOverlay.cs"] = "a field laid over a card, not a dialog",
    };

    [Fact]
    public void NoFileOfTheEditor_MakesAWindowOfItsOwn()
    {
        string root = TestRepository.FindRoot();
        var windowMade = new Regex(@"new MGWindow\(|\bMGWindow \w+ = new\(|AddNestedWindow\(|PushModalWindow\(|\bModalWindow = |\bWindows\.Add\(");
        var found = Directory.EnumerateFiles(Path.Combine(root, "CasaEngine.Editor"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                           && !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .Where(path => !Allowed.ContainsKey(Path.GetFileName(path)))
            .Where(path => File.ReadLines(path).Any(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal) && windowMade.IsMatch(line)))
            .Select(path => Path.GetRelativePath(root, path))
            .ToList();

        Assert.True(found.Count == 0, "Open these windows with EditorDialog:\n" + string.Join("\n", found));
    }
}
