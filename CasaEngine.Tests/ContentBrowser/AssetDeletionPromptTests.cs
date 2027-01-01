using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.Dependencies;
using CasaEngine.Tests.EditorServices.Dependencies;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>The deletion question while its search is still running, and once it has ended.</summary>
public sealed class AssetDeletionPromptTests : IDisposable
{
    private const string Question = "Delete 'hero'?";
    private readonly DependencyProject _project = new();
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(640, 480);
    private readonly TaskCompletionSource<AssetDependencyGraph> _search = new();
    private readonly EditorMessageBoxes _messageBoxes;
    private readonly AssetDeletionPrompt _prompt;
    private int _deletions;
    private int _clock;

    public AssetDeletionPromptTests()
    {
        var hero = _project.Asset("Sprites/hero.sprite");
        _project.Asset("Animations/walk.anim2d", $"{{ \"sprite\": \"{hero.Id}\" }}");
        _messageBoxes = new EditorMessageBoxes(_harness.Desktop);
        _prompt = new AssetDeletionPrompt(_messageBoxes);
    }

    public void Dispose() => _project.Dispose();

    [Fact]
    public void WhileTheSearchRuns_TheWaitIsShown_AndNothingIsDeleted()
    {
        Ask();

        Assert.False(_search.Task.IsCompleted);
        var text = OpenText();
        Assert.Contains(Question, text);
        Assert.Contains("Looking for the files that use it", text);
        Assert.Equal(0, _deletions);
    }

    [Theory]
    [InlineData("Yes", 1)]
    [InlineData("No", 0)]
    public void TheQuestionCanBeAnswered_BeforeTheSearchEnds(string button, int deletions)
    {
        Ask();

        Press(button);

        Assert.Equal(deletions, _deletions);
        Assert.False(_messageBoxes.HasPendingOrOpen);
        // The late result is dropped.
        _search.SetResult(_project.Compute());
        _prompt.Update();
        Assert.False(_messageBoxes.HasPendingOrOpen);
    }

    [Fact]
    public void WhenTheSearchEnds_TheOpenQuestionNamesTheUsers()
    {
        Ask();
        OpenText();

        _search.SetResult(_project.Compute());
        _prompt.Update();

        var text = OpenText();
        Assert.Contains("Animations/walk.anim2d", text);
        Assert.DoesNotContain("Looking for", text);
        Press("Yes");
        Assert.Equal(1, _deletions);
    }

    [Fact]
    public void ASearchThatFails_IsSaid_AndTheDeletionStaysPossible()
    {
        Ask();
        OpenText();

        _search.SetException(new IOException("disk gone"));
        _prompt.Update();

        Assert.Contains("could not be searched: disk gone", OpenText());
        Press("Yes");
        Assert.Equal(1, _deletions);
    }

    private void Ask() => _prompt.Ask(
        "Content Browser", Question, _search.Task, _project.Root, [Path.Combine(_project.Root, "Sprites", "hero.sprite")], [],
        () => _deletions++);

    private MGElement Open()
    {
        for (int frame = 0; frame < 3; frame++)
        {
            _harness.AdvanceFrame(_clock += 16);
        }

        return Assert.IsType<MGOverlay>(_harness.Desktop.OverlayHost.ActiveOverlay);
    }

    private string OpenText()
        => string.Join("\n", Open().TraverseVisualTree<MGTextBlock>().Select(block => block.Text));

    private void Press(string label)
    {
        MGButton button = Open().TraverseVisualTree<MGButton>()
            .Single(candidate => candidate.TraverseVisualTree<MGTextBlock>().Any(block => block.Text == label));
        _clock = _harness.Click(_clock + 16, button.ActualLayoutBounds.Center);
        _harness.AdvanceFrame(_clock += 16);
    }
}
