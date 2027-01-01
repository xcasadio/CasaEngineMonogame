using CasaEngine.EditorServices.Publishing;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

public sealed partial class GamePublisherTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("casaengine-publisher-").FullName;
    private readonly PublishProject _project = new();

    public void Dispose()
    {
        _project.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private string Engine
    {
        get
        {
            var engine = Path.Combine(_folder, "engine");
            Directory.CreateDirectory(Path.Combine(engine, "Licences"));
            File.WriteAllText(Path.Combine(engine, "LICENSE"), "engine licence");
            Directory.CreateDirectory(Path.Combine(engine, "Tools"));
            File.WriteAllText(Path.Combine(engine, "Tools", "debug-tool-types.txt"), "FreeCamera\nDebugToolsMenu\n");
            File.WriteAllText(Path.Combine(engine, "Licences", "MonoGame.txt"), "library licence");
            return engine;
        }
    }

    [Fact]
    public void ThePublicationHoldsTheExecutableTheGameTheLicencesAndItsMarker()
    {
        _project.Asset("a.world");
        var output = Path.Combine(_folder, "out");

        var report = Publisher().Publish(new GamePublishRequest(_project.ProjectFile, output, Engine));

        Assert.Equal(output, report.OutputFolder);
        Assert.Equal("exe", File.ReadAllText(Path.Combine(output, "Sample.exe")));
        Assert.True(File.Exists(Path.Combine(output, "Game", "project.json")));
        Assert.True(File.Exists(Path.Combine(output, "Licences", "LICENSE")));
        Assert.True(File.Exists(Path.Combine(output, "Licences", "MonoGame.txt")));
        Assert.Empty(Directory.GetFiles(output, "*.pdb", SearchOption.AllDirectories));
        var marker = JObject.Parse(File.ReadAllText(Path.Combine(output, "publication.json")));
        Assert.Equal(["Name", "FormatVersion"], marker.Properties().Select(property => property.Name));
        Assert.Equal("Sample", (string?)marker["Name"]);
        Assert.False(Directory.Exists(output + ".work"));
    }

    [Theory]
    [InlineData("out")]
    [InlineData("")]
    public void AnOutputInTheProjectIsRefused(string inside)
    {
        var output = Path.Combine(_project.Root, inside);

        Assert.Throws<PublishException>(() => Publisher().Publish(new GamePublishRequest(_project.ProjectFile, output, Engine)));
        Assert.False(File.Exists(Path.Combine(output, "publication.json")));
    }

    [Fact]
    public void AForeignFolderIsRefusedAndLeftAsItIs()
    {
        var output = Directory.CreateDirectory(Path.Combine(_folder, "documents")).FullName;
        File.WriteAllText(Path.Combine(output, "letter.txt"), "mine");

        Assert.Throws<PublishException>(() => Publisher().Publish(new GamePublishRequest(_project.ProjectFile, output, Engine)));

        Assert.Equal(["letter.txt"], Directory.GetFileSystemEntries(output).Select(Path.GetFileName));
    }

    [Fact]
    public void APreviousPublicationIsReplaced()
    {
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        Publisher().Publish(request);
        File.WriteAllText(Path.Combine(output, "stale.dll"), "old");

        Publisher().Publish(request);

        Assert.False(File.Exists(Path.Combine(output, "stale.dll")));
        Assert.True(File.Exists(Path.Combine(output, "Sample.exe")));
    }

    [Fact]
    public void AFailureKeepsThePreviousPublication()
    {
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        Publisher().Publish(request);

        var failing = new GamePublisher(publishLauncher: _ => throw new PublishException("no SDK"));
        Assert.Throws<PublishException>(() => failing.Publish(request));

        Assert.True(File.Exists(Path.Combine(output, "Sample.exe")));
        Assert.False(Directory.Exists(output + ".work"));
    }

    [Fact]
    public void APreviousPublicationThatCannotBePutBackIsKeptAndNamed()
    {
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        Publisher().Publish(request);
        var moves = 0;
        var failing = new GamePublisher(
            publishLauncher: FakeLauncher(null),
            moveFolder: (from, to) =>
            {
                // The old publication leaves its place, then nothing can take it: neither the new one nor itself.
                if (moves++ > 0)
                {
                    throw new IOException("locked");
                }

                Directory.Move(from, to);
            });

        var error = Assert.Throws<PublishException>(() => failing.Publish(request));

        var previous = output + ".previous";
        Assert.True(File.Exists(Path.Combine(previous, "Sample.exe")));
        Assert.Contains(previous, error.Message);
    }

    [Fact]
    public void AForeignFolderAtThePlaceOfTheWorkFolderIsRefused()
    {
        var output = Path.Combine(_folder, "out");
        Directory.CreateDirectory(output + ".work");
        File.WriteAllText(Path.Combine(output + ".work", "letter.txt"), "mine");

        Assert.Throws<PublishException>(() => Publisher().Publish(new GamePublishRequest(_project.ProjectFile, output, Engine)));

        Assert.True(File.Exists(Path.Combine(output + ".work", "letter.txt")));
    }

    private static GamePublisher Publisher(
        Action<string>? afterLauncher = null, Func<string, int, string, int?>? startGame = null) => new(
        publishLauncher: FakeLauncher(afterLauncher),
        startGame: startGame);

    private static Action<LauncherPublication> FakeLauncher(Action<string>? afterLauncher) => launcher =>
    {
        Directory.CreateDirectory(launcher.OutputFolder);
        File.WriteAllText(Path.Combine(launcher.OutputFolder, launcher.GameName + ".exe"), "exe");
        File.WriteAllText(Path.Combine(launcher.OutputFolder, "library.pdb"), "symbols");
        // Any assembly stands for the engine: the check reads the names of its types.
        File.Copy(typeof(GamePublisherTests).Assembly.Location, Path.Combine(launcher.OutputFolder, "CasaEngine.dll"));
        afterLauncher?.Invoke(launcher.OutputFolder);
    };
}
