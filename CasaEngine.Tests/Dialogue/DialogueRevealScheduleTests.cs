using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Tests.UI;
using MGUI.Core.UI.Text;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>The schedule of a typed dialogue line (ADR-0345), read through the real markup parser.</summary>
public sealed class DialogueRevealScheduleTests
{
    private const string ThirtyCharacters = "abcdefghijklmnopqrstuvwxyz0123";

    [Fact]
    public void AtASpeedOfZero_TheWholeLineIsVisibleAtOnce()
    {
        var schedule = Build(ThirtyCharacters, 0f);

        Assert.Equal(30, schedule.CharacterCount);
        Assert.Equal(0d, schedule.DurationSeconds);
        Assert.Equal(30, schedule.VisibleCharactersAt(0d));
    }

    [Fact]
    public void AtAConstantSpeed_TheCountFollowsTheTime()
    {
        var schedule = Build(ThirtyCharacters, 60f);

        Assert.Equal(0, schedule.VisibleCharactersAt(0d));
        Assert.Equal(15, schedule.VisibleCharactersAt(0.25d));
        Assert.Equal(30, schedule.VisibleCharactersAt(0.5d));
        Assert.Equal(0.5d, schedule.DurationSeconds, 9);
    }

    [Fact]
    public void ASpeedAttribute_TypesTheCharactersItCovers_AtItsOwnSpeed()
    {
        var schedule = Build("ab[speed=10]cde[/speed]fg", 60f);
        double ab = 2d / 60d;

        Assert.Equal(2, schedule.VisibleCharactersAt(ab));
        Assert.Equal(2, schedule.VisibleCharactersAt(ab + 0.099d));
        Assert.Equal(3, schedule.VisibleCharactersAt(ab + 0.1d));
        Assert.Equal(5, schedule.VisibleCharactersAt(ab + 0.3d));
        Assert.Equal(6, schedule.VisibleCharactersAt(ab + 0.3d + 1d / 60d));
        Assert.Equal(ab + 0.3d + 2d / 60d, schedule.DurationSeconds, 9);
    }

    [Theory]
    [InlineData("[speed=0]abc[/speed]", "'0'")]
    [InlineData("[speed=-2]abc[/speed]", "'-2'")]
    [InlineData("[speed=fast]abc[/speed]", "'fast'")]
    [InlineData("ab[pause=-1/]cd", "'-1'")]
    [InlineData("ab[pause=long/]cd", "'long'")]
    public void AnInvalidValue_RefusesTheLine_NamingTheAttributeAndItsValue(string raw, string value)
    {
        DialogueLine line = YarnLineTextParser.Parse(raw);

        var error = Assert.Throws<FormatException>(() => new DialogueRevealSchedule().Reset(line.Text, line.Attributes, 30f));

        Assert.Contains(raw.Contains("pause") ? "'pause'" : "'speed'", error.Message);
        Assert.Contains(value, error.Message);
    }

    [Fact]
    public void APause_HoldsTheRevealAtItsPosition()
    {
        var schedule = Build("ab[pause=0.5/]cd", 10f);

        Assert.Equal(2, schedule.VisibleCharactersAt(0.2d));
        Assert.Equal(2, schedule.VisibleCharactersAt(0.79d));
        Assert.Equal(3, schedule.VisibleCharactersAt(0.8d));
        Assert.Equal(4, schedule.VisibleCharactersAt(0.9d));
    }

    [Fact]
    public void LineBreaks_AreNotCounted_AndCostNoTime()
    {
        var schedule = Build("ab\r\ncd", 10f);

        Assert.Equal(4, schedule.CharacterCount);
        Assert.Equal(3, schedule.VisibleCharactersAt(0.3d));
        Assert.Equal(0.4d, schedule.DurationSeconds, 9);
    }

    [Fact]
    public void AnUnknownAttribute_IsIgnored()
    {
        var schedule = Build("ab[wave]cd[/wave]", 10f);

        Assert.Equal(4, schedule.VisibleCharactersAt(0.4d));
    }

