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
        Assert.Equal(["Name", "FormatVersion", "Files"], marker.Properties().Select(property => property.Name));
        Assert.Equal("Sample", (string?)marker["Name"]);
        var listed = ((JObject)marker["Files"]!).Properties().Select(property => property.Name).ToList();
        Assert.Contains("Sample.exe", listed);
        Assert.Contains("Game/project.json", listed);
        Assert.Contains("Licences/LICENSE", listed);
        Assert.DoesNotContain("library.pdb", listed);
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

    // Refused at once: a build would find its own output among its sources.
    [Theory]
    [InlineData("code/Release")]
    [InlineData("code")]
    [InlineData("alias-of-the-project/Release")]
    [InlineData("alias-of-the-code/Release")]
    public void AnOutputInAFolderOfTheSourcesIsRefusedAtOnce(string inside)
    {
        var code = Directory.CreateDirectory(Path.Combine(_folder, "code")).FullName;
        File.WriteAllText(Path.Combine(code, "Sample.csproj"), "<Project />");
        var settings = new JObject
        {
            ["ProjectName"] = "Sample",
            ["GameplayDllName"] = "Sample.dll",
            ["GameplayCsprojName"] = Path.Combine(code, "Sample.csproj"),
        };
        _project.Write("Sample.json", settings.ToString());
        var aliases = new[] { (Path.Combine(_folder, "alias-of-the-project"), _project.Root), (Path.Combine(_folder, "alias-of-the-code"), code) };
        foreach (var (link, target) in aliases)
        {
            CreateJunction(link, target);
        }

        try
        {
            var publisher = new GamePublisher(publishLauncher: _ => Assert.Fail("The launcher was published."));

            var error = Assert.Throws<PublishException>(() => publisher.Publish(
                new GamePublishRequest(_project.ProjectFile, Path.Combine(_folder, inside), Engine)));

            Assert.Contains("apart from", error.Message);
        }
        finally
        {
            foreach (var (link, _) in aliases)
            {
                Directory.Delete(link);
            }
        }
    }

    [Fact]
    public void AnEmptyOutputIsRefusedWithAMessage()
    {
        Assert.Throws<PublishException>(() => Publisher().Publish(new GamePublishRequest(_project.ProjectFile, " ", Engine)));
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
        Publisher(afterLauncher: game =>
        {
            Directory.CreateDirectory(Path.Combine(game, "old"));
            File.WriteAllText(Path.Combine(game, "old", "library.dll"), "old");
        }).Publish(request);

        var report = Publisher().Publish(request);

        Assert.False(Directory.Exists(Path.Combine(output, "old")));
        Assert.True(File.Exists(Path.Combine(output, "Sample.exe")));
        Assert.False(Directory.Exists(output + ".previous"));
        Assert.Empty(report.Warnings);
    }

    [Theory]
    [InlineData("""{ "articles": [ 1 ] }""")]
    [InlineData("""{ "Name": "Sample", "FormatVersion": 2 }""")]
    [InlineData("""{ "Name": "Sample", "FormatVersion": 2, "Files": "chapter.docx" }""")]
    [InlineData("""{ "Name": "Other", "FormatVersion": 2, "Files": [ "chapter.docx" ] }""")]
    [InlineData("not json")]
    [InlineData("""{ "Name": "Sample", "FormatVersion": 99999999999999999999, "Files": {} }""")]
    public void AFolderWhosePublicationJsonDoesNotProveItIsRefused(string marker)
    {
        var output = Directory.CreateDirectory(Path.Combine(_folder, "documents")).FullName;
        File.WriteAllText(Path.Combine(output, "publication.json"), marker);
        File.WriteAllText(Path.Combine(output, "chapter.docx"), "mine");

        Assert.Throws<PublishException>(() => Publisher().Publish(new GamePublishRequest(_project.ProjectFile, output, Engine)));

        Assert.Equal("mine", File.ReadAllText(Path.Combine(output, "chapter.docx")));
        Assert.Equal(marker, File.ReadAllText(Path.Combine(output, "publication.json")));
    }

    [Theory]
    [InlineData("README.txt")]
    [InlineData(".git/HEAD")]
    [InlineData("Game/save1.sav")]
    public void AFileAddedToAPublicationIsNamedAndNothingIsErased(string added)
    {
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        Publisher().Publish(request);
        var file = Path.Combine(output, added);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "mine");

        var error = Assert.Throws<PublishException>(() => Publisher().Publish(request));

        Assert.Contains(added.Split('/')[0], error.Message);
        Assert.Equal("mine", File.ReadAllText(file));
        Assert.True(File.Exists(Path.Combine(output, "Sample.exe")));
    }

    // The marker records what each file held: a name alone would let a retouched file be overwritten.
    [Theory]
    [InlineData("Game/project.json", "retouched by hand")]
    [InlineData("Sample.exe", "EXE")]
    public void APublishedFileChangedSinceIsNamedAndNothingIsErased(string file, string content)
    {
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        Publisher().Publish(request);
        File.WriteAllText(Path.Combine(output, file), content);

        var error = Assert.Throws<PublishException>(() => Publisher().Publish(request));

        Assert.Contains(file, error.Message);
        Assert.Contains("changed", error.Message);
        Assert.Equal(content, File.ReadAllText(Path.Combine(output, file)));
        Assert.True(File.Exists(Path.Combine(output, "publication.json")));
    }

    [Fact]
    public void AFileAddedWhileThePublicationIsMadeStopsTheReplacement()
    {
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        Publisher().Publish(request);

        var publisher = Publisher(afterLauncher: _ => File.WriteAllText(Path.Combine(output, "late.txt"), "mine"));
        Assert.Throws<PublishException>(() => publisher.Publish(request));

        Assert.Equal("mine", File.ReadAllText(Path.Combine(output, "late.txt")));
    }

    [Theory]
    [InlineData("inside")]
    [InlineData("output")]
    [InlineData("work")]
    public void ALinkIsNeverReplacedNorFollowed(string where)
    {
        var target = Directory.CreateDirectory(Path.Combine(_folder, "target")).FullName;
        File.WriteAllText(Path.Combine(target, "letter.txt"), "mine");
        File.WriteAllText(Path.Combine(target, ".casaengine-publication-work"), "");
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        if (where == "inside")
        {
            Publisher().Publish(request);
        }

        var link = where switch { "inside" => Path.Combine(output, "link"), "output" => output, _ => output + ".work" };
        CreateJunction(link, target);
        try
        {
            Assert.Throws<PublishException>(() => Publisher().Publish(request));

            Assert.Equal("mine", File.ReadAllText(Path.Combine(target, "letter.txt")));
            Assert.True(Directory.Exists(link));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public void WhatTheTrialOfTheGameWritesIsNotPublished()
    {
        var output = Path.Combine(_folder, "out");
        var publisher = Publisher(startGame: (executable, _, logFile, _) =>
        {
            File.WriteAllText(logFile, "[Info] started");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(executable)!, "first-run.cfg"), "written by the game");
            return null;
        });

        publisher.Publish(new GamePublishRequest(_project.ProjectFile, output, Engine, RunSeconds: 1));

        Assert.False(File.Exists(Path.Combine(output, "first-run.cfg")));
    }

    [Fact]
    public void WhatTheTrialOfTheGameChangesIsPublishedUnchanged()
    {
        var output = Path.Combine(_folder, "out");
        var publisher = Publisher(startGame: (executable, _, logFile, _) =>
        {
            File.WriteAllText(logFile, "[Info] started");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(executable)!, "Game", "project.json"), "rewritten by the game");
            return null;
        });

        publisher.Publish(new GamePublishRequest(_project.ProjectFile, output, Engine, RunSeconds: 1));

        Assert.NotEqual("rewritten by the game", File.ReadAllText(Path.Combine(output, "Game", "project.json")));
    }

    private static void CreateJunction(string link, string target)
    {
        using var process = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
            })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    // Perforce and others leave assets read-only: the copies are not, or the next publications could not remove them.
    [Fact]
    public void AReadOnlyAssetDoesNotBlockTheNextPublications()
    {
        _project.Asset("a.world");
        var asset = Path.Combine(_project.Root, "a.world");
        File.SetAttributes(asset, FileAttributes.ReadOnly);
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        try
        {
            Publisher().Publish(request);
            Publisher().Publish(request);
            Publisher().Publish(request);

            Assert.False(Directory.Exists(output + ".previous"));
            Assert.Equal(FileAttributes.ReadOnly, File.GetAttributes(asset) & FileAttributes.ReadOnly);
        }
        finally
        {
            File.SetAttributes(asset, FileAttributes.Normal);
            foreach (var file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }
    }

    // A failed publication must not leave a work folder the next one cannot remove.
    [Fact]
    public void AReadOnlyAssetAndAnEffectThatDoesNotCompileDoNotBlockTheNextPublication()
    {
        _project.Asset("a.world");
        _project.Asset("Effects/Ripple.fx");
        var asset = Path.Combine(_project.Root, "a.world");
        File.SetAttributes(asset, FileAttributes.ReadOnly);
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        var broken = new GamePublisher(
            _ => new CompiledEffect(null, "Ripple.fx(3): syntax error"), FakeLauncher(null));
        var repaired = new GamePublisher(_ => new CompiledEffect([1], string.Empty), FakeLauncher(null));
        try
        {
            Assert.Throws<PublishException>(() => broken.Publish(request));

            Assert.False(Directory.Exists(output + ".work"));
            repaired.Publish(request);
        }
        finally
        {
            foreach (var file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories).Append(asset))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }
    }

    // A run that was stopped leaves its read-only copies behind.
    [Fact]
    public void AStoppedRunWithReadOnlyCopiesIsRemovedByTheNextPublication()
    {
        var output = Path.Combine(_folder, "out");
        var left = Directory.CreateDirectory(Path.Combine(output + ".work", "publication")).FullName;
        File.WriteAllText(Path.Combine(output + ".work", ".casaengine-publication-work"), string.Empty);
        var copy = Path.Combine(left, "a.world");
        File.WriteAllText(copy, "x");
        File.SetAttributes(copy, FileAttributes.ReadOnly);
        try
        {
            Publisher().Publish(new GamePublishRequest(_project.ProjectFile, output, Engine));

            Assert.False(Directory.Exists(output + ".work"));
        }
        finally
        {
            if (File.Exists(copy))
            {
                File.SetAttributes(copy, FileAttributes.Normal);
            }
        }
    }

    // The second one would remove the work folder of the first.
    [Fact]
    public void ASecondPublicationIntoTheSameOutputIsRefusedWhileOneRuns()
    {
        var output = Path.Combine(_folder, "out");
        var request = new GamePublishRequest(_project.ProjectFile, output, Engine);
        PublishException? second = null;
        var first = Publisher(afterLauncher: _ => second = Assert.Throws<PublishException>(() => Publisher().Publish(request)));

        first.Publish(request);

        Assert.Contains("already", second!.Message);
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

    // The compiler cannot map a path with an apostrophe: the work happens beside the output, under a name without it.
    [Fact]
    public void AnOutputWhoseNameHasAnApostropheIsPublished()
    {
        var output = Path.Combine(_folder, "Jeu d'été");
        var built = new List<string>();
        var publisher = new GamePublisher(publishLauncher: launcher =>
        {
            built.AddRange([launcher.WorkFolder, launcher.OutputFolder]);
            FakeLauncher(null)(launcher);
        });

        publisher.Publish(new GamePublishRequest(_project.ProjectFile, output, Engine));

        Assert.True(File.Exists(Path.Combine(output, "Sample.exe")));
        Assert.All(built, folder => Assert.DoesNotContain('\'', folder));
    }

    [Fact]
    public void AnOutputBelowAFolderWithAnApostropheIsRefusedAtOnce()
    {
        var output = Path.Combine(_folder, "Jeux d'été", "out");
        var publisher = new GamePublisher(publishLauncher: _ => Assert.Fail("The launcher was published."));

        var error = Assert.Throws<PublishException>(
            () => publisher.Publish(new GamePublishRequest(_project.ProjectFile, output, Engine)));

        Assert.Contains("apostrophe", error.Message);
        Assert.Contains("Jeux d'été", error.Message);
        Assert.False(Directory.Exists(Path.Combine(_folder, "Jeux d'été")));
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
        Action<string>? afterLauncher = null, Func<string, int, string, CancellationToken, int?>? startGame = null) => new(
        publishLauncher: FakeLauncher(afterLauncher),
        startGame: startGame);

    private static Action<LauncherPublication> FakeLauncher(Action<string>? afterLauncher) => launcher =>
    {
        Directory.CreateDirectory(launcher.OutputFolder);
        File.WriteAllText(Path.Combine(launcher.OutputFolder, launcher.GameName + ".exe"), "exe");
        File.WriteAllText(Path.Combine(launcher.OutputFolder, "library.pdb"), "symbols");
        // Any assembly stands for the engine: the check reads the names of its types.
        File.Copy(typeof(GamePublisherTests).Assembly.Location, Path.Combine(launcher.OutputFolder, "CasaEngine.dll"));
        File.WriteAllText(
            Path.Combine(launcher.OutputFolder, launcher.GameName + ".deps.json"), """{ "targets": {}, "libraries": {} }""");
        afterLauncher?.Invoke(launcher.OutputFolder);
    };
}
