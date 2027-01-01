using CasaEngine.Core.Logging;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Text;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>
/// The live values of a dialogue box (ADR-0569, <see cref="DialogueScreen.Values"/>), on a headless desktop with a proportional
/// font whose 1 is narrow and whose widths are not whole.
/// </summary>
// The log is shared by every test: these classes read its warnings, so they run alone.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DialogueScreenValuesTests : IDisposable
{
    private readonly DialogueService _service = new();
    private readonly CapturingLogger _log = new();
    private MGDesktop _desktop;
    private HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private int _elapsedMs;

    public DialogueScreenValuesTests() => Logs.AddLogger(_log);

    public void Dispose() => Logs.RemoveLogger(_log);

    [Fact]
    public void AValue_IsShown_AndReadAgainAtEachUpdate()
    {
        var screen = Open();
        screen.Values.Set("clock", 125.9);
        Show(screen, "Hurry, [value=clock format=time/] left.");
        Assert.Equal("Hurry, 02:05 left.", ShownText(screen));

        screen.Values.Set("clock", 124.9);
        Update(screen);

        Assert.Equal("Hurry, 02:04 left.", ShownText(screen));
    }

    [Theory]
    [InlineData("Only [value=v digits=2/], then the box goes on with a few more words", 0, 99, 1)]
    [InlineData("Only [value=v digits=2/], then the box goes on with a few more words", -9, 9, 1)]
    [InlineData("Left:[value=v format=time/] and [value=v format=time/]. Go on now", 0, 5999, 61)]
    public void EveryValueThatFits_KeepsTheBox_ItsLines_AndWhatFollows_AtEveryWidth(string text, int first, int last, int step)
    {
        for (int width = 110; width <= 260; width += 3)
        {
            var screen = Open(new Rectangle(8, 8, width, 60));
            screen.Values.Set("v", first);
            Show(screen, text);
            string layout = DescribeLayout(screen);
            Assert.Contains("<", layout);
            Point size = new(screen.WindowForTests.WindowWidth, screen.WindowForTests.WindowHeight);

            for (int value = first; value <= last; value += step)
            {
                screen.Values.Set("v", value);
                Update(screen);

                Assert.Equal(layout, DescribeLayout(screen));
            }

            Frame(screen);
            Assert.Equal(layout, DescribeLayout(screen));
            Assert.Equal(size, new Point(screen.WindowForTests.WindowWidth, screen.WindowForTests.WindowHeight));
        }

        Assert.Empty(_log.Warnings.Where(static x => x.Contains("value")));
    }

    [Fact]
    public void ACountdownWhileTyping_NeitherRestartsNorMovesTheReveal()
    {
        var screen = Open(charactersPerSecond: 10f);
        screen.Values.Set("n", 10);
        Show(screen, "ab[value=n digits=2/]cdefgh", frames: 0);

        for (int tenth = 1; tenth <= 8; tenth++)
        {
            screen.Values.Set("n", 10 - tenth);
            Update(screen, 100);
            Assert.Equal(tenth, screen.VisibleCharacterLimitForTests);
        }

        Update(screen, 100);
        Assert.False(screen.IsRevealing);
        Assert.Equal("ab2cdefgh", ShownText(screen));
    }

    [Fact]
    public void AValueWiderThanItsRoom_IsShownWhole_TheRoomGrowsAndNeverShrinks_WithOneWarning()
    {
        var screen = Open();
        screen.Values.Set("n", 99);
        Show(screen, "Now [value=n digits=2/] charges");
        int room = Block(screen).BlockWidth;

        screen.Values.Set("n", 100);
        Update(screen);
        int grown = Block(screen).BlockWidth;
        Assert.Equal("Now 100 charges", ShownText(screen));
        Assert.True(grown > room);

        screen.Values.Set("n", 5);
        Update(screen);
        screen.Values.Set("n", 200);
        Update(screen);
        screen.Values.Set("n", 1000);
        Update(screen);

        Assert.Equal("Now 1000 charges", ShownText(screen));
        Assert.True(Block(screen).BlockWidth > grown);
        Assert.Single(_log.Warnings, static x => x.Contains("'n'") && x.Contains("digits=2"));
    }

    [Fact]
    public void WithoutDigits_ANumberKeepsTheRoomOfItsFirstValue_AndGrowsWithoutAWarning()
    {
        var screen = Open();
        screen.Values.Set("n", 111);
        Show(screen, "Now [value=n/] charges");
        string layout = DescribeLayout(screen);

        // 888 is wider than 111 in this font, and takes the same room.
        screen.Values.Set("n", 888);
        Update(screen);
        Assert.Equal(layout, DescribeLayout(screen));
        screen.Values.Set("n", 7);
        Update(screen);
        Assert.Equal(layout, DescribeLayout(screen));

        screen.Values.Set("n", 8888);
        Update(screen);
        Assert.Equal("Now 8888 charges", ShownText(screen));
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public void ALineTooHighOnceItsValueHasGrown_MakesTheBoxGrow()
    {
        var screen = Open(new Rectangle(8, 8, 120, 40));
        screen.Values.Set("n", 1);
        Show(screen, "Now [value=n/]");
        int height = screen.WindowForTests.WindowHeight;

        screen.Values.Set("n", 1e15);
        Update(screen);

        Assert.True(screen.WindowForTests.WindowHeight > height);
        Assert.Equal(2, LineText(screen).Lines.Count);
    }

    [Fact]
    public void AnUnknownName_ShowsIt_WithOneWarning_UntilItHasAValue()
    {
        var screen = Open();
        Show(screen, "[value=\"a[b]\"/] then [value=\"a[b]\"/]");
        Update(screen);
        Assert.Equal("a[b] then a[b]", ShownText(screen));
        Assert.Single(_log.Warnings, static x => x.Contains("'a[b]'"));

        screen.Values.Set("a[b]", 3);
        Update(screen);
        Assert.Equal("3 then 3", ShownText(screen));

        screen.Values.Remove("a[b]");
        Update(screen);
        Assert.Equal("a[b] then a[b]", ShownText(screen));
        Assert.Single(_log.Warnings);
    }

    [Fact]
    public void AValueSetRightAfterItsLine_WarnsNothing()
    {
        var screen = Open();
        _service.ShowLine(YarnLineTextParser.Parse("Now [value=n/]"));
        screen.Values.Set("n", 12);
        Update(screen);

        Assert.Equal("Now 12", ShownText(screen));
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public void AValueWithTheSameText_IsNotLaidOutAgain_AndAllocatesNothing()
    {
        var screen = Open();
        screen.Values.Set("clock", 9.8);
        screen.Values.Set("n", 4.4);
        Show(screen, "Hurry, [value=clock format=time/] left and [value=n/]");
        Assert.Equal("Hurry, 00:09 left and 4", ShownText(screen));
        MGTextBlock text = LineText(screen);
        var lines = text.Lines;
        var frame = new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16));

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            screen.Values.Set("clock", 9.8 - i * 0.005);
            screen.Values.Set("n", 4.4 - i * 0.005);
            screen.Update(frame);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Same(lines, text.Lines);
    }

    [Fact]
    public void ALineOfValues_ChangesOnlyWithTheTextItShows()
    {
        MGTextBlock block = LineText(Open());
        var values = new DialogueValues();
        values.Set("clock", 125.9);
        values.Set("n", 4.4);
        var line = new DialogueValueLine();
        DialogueLine parsed = YarnLineTextParser.Parse("[value=clock format=time/] and [value=n/]");
        line.Reset(string.Empty, parsed.Text, parsed.Attributes, block);

        Assert.True(line.Refresh(values, warns: true, out bool isRoomChanged));
        Assert.True(isRoomChanged);
        Assert.False(line.Refresh(values, warns: true, out _));

        values.Set("clock", 125.2);
        values.Set("n", 4.1);
        Assert.False(line.Refresh(values, warns: true, out _));

        values.Set("n", 5);
        Assert.True(line.Refresh(values, warns: true, out isRoomChanged));
        Assert.False(isRoomChanged);
    }

    [Fact]
    public void ANewLine_AndTheSpeaker_AreShownWithTheirOwnValues()
    {
        var screen = Open();
        screen.Values.Set("n", 3);
        _service.ShowLine(YarnLineTextParser.Parse("Bob: I have [value=n/]"));
        Update(screen);
        Assert.Equal("BobI have 3", ShownText(screen));

        _service.ShowLine(new DialogueLine("Nothing left."));
        Update(screen);
        screen.Values.Set("n", 4);
        Update(screen);
        Assert.Equal("Nothing left.", screen.LineTextForTests);
    }

    [Fact]
    public void TheOtherTagsOfTheLine_KeepTheirPlaceAroundAValue()
    {
        var screen = Open();
        screen.Values.Set("n", 3);

        Show(screen, "a[value=n/][space=8/]b[space=9/][value=n/]c");
        Assert.Matches(@"^a\[block=\d+\]3\[/block\]\[space=8\]b\[space=9\]\[block=\d+\]3\[/block\]c$", screen.LineTextForTests);

        // A backslash before the block would escape it.
        var value = new DialogueMarkupAttribute("value", 3, 0, new Dictionary<string, object> { ["value"] = "n" });
        _service.ShowLine(new DialogueLine("a\\\\b", string.Empty, new[] { value }));
        Update(screen);
        Assert.Equal("a\\\\3b", ShownText(screen));
    }

    [Fact]
    public void TwoBoxes_MayShareTheirValues_AndNoneIsRefused()
    {
        var values = new DialogueValues();
        var screen = Open();
        screen.Values = values;
        values.Set("n", 8);
        Show(screen, "[value=n/]");
        Assert.Equal("8", ShownText(screen));

        Assert.Throws<ArgumentNullException>(() => screen.Values = null);
    }

    [Fact]
    public void TheReveal_CountsAValueAsOneCharacter_WhereItIs()
    {
        var schedule = new DialogueRevealSchedule();

        DialogueLine line = YarnLineTextParser.Parse("ab[value=n/][pause=1/]cd[pause=2/][value=n/]");
        schedule.Reset(line.Text, line.Attributes, 10f);

        Assert.Equal(6, schedule.CharacterCount);
        Assert.Equal(2, schedule.VisibleCharactersAt(0.25));
        Assert.Equal(3, schedule.VisibleCharactersAt(0.35));
        Assert.Equal(3, schedule.VisibleCharactersAt(1.35));
        Assert.Equal(5, schedule.VisibleCharactersAt(3.55));
        Assert.Equal(6, schedule.VisibleCharactersAt(3.65));
        Assert.Equal(3.6, schedule.DurationSeconds, 6);

        // Alone, and inside a local speed
        line = YarnLineTextParser.Parse("[value=n/]");
        schedule.Reset(line.Text, line.Attributes, 10f);
        Assert.Equal(0, schedule.VisibleCharactersAt(0.05));
        Assert.Equal(0.1, schedule.DurationSeconds, 6);
        line = YarnLineTextParser.Parse("a[speed=2]b[value=n/]c[/speed]");
        schedule.Reset(line.Text, line.Attributes, 10f);
        Assert.Equal(1.6, schedule.DurationSeconds, 6);
    }

    [Theory]
    [InlineData("[b]Ana")]
    [InlineData("Ana [the guide]")]
    [InlineData("a\\[i]b")]
    [InlineData("Ana\\")]
    public void ASpeakerName_IsShownAsWritten_AndCountedAsShown(string name)
    {
        var screen = Open(charactersPerSecond: 60f);

        _service.ShowLine(new DialogueLine("Hello there, my friend.", name));

        Assert.Equal(name.Length, screen.VisibleCharacterLimitForTests);
        Frame(screen);
        Assert.StartsWith(name, ShownText(screen));
    }

    private DialogueScreen Open(Rectangle? placement = null, float charactersPerSecond = 0f)
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(640, 480);
        _runtime.TextEngine = new ProportionalTextEngine();
        var screen = new DialogueScreen(_service, static () => { }) { ShowCloseButton = false, Placement = placement, CharactersPerSecond = charactersPerSecond };
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        screen.Show();
        return screen;
    }

    private void Show(DialogueScreen screen, string text, int frames = 3)
    {
        _service.ShowLine(YarnLineTextParser.Parse(text));
        for (int i = 0; i < frames; i++)
        {
            Frame(screen);
        }
    }

    private void Frame(DialogueScreen screen)
    {
        _elapsedMs += 16;
        HeadlessUiTestHarness.AdvanceFrame(_runtime, _desktop, _elapsedMs);
        Update(screen);
    }

    private static void Update(DialogueScreen screen, int milliseconds = 16)
        => screen.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(milliseconds)));

    private static MGTextBlock LineText(DialogueScreen screen)
    {
        Assert.True(screen.WindowForTests.TryGetElementByName("lblLine", out MGElement element));
        return Assert.IsType<MGTextBlock>(element);
    }

    private static string ShownText(DialogueScreen screen) => string.Concat(LineText(screen).Runs.OfType<MGTextRunText>().Select(static x => x.Text));

    private static MGTextRunText Block(DialogueScreen screen) => LineText(screen).Runs.OfType<MGTextRunText>().Single(static x => x.IsBlock);

    // Everything the lines show but the values themselves, whose room is given: the same description, the same places.
    private static string DescribeLayout(DialogueScreen screen)
    {
        MGTextBlock block = LineText(screen);
        return string.Join('\n', block.Lines.Select(line =>
        {
            foreach (MGTextRunText run in line.Runs.OfType<MGTextRunText>().Where(static x => x.IsBlock))
            {
                Assert.True(block.MeasureText(run.Text, false, false).X <= run.BlockWidth, $"\"{run.Text}\" is wider than {run.BlockWidth}");
            }

            return $"{line.LineWidth}: " + string.Join('|', line.Runs.Cast<MGTextRunText>().Select(static x => x.IsBlock ? $"<{x.BlockWidth}>" : x.Text));
        }));
    }

    /// <summary>Widths that are not whole, a 1 half as wide as an 8, a wide minus sign.</summary>
    private sealed class ProportionalTextEngine : ITextMeasurementEngine
    {
        public ResolvedFont ResolveFont(FontSpec spec)
            => new(string.IsNullOrWhiteSpace(spec.Family) ? FontSpec.Normal("Test", 16) : spec, 16, 1f, 1f, 16f, 4.3f, Vector2.Zero, false, new object());

        public Vector2 MeasureText(ResolvedFont font, string text)
        {
            float width = 0f;
            foreach (char c in text ?? string.Empty)
            {
                width += WidthOf(c);
            }

            return new Vector2(width, 16f);
        }

        public GlyphMetrics MeasureGlyph(ResolvedFont font, char character) => new(0f, WidthOf(character), 0f, 16f);

        public float GetLineHeight(ResolvedFont font) => 16f;

        public float GetSpaceWidth(ResolvedFont font) => 4.3f;

        public void InvalidateCache()
        {
        }

        private static float WidthOf(char c) => c switch
        {
            ' ' => 4.3f,
            '1' => 4.1f,
            '-' => 9.7f,
            >= '0' and <= '9' => 7.3f + (c - '0') * 0.11f,
            _ => 6.1f + c % 5 * 0.37f,
        };
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
