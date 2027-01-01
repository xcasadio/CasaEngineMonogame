using CasaEngine.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

public sealed class BackgroundPublicationTests
{
    private static readonly GamePublishRequest Request = new("project.json", "out", "engine");

    [Fact]
    public void UnsavedDocumentsAreNamedAndRefused()
    {
        var publication = new BackgroundPublication((_, _, _) => null!);

        var refusal = publication.Refusal(["World: Level 1", "Material: Stone"], isPlaying: false);

        Assert.Contains("World: Level 1", refusal, StringComparison.Ordinal);
        Assert.Contains("Material: Stone", refusal, StringComparison.Ordinal);
        Assert.Null(publication.Refusal([], isPlaying: false));
        Assert.NotNull(publication.Refusal([], isPlaying: true));
    }

    [Fact]
    public void ThePublicationRunsOnAnotherThreadAndGivesItsResultOnce()
    {
        using var release = new ManualResetEventSlim();
        var thread = 0;
        var publication = new BackgroundPublication((request, progress, _) =>
        {
            thread = Environment.CurrentManagedThreadId;
            progress("building");
            release.Wait(TimeSpan.FromSeconds(10));
            return new GamePublishReport(request.OutputFolder, null!, []);
        });

        publication.Start(Request);

        Assert.True(publication.IsRunning);
        Assert.NotNull(publication.Refusal([], isPlaying: false));
        Assert.False(publication.TryTakeResult(out _, out _));
        release.Set();
        var report = Wait(publication, out var error);
        Assert.Null(error);
        Assert.Equal("out", report!.OutputFolder);
        Assert.NotEqual(Environment.CurrentManagedThreadId, thread);
        Assert.True(publication.TryTakeMessage(out var message));
        Assert.Equal("building", message);
        Assert.False(publication.IsRunning);
        Assert.False(publication.TryTakeResult(out _, out _));
    }

    [Fact]
    public void AFailureIsGivenAsItsMessage()
    {
        var publication = new BackgroundPublication((_, _, _) => throw new PublishException("no SDK"));

        publication.Start(Request);

        Assert.Null(Wait(publication, out var error));
        Assert.Equal("no SDK", error);
    }

    private static GamePublishReport? Wait(BackgroundPublication publication, out string? error)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        GamePublishReport? report;
        while (!publication.TryTakeResult(out report, out error))
        {
            Assert.True(DateTime.UtcNow < deadline, "The publication did not end.");
            Thread.Sleep(5);
        }

        return report;
    }
}
