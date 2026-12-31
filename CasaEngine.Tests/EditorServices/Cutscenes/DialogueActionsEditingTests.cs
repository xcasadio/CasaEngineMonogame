using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Dialogue;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Dialogue.Assets;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// The format, the validation and the editor services of <c>ShowDialogue</c> and <c>CloseDialogue</c> (ADR-0569).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DialogueActionsEditingTests : IDisposable
{
    private const string DirectText =
        """{"type":"ShowDialogue","box":"left","text":"In [value=clock format=time/].","x":8,"y":-4,"width":140,"height":48,"accepts_input":false,"blocks_player":false,"characters_per_second":20.5}""";

    private const string AssetLine = """{"type":"ShowDialogue","box":"right","dialogue":"bridge","line":"line:hurry"}""";

    private readonly string _projectDirectory = Directory.CreateTempSubdirectory("dialogue-actions-").FullName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;

    public DialogueActionsEditingTests()
    {
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();
        Directory.Delete(_projectDirectory, recursive: true);
    }

    [Theory]
    [InlineData(DirectText)]
    [InlineData(AssetLine)]
    [InlineData("""{"type":"CloseDialogue","box":"left"}""")]
    public void AnAction_IsWrittenBackAsItWasRead_InAVersion2File(string json)
    {
        CutsceneAsset asset = Load(json);

        Assert.Empty(asset.Validate().Messages);
        JObject saved = Save(asset);
        Assert.Equal(json, saved["root_action"]!.ToString(Newtonsoft.Json.Formatting.None));
        Assert.Equal(2, (int)saved["version"]!);
        Assert.Empty(CutsceneEditSession.Load(saved).LoadLosses);
    }

    [Fact]
    public void ADirectText_IsReadWithEveryField()
    {
        var action = Assert.IsType<ShowDialogueCutsceneActionData>(Load(DirectText).RootAction);

        Assert.Equal("left", action.Box);
        Assert.Equal("In [value=clock format=time/].", action.Text);
        Assert.Equal((8, -4, 140, 48), (action.X, action.Y, action.Width, action.Height));
        Assert.False(action.AcceptsInput);
        Assert.False(action.BlocksPlayer);
        Assert.Equal(20.5f, action.CharactersPerSecond);
    }

    [Fact]
    public void TheDefaults_AreNotWritten_AndAFileThatSpellsThemOutLosesNothing()
    {
        CutsceneEditSession session = CutsceneEditSession.Load(Document("""{"type":"ShowDialogue","box":"a","text":"Hi","accepts_input":true,"blocks_player":true}"""));

        Assert.Empty(session.LoadLosses);
        Assert.Equal("""{"type":"ShowDialogue","box":"a","text":"Hi"}""", Save(session.Asset)["root_action"]!.ToString(Newtonsoft.Json.Formatting.None));
    }

    [Theory]
    [InlineData("""{"type":"ShowDialogue","text":"Hi"}""", "ShowDialogue.box is required.")]
    [InlineData("""{"type":"ShowDialogue","box":" ","text":"Hi"}""", "ShowDialogue.box must be a non-empty string")]
    [InlineData("""{"type":"CloseDialogue"}""", "CloseDialogue.box is required.")]
    [InlineData("""{"type":"ShowDialogue","box":"a"}""", "ShowDialogue has no line")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":7}""", "ShowDialogue.text must be a non-empty string")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi","dialogue":"bridge"}""", "ShowDialogue has a line given twice")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi","line":"line:hurry"}""", "ShowDialogue has a line given twice")]
    [InlineData("""{"type":"ShowDialogue","box":"a","dialogue":"bridge"}""", "ShowDialogue needs dialogue and line together: line is missing.")]
    [InlineData("""{"type":"ShowDialogue","box":"a","line":"line:hurry"}""", "ShowDialogue needs dialogue and line together: dialogue is missing.")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi","x":1,"y":2}""", "ShowDialogue needs x, y, width and height together")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi","x":1,"y":2,"width":0,"height":9}""", "ShowDialogue.width must be greater than zero, but is 0.")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi","x":1,"y":2,"width":9,"height":-3}""", "ShowDialogue.height must be greater than zero, but is -3.")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi","x":1.5,"y":2,"width":9,"height":3}""", "ShowDialogue.x must be an integer")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi","characters_per_second":-1}""", "ShowDialogue.characters_per_second must be a finite number")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi","accepts_input":"no"}""", "ShowDialogue.accepts_input must be true or false")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi [b]there"}""", "ShowDialogue: the markup of the line 'Hi [b]there' is invalid")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"Hi [speed=0]there[/speed]"}""", "ShowDialogue: Dialogue line \"Hi there\": the attribute 'speed' at 3 has the value '0'")]
    [InlineData("""{"type":"ShowDialogue","box":"a","text":"In [value=clock format=hours/]"}""", "ShowDialogue: Dialogue line")]
    public void AnInvalidAction_GivesOneError(string json, string expected)
    {
        CutsceneValidationMessage message = Assert.Single(Load(json).Validate().Messages);

        Assert.Equal(CutsceneValidationSeverity.Error, message.Severity);
        Assert.Equal("root_action", message.Path);
        Assert.StartsWith(expected, message.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void ASpeedThatIsNotFinite_IsRefused(float speed)
    {
        var action = new ShowDialogueCutsceneActionData { Box = "a", Text = "Hi", CharactersPerSecond = speed };

        Assert.False(new CutsceneAsset { RootAction = action }.Validate().IsValid);
    }

    [Fact]
    public void ALineOfAnAsset_IsCheckedInItsFile_ByTheDocument()
    {
        AddDialogue("bridge", ("line:hurry", "Hurry up!"), ("line:broken", "Hurry [pause=-1/]"));
        var files = new CutsceneDialogueFiles();
        string? ErrorOf(string dialogue, string line)
        {
            var root = new SequenceCutsceneActionData();
            root.Actions.Add(new ShowDialogueCutsceneActionData { Box = "a", Dialogue = dialogue, Line = line });
            CutsceneReadOnlyDocument document = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { RootAction = root }, null, files.Find);
            CutsceneValidationMessage? message = document.ValidationMessages.SingleOrDefault();
            Assert.True(message == null || message.Path == "root_action.actions[0]");
            return message?.Message;
        }

        Assert.Null(ErrorOf("bridge", "line:hurry"));
        Assert.Equal("ShowDialogue: dialogue 'bridge' has no line 'line:gone'.", ErrorOf("bridge", "line:gone"));
        Assert.Equal("ShowDialogue: dialogue 'tunnel' was not found.", ErrorOf("tunnel", "line:hurry"));
        Assert.Contains("'pause' at 6 has the value '-1'", ErrorOf("bridge", "line:broken"), StringComparison.Ordinal);
    }

    [Fact]
    public void ADialogueFile_IsFoundByNameOrId_WhateverElseHasItsName_AndIsReadAgainOnceWritten()
    {
        Guid id = AddDialogue("bridge", ("line:hurry", "Hurry up!"));
        AssetCatalog.AddInternal(new AssetInfo(Guid.NewGuid()) { Name = "bridge", FileName = "bridge.world" });
        var files = new CutsceneDialogueFiles();

        DialogueAsset? read = files.Find("bridge");
        Assert.Equal("Hurry up!", read!.LineTexts["line:hurry"]);
        Assert.Same(read, files.Find(id.ToString()));
        Assert.Null(files.Find("Bridge"));
        Assert.Null(files.Find(null));

        WriteDialogue("bridge", id, ("line:hurry", "Faster!"));
        File.SetLastWriteTimeUtc(Path.Combine(_projectDirectory, "bridge.dialogue"), DateTime.UtcNow.AddMinutes(1));
        Assert.Equal("Faster!", files.Find("bridge")!.LineTexts["line:hurry"]);

        File.Delete(Path.Combine(_projectDirectory, "bridge.dialogue"));
        Assert.Null(files.Find("bridge"));
    }

    [Fact]
    public void ALineThatWaits_IsABar_OfItsTypingWithItsSpeedsAndPauses_ThenOneSecond()
    {
        // 4 characters at 10 per second, 2 at 5, half a second of pause, 1 at 10, then one second.
        var show = new ShowDialogueCutsceneActionData { Box = "a", Text = "Wait[speed=5]..[/speed][pause=0.5/]!", CharactersPerSecond = 10f };
        var after = new EventCutsceneActionData { Name = "after" };

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(Sequence(show, after));

        CutsceneTimelineItem bar = ItemOf(layout, show);
        Assert.Equal(0.4 + 0.4 + 0.5 + 0.1 + 1.0, bar.DurationSeconds, 6);
        Assert.Equal((CutsceneTimelineItemShape.Bar, false), (bar.Shape, bar.IsEstimated));
        Assert.Equal("Screen", layout.Rows[bar.RowIndex].Label);
        Assert.Equal(bar.DurationSeconds, ItemOf(layout, after).StartSeconds, 6);
    }

    [Fact]
    public void ALineThatDoesNotWait_AndAClosedBox_AreMarkers()
    {
        var show = new ShowDialogueCutsceneActionData { Box = "a", Text = "Now", CharactersPerSecond = 1f, AcceptsInput = false };
        var close = new CloseDialogueCutsceneActionData { Box = "a" };

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(Sequence(show, new WaitCutsceneActionData { Seconds = 2f }, close));

        Assert.Equal((CutsceneTimelineItemShape.Marker, 0d), (ItemOf(layout, show).Shape, ItemOf(layout, show).StartSeconds));
        Assert.Equal((CutsceneTimelineItemShape.Marker, 2d), (ItemOf(layout, close).Shape, ItemOf(layout, close).StartSeconds));
        Assert.Equal("Screen", layout.Rows[ItemOf(layout, close).RowIndex].Label);
    }

    [Fact]
    public void ABar_TakesTheLineOfTheAssetAndTheSpeedOfTheWorld_AndIsEstimatedWithoutItsLine()
    {
        AddDialogue("bridge", ("line:hurry", "Hurry"));
        var known = new ShowDialogueCutsceneActionData { Box = "a", Dialogue = "bridge", Line = "line:hurry" };
        var unknown = new ShowDialogueCutsceneActionData { Box = "a", Dialogue = "bridge", Line = "line:gone" };
        var timing = new CutsceneDialogueTiming(new CutsceneDialogueFiles().Find, 2f);

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(Sequence(known, unknown), null, null, null, null, null, 0, timing);

        Assert.Equal((3.5d, false), (ItemOf(layout, known).DurationSeconds, ItemOf(layout, known).IsEstimated));
        Assert.Equal((1d, true), (ItemOf(layout, unknown).DurationSeconds, ItemOf(layout, unknown).IsEstimated));
    }

    [Fact]
    public void AnEndlessRepeat_WhoseLapCanOnlyOpenABoxThatDoesNotWait_IsRefused_AndNotOneThatWaits()
    {
        static bool IsValid(bool waits)
        {
            var choice = new RandomChoiceCutsceneActionData();
            choice.Actions.Add(new ShowDialogueCutsceneActionData { Box = "a", Text = "Hi", AcceptsInput = waits });
            var repeat = new RepeatCutsceneActionData { Count = 0 };
            repeat.Actions.Add(choice);
            return new CutsceneAsset { RootAction = repeat }.Validate().IsValid;
        }

        Assert.True(IsValid(waits: true));
        Assert.False(IsValid(waits: false));
    }

    [Fact]
    public void TheSummary_NamesTheBoxAndItsLine()
    {
        Assert.Equal("ShowDialogue  left: One two, no wait", CutsceneActionSummary.Describe(new ShowDialogueCutsceneActionData { Box = "left", Text = "One\ntwo", AcceptsInput = false }));
        Assert.Equal("ShowDialogue  right: bridge / line:hurry", CutsceneActionSummary.Describe(Load(AssetLine).RootAction));
        Assert.Equal("CloseDialogue  left", CutsceneActionSummary.Describe(new CloseDialogueCutsceneActionData { Box = "left" }));
    }

    [Fact]
    public void TheReadOnlyDocument_ShowsWhatTheFileGives()
    {
        static string[] Names(CutsceneAsset asset) => CutsceneReadOnlyDocumentBuilder.Build(asset).RootAction!.Properties.Select(property => property.Name).ToArray();

        Assert.Equal(["box", "text", "x", "y", "width", "height", "accepts_input", "blocks_player", "characters_per_second"], Names(Load(DirectText)));
        Assert.Equal(["box", "dialogue", "line", "accepts_input", "blocks_player"], Names(Load(AssetLine)));
        Assert.Equal(["box"], Names(Load("""{"type":"CloseDialogue","box":"left"}""")));
    }

    private Guid AddDialogue(string name, params (string Id, string Text)[] lines)
    {
        var id = Guid.NewGuid();
        WriteDialogue(name, id, lines);
        AssetCatalog.AddInternal(new AssetInfo(id) { Name = name, FileName = name + ".dialogue" });
        return id;
    }

    private void WriteDialogue(string name, Guid id, params (string Id, string Text)[] lines)
    {
        DialogueAsset asset = DialogueAsset.FromCompiledProgram(name, "Start", [], lines.ToDictionary(line => line.Id, line => line.Text));
        var node = new JObject();
        DialogueAssetJsonWriter.Save(asset, node);
        node["id"] = id.ToString();
        File.WriteAllText(Path.Combine(_projectDirectory, name + ".dialogue"), node.ToString());
    }

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static CutsceneTimelineItem ItemOf(CutsceneTimelineLayout layout, CutsceneActionData action)
        => layout.Items.Single(item => ReferenceEquals(item.Action, action));

    private static JObject Document(string rootAction) => new()
    {
        ["id"] = Guid.NewGuid().ToString(),
        ["name"] = "Talk",
        ["type"] = "CutsceneAsset",
        ["version"] = 2,
        ["schema_version"] = 2,
        ["root_action"] = JObject.Parse(rootAction),
    };

    private static CutsceneAsset Load(string rootAction)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, Document(rootAction));
        return asset;
    }

    private static JObject Save(CutsceneAsset asset)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(asset, node);
        return node;
    }
}
