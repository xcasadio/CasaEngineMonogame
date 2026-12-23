using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

public sealed class EditorPlayOptionsStoreTests : IDisposable
{
    private readonly string _project = Path.Combine(Path.GetTempPath(), $"play-options-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_project))
        {
            Directory.Delete(_project, recursive: true);
        }
    }

    private void Write(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(EditorPlayOptionsStore.GetPath(_project))!);
        File.WriteAllText(EditorPlayOptionsStore.GetPath(_project), json);
    }

    private void AssertDefault()
    {
        var options = EditorPlayOptionsStore.Load(_project);
        Assert.Equal(GameStartMode.OpenWorld, options.Mode);
        Assert.Empty(options.LaunchArguments);
    }

    [Theory]
    [InlineData(GameStartMode.OpenWorld)]
    [InlineData(GameStartMode.FullGame)]
    public void TheOptions_AreReadBackAsWritten(GameStartMode mode)
    {
        EditorPlayOptionsStore.Save(_project, new EditorPlayOptions { Mode = mode, LaunchArguments = ["--name", "two words", ""] });

        var options = EditorPlayOptionsStore.Load(_project);

        Assert.Equal(mode, options.Mode);
        Assert.Equal(["--name", "two words", ""], options.LaunchArguments);
        Assert.True(File.Exists(Path.Combine(_project, ".casaeditor", "play.editor.json")));
    }

    [Fact]
    public void AMissingFile_GivesTheDefaultOptions() => AssertDefault();

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{ \"mode\": \"nope\" }")]
    [InlineData("{ \"mode\": {} }")]
    [InlineData("{ \"mode\": \"full_game\", \"arguments\": \"--track\" }")]
    [InlineData("{ \"mode\": \"full_game\", \"arguments\": [1] }")]
    public void AFileThatCannotBeRead_GivesTheDefaultOptions(string json)
    {
        Write(json);

        AssertDefault();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("--track 2", "--track", "2")]
    [InlineData("  --track \t 2  ", "--track", "2")]
    [InlineData("--name \"two words\"", "--name", "two words")]
    [InlineData("--name=\"two words\" end", "--name=two words", "end")]
    [InlineData("a \"\" b", "a", "", "b")]
    [InlineData("\"not closed", "not closed")]
    public void ALine_IsSplitAtTheSpacesOutsideQuotes(string? line, params string[] expected)
        => Assert.Equal(expected, EditorPlayOptionsStore.SplitArguments(line));

    [Fact]
    public void JoinedArguments_AreSplitBack()
    {
        string[] arguments = ["--name", "two words", "", "end"];

        Assert.Equal(arguments, EditorPlayOptionsStore.SplitArguments(EditorPlayOptionsStore.JoinArguments(arguments)));
    }
}
