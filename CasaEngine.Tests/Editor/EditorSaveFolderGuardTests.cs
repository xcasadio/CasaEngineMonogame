using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The editor keeps its save games apart from those of the real game (ADR-0454) by one call of its constructor. GameEditor opens a
/// window and a device, so no test builds it: the call is read in its source.
/// </summary>
public class EditorSaveFolderGuardTests
{
    private const string Call = "EditorGameSessionService.SeparateSaveGames(GameSettings.SaveGames);";

    [Fact]
    public void TheEditor_SeparatesTheSaveGamesWhenItStarts()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.Editor.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        string[] lines = File.ReadAllLines(Path.Combine(directory.FullName, "CasaEngine.Editor", "GameEditor.cs"));

        int constructor = Array.FindIndex(lines, line => line.Contains("public GameEditor("));
        Assert.True(constructor >= 0, "The constructor of GameEditor was not found.");
        int end = Array.FindIndex(lines, constructor, line => line == "    }");
        Assert.Contains(lines[constructor..end], line => line.Trim() == Call);
    }
}
