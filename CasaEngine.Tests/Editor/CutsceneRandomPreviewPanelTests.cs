using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Cutscenes;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.EditorServices.Cutscenes;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The random draws of the preview through the cutscene document (ADR-0544): the buttons of the playback bar of its timeline
/// (ADR-0550), an edit while it plays, a resize of a varying wait and the status line, on a panel with a preview session, a
/// timeline and no graphics device.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneRandomPreviewPanelTests : IDisposable
{
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "random-preview";
    private const string PastFirstLap = "The loop goes on with other draws: the timeline shows its first lap.";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);
    private static readonly GameTime Frame = new(TimeSpan.Zero, TimeSpan.FromSeconds(CutscenePreviewTransport.StepSeconds));

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly CutsceneAssetInspectorPanel _document;
    private readonly CutsceneTimelinePanel _timeline;
    private readonly MGTextBlock _statusLine;
    private readonly WaitCutsceneActionData _wait;

    /// <summary>Opens an endless loop over one wait that lasts from 0.2 to 1.2 s.</summary>
    public CutsceneRandomPreviewPanelTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-random-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectDirectory);
        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();

        string path = Path.Combine(_projectDirectory, "Random.cutscene");
        File.WriteAllText(path, new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Random",
            ["type"] = "CutsceneAsset",
            ["version"] = 2,
            ["schema_version"] = 2,
            ["root_action"] = new JObject
            {
                ["type"] = "Repeat",
                ["count"] = 0,
                ["actions"] = new JArray(new JObject { ["type"] = "Wait", ["seconds"] = 0.2, ["random_extra_seconds"] = 1 }),
            },
        }.ToString());
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(path, out var session));
        _wait = (WaitCutsceneActionData)((RepeatCutsceneActionData)session!.Asset.RootAction!).Actions[0];

        var harness = ContentBrowserViewTestHarness.Create(900, 400);
        _timeline = new CutsceneTimelinePanel(harness.Window);
        harness.Window.SetContent(_timeline.CreateContent());
        _document = new CutsceneAssetInspectorPanel(harness.Window, null!, CutscenePreviewRandomSeedTests.CreateRuntime(), null!);
        _document.SetHistoryContextId(ContextId);
        EditorHistoryService.Current.SetActiveContext(Context);

        // The document builds its status line with its viewport, which needs a graphics device.
        _statusLine = new MGTextBlock(harness.Window, string.Empty);
        typeof(CutsceneAssetInspectorPanel)
            .GetField("_previewStatusText", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_document, _statusLine);

        _document.LoadAsset(session, path);
        _timeline.SetEditorPanel(_document);
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        _timeline.Update();
        Assert.Equal(0, _document.Preview!.RandomSeed);
    }

    public void Dispose()
    {
        _document.Dispose();
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();
        Directory.Delete(_projectDirectory, recursive: true);
    }

    /// <summary>Clicks <c>Play</c> or <c>Restart</c> where the user finds it: on the playback bar of the timeline.</summary>
    private void Click(string label)
    {
        var bar = _timeline.Bar!;
        var button = label == "Play"
            ? bar.PlayButton
            : bar.Extras.Children.OfType<MGButton>().Single(child => child.Content is MGTextBlock text && text.Text == label);
        button.Command(button);
        Assert.Equal(CutscenePreviewStatus.Playing, _document.PreviewStatus);
        _timeline.Update();
    }

    /// <summary>One frame of the editor: the document first, then the timeline.</summary>
    private void Advance()
    {
        _document.Update(Frame);
        _timeline.Update();
    }

    /// <summary>The length of the bar of the wait, as the timeline shows it.</summary>
    private double BarSeconds()
        => _timeline.Timeline!.Model!.Items.Single(item => ReferenceEquals(((CutsceneTimelineItemInfo)item.Source!).Item.Action, _wait)).Duration;

    [Fact]
    public void TheRestartButton_DrawsAgain_AndThePlayButtonDoesNot()
    {
        double firstBar = BarSeconds();

        Click("Play");
        Assert.Equal(0, _document.Preview!.RandomSeed);
        Assert.Equal(firstBar, BarSeconds());

        Click("Restart");
        Assert.Equal(1, _document.Preview.RandomSeed);
        Assert.NotEqual(firstBar, BarSeconds());
        Click("Restart");
        Assert.Equal(2, _document.Preview.RandomSeed);
    }

    [Fact]
    public void TheRestartButton_HasTheHeightOfThePlayButton_AndSaysThatItDrawsAgain()
    {
        var button = _timeline.Bar!.Extras.Children.OfType<MGButton>().Single(child => child.Content is MGTextBlock { Text: "Restart" });

        Assert.Equal(_timeline.Bar.PlayButton.ActualLayoutBounds.Height, button.ActualLayoutBounds.Height);
        var toolTip = Assert.IsType<MGTextBlock>(button.ToolTip?.Content);
        Assert.Contains("new random draws", toolTip.Text);
    }

    [Fact]
    public void AnEditWhileThePreviewPlays_PlaysAgainWithTheSameDraws()
    {
        Click("Restart");
        int launches = _document.Preview!.LaunchCount;

        Assert.Null(_document.ResizeActionTo(_wait, BarSeconds() + 0.5));

        Assert.Equal(launches + 1, _document.Preview.LaunchCount);
        Assert.Equal(CutscenePreviewStatus.Playing, _document.PreviewStatus);
        Assert.Equal(1, _document.Preview.RandomSeed);
    }

    /// <summary>With the first draws, the ones a layout built without a seed also shows: only the conversion of the bar is checked.</summary>
    [Fact]
    public void ResizingAVaryingWait_ChangesItsSecondsByWhatTheBarGained()
    {
        double bar = BarSeconds();
        Assert.InRange(bar, 0.25, 1.2);

        Assert.Null(_document.ResizeActionTo(_wait, bar + 0.5));

        Assert.Equal(0.7f, _wait.Seconds, 3);
        Assert.Equal(1f, _wait.RandomExtraSeconds);
    }

    [Fact]
    public void AfterARestart_ResizingAVaryingWait_StartsFromTheBarTheTimelineShows()
    {
        double firstBar = BarSeconds();
        Click("Restart");
        double bar = BarSeconds();
        Assert.True(Math.Abs(bar - firstBar) > 0.05, $"{firstBar} {bar}");

        Assert.Null(_document.ResizeActionTo(_wait, bar + 0.5));

        Assert.Equal(0.7f, _wait.Seconds, 3);
    }

    [Fact]
    public void TheStatusLine_SaysThatTheTimelineShowsTheFirstLap_WhileThePlayIsPastIt()
    {
        double lap = BarSeconds();
        Click("Play");
        Advance();
        Advance();
        Assert.DoesNotContain(PastFirstLap, _statusLine.Text);

        while (_document.Preview!.ElapsedSeconds < lap + 0.1)
        {
            Advance();
        }

        Assert.Equal(CutscenePreviewStatus.Playing, _document.PreviewStatus);
        Assert.Contains(PastFirstLap, _statusLine.Text);

        // A new play is in its first lap again.
        Click("Restart");
        Advance();
        Advance();
        Assert.DoesNotContain(PastFirstLap, _statusLine.Text);
    }
}