    [Fact]
    public void AtASpeedOfZero_AnInvalidValueIsStillRefused()
    {
        DialogueLine line = YarnLineTextParser.Parse("[speed=0]abc[/speed]");

        Assert.Throws<FormatException>(() => new DialogueRevealSchedule().Reset(line.Text, line.Attributes, 0f));
        Assert.Throws<FormatException>(() => DialogueRevealSchedule.Validate(line));
        Assert.False(DialogueRevealSchedule.TryValidate(line.Text, line.Attributes, out string error));
        Assert.Contains("'speed'", error);
        Assert.True(DialogueRevealSchedule.TryValidate("abc", Array.Empty<DialogueMarkupAttribute>(), out string none));
        Assert.Null(none);
    }

    [Fact]
    public void Reading_AllocatesNothing()
    {
        var schedule = Build("ab[speed=10]cde[/speed]fg[pause=0.2/]hij", 30f);
        _ = schedule.VisibleCharactersAt(0.1d);

        long before = GC.GetAllocatedBytesForCurrentThread();
        int sum = 0;
        for (int i = 0; i < 200; i++)
        {
            sum += schedule.VisibleCharactersAt(i * 0.005d);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(sum > 0);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData("a\tb")]
    [InlineData("\t\t")]
    [InlineData("a\\[b")]
    [InlineData("a\\\\[b")]
    [InlineData("a\\\\\\[b")]
    [InlineData("a\\b\\")]
    [InlineData("x\\\\y")]
    [InlineData("ab\r\ncd\nef")]
    public void TheCharactersCounted_AreThoseTheTextBlockCounts(string text)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var runs = new FormattedTextRuns();
        Assert.True(new FormattedTextScanner().TryScan(text.AsSpan(), new MGTextRunConfig(false), desktop, runs));

        Assert.Equal(runs.TextLength, DialogueRevealSchedule.CountCharacters(text));
    }

    [Fact]
    public void ATab_IsTypedAsTheSpacesOfTheTextBlock()
    {
        var schedule = new DialogueRevealSchedule();
        schedule.Reset("a\tb", Array.Empty<DialogueMarkupAttribute>(), 10f);

        Assert.Equal(MGTextRun.TabSpacesCount, DialogueRevealSchedule.TabCharacters);
        Assert.Equal(6, schedule.CharacterCount);
        Assert.Equal(3, schedule.VisibleCharactersAt(0.3d));
        Assert.Equal(0.6d, schedule.DurationSeconds, 9);
    }

    [Fact]
    public void AnEscapedBracket_IsTypedAsTheOneCharacterTheTextBlockShows()
    {
        var schedule = new DialogueRevealSchedule();
        schedule.Reset("a\\[b", Array.Empty<DialogueMarkupAttribute>(), 10f);

        Assert.Equal(3, schedule.CharacterCount);
        Assert.Equal(2, schedule.VisibleCharactersAt(0.2d));
        Assert.Equal(0.3d, schedule.DurationSeconds, 9);
    }

    [Fact]
    public void APauseAtTheEnd_LengthensTheReveal()
    {
        var schedule = Build("abc[pause=1/]", 10f);

        Assert.Equal(3, schedule.VisibleCharactersAt(0.3d));
        Assert.Equal(1.3d, schedule.DurationSeconds, 9);
        Assert.False(schedule.IsCompleteAt(0.3d));
        Assert.False(schedule.IsCompleteAt(1.29d));
        Assert.True(schedule.IsCompleteAt(1.3d));
    }

    private static DialogueRevealSchedule Build(string raw, float charactersPerSecond)
    {
        DialogueLine line = YarnLineTextParser.Parse(raw);
        var schedule = new DialogueRevealSchedule();
        schedule.Reset(line.Text, line.Attributes, charactersPerSecond);
        return schedule;
    }
}
