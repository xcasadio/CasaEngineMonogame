using CasaEngine.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>A publication that is cancelled stops what it started and leaves the previous one.</summary>
public sealed class PublishCancellationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("casaengine-cancel-").FullName;

    public void Dispose()
    {
        // A process that was not stopped would still write here.
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void CancellingTheTrialStopsTheGameAndItsChildren()
    {
        // Stands for the game: its child writes a file after two seconds, unless the whole tree is stopped.
        var game = Path.Combine(_folder, "game.cmd");
        var written = Path.Combine(_folder, "still-alive.txt");
        File.WriteAllText(game, $"@cmd /c \"ping -n 3 127.0.0.1 >nul & echo alive> \"{written}\"\"\r\n");
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

        Assert.Throws<OperationCanceledException>(
            () => PublishChecks.StartGame(game, 30, Path.Combine(_folder, "log.txt"), cancellation.Token));
        Thread.Sleep(TimeSpan.FromSeconds(3));

        Assert.False(File.Exists(written));
    }

    [Fact]
    public void ACancelledPublicationLeavesNoWorkFolderAndThePreviousPublication()
    {
        using var project = new PublishProject();
        var output = Path.Combine(_folder, "out");
        Directory.CreateDirectory(Path.Combine(_folder, "engine"));
        using var cancellation = new CancellationTokenSource();
        var publisher = new GamePublisher(publishLauncher: launcher =>
        {
            Directory.CreateDirectory(launcher.OutputFolder);
            cancellation.Cancel();
        });

        Assert.Throws<OperationCanceledException>(() => publisher.Publish(
            new GamePublishRequest(project.ProjectFile, output, Path.Combine(_folder, "engine")),
            cancellation: cancellation.Token));

        Assert.False(Directory.Exists(output));
        Assert.False(Directory.Exists(output + ".work"));
    }

    [Fact]
    public void ARunningPublicationInTheBackgroundCanBeCancelled()
    {
        var publication = new BackgroundPublication((_, _, token) =>
        {
            token.WaitHandle.WaitOne(TimeSpan.FromSeconds(20));
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Not cancelled.");
        });
        publication.Start(new GamePublishRequest("project.json", "out", "engine"));

        publication.Cancel();

        string? error = null;
        Assert.True(SpinWait.SpinUntil(() => publication.TryTakeResult(out _, out error), TimeSpan.FromSeconds(10)));
        Assert.Equal("The publication was cancelled.", error);
        Assert.False(publication.IsRunning);
    }
}
