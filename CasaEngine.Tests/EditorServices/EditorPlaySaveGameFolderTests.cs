using CasaEngine.EditorServices.PlayMode;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>Where the games played in the editor save (ADR-0454). Only paths are computed: nothing touches the disk.</summary>
public class EditorPlaySaveGameFolderTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "casa-save-root");
    private static readonly string Project = Path.Combine(Path.GetTempPath(), "projects", "A");

    private static string Resolve(string projectDirectory, string projectName = "My Game")
        => EditorPlaySaveGameFolder.Resolve(Root, projectName, projectDirectory);

    [Fact]
    public void TheEditorFolder_IsNextToTheFolderOfTheGame_NeverInIt()
    {
        string folder = Resolve(Project);

        Assert.StartsWith(Path.Combine(Root, "My Game.editor-play-"), folder);
        Assert.Equal("SaveGames", Path.GetFileName(folder));
        Assert.Equal(Path.GetFullPath(Root), Path.GetDirectoryName(Path.GetDirectoryName(folder)));
    }

    [Fact]
    public void TwoProjectsOfTheSameName_InTwoPlaces_DoNotShareAFolder()
        => Assert.NotEqual(Resolve(Project), Resolve(Path.Combine(Path.GetTempPath(), "projects", "B")));

    [Fact]
    public void OneProject_KeepsItsFolder_HoweverItsPathIsWritten()
    {
        Assert.Equal(Resolve(Project), Resolve(Project + Path.DirectorySeparatorChar));
        Assert.Equal(Resolve(Project), Resolve(Project.ToUpperInvariant()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Project name undefined")]
    [InlineData("..")]
    public void AProjectNameTheGameWouldRefuse_IsRefused(string projectName)
        => Assert.Throws<InvalidOperationException>(() => Resolve(Project, projectName));
}
