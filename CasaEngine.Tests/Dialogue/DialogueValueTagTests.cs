using System.Globalization;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Tests.UI;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>The live value of a line (ADR-0569): how Yarn markup gives it, how it is written, what is refused.</summary>
public sealed class DialogueValueTagTests
{
    // ---- The place of the tag in the line ----

    [Theory]
    [InlineData("Left [value=charges/] charges", "Left  charges", 5)]
    [InlineData("[value=charges/] charges left", " charges left", 0)]
    [InlineData("Left - [value=charges/].", "Left - .", 7)]
    [InlineData("Left - [value=charges/] , yes", "Left -  , yes", 7)]
    [InlineData("Left[value=charges/] charges", "Left charges", 4)]
    [InlineData("Left [value = charges /] charges", "Left  charges", 5)]
    [InlineData("Left [ value=charges digits=2 /] charges", "Left  charges", 5)]
    [InlineData("Left [value=\"a/]b\"/] charges", "Left  charges", 5)]
    public void TheSpacesAroundAValue_AreKept(string raw, string text, int position)
    {
        DialogueLine line = YarnLineTextParser.Parse(raw);

        Assert.Equal(text, line.Text);
        DialogueMarkupAttribute attribute = Assert.Single(line.Attributes);
        Assert.Equal("value", attribute.Name);
        Assert.Equal(position, attribute.Position);
        Assert.Equal(0, attribute.Length);
    }

    [Fact]
    public void TheTagsWrittenAfterAValue_StayWhereTheyAre()
    {
        DialogueLine line = YarnLineTextParser.Parse("Left [value=clock format=time/] and [speed=5]slow[/speed] end[pause=0.5/].");

        Assert.Equal("Left  and slow end.", line.Text);
        DialogueMarkupAttribute speed = Assert.Single(line.Attributes, static a => a.Name == "speed");
        Assert.Equal(line.Text.IndexOf("slow", StringComparison.Ordinal), speed.Position);
        Assert.Equal(4, speed.Length);
        DialogueMarkupAttribute pause = Assert.Single(line.Attributes, static a => a.Name == "pause");
        Assert.Equal(line.Text.Length - 1, pause.Position);
    }

    [Fact]
    public void SeveralValues_KeepTheirSpaces_AfterASpeaker()
    {
        DialogueLine line = YarnLineTextParser.Parse("Guard: [value=a/] of [value=b/] left");

        Assert.Equal("Guard", line.Speaker);
        Assert.Equal(" of  left", line.Text);
        Assert.Equal([0, 4], line.Attributes.Select(static a => a.Position));
    }

    [Fact]
    public void AnEscapedColon_KeepsTheTextBeforeAValue()
    {
        DialogueLine line = YarnLineTextParser.Parse(@"Time left\: [value=clock/]");

        Assert.Equal(string.Empty, line.Speaker);
        Assert.Equal("Time left: ", line.Text);
    }

    [Theory]
    [InlineData(@"Say \[value=clock/] now", "Say [value=clock/] now")]
    [InlineData("Say [nomarkup][value=clock/][/nomarkup] now", "Say [value=clock/] now")]
    public void AnEscapedTag_AndTheContentOfNomarkup_AreNotTouched(string raw, string text)
    {
        DialogueLine line = YarnLineTextParser.Parse(raw);

        Assert.Equal(text, line.Text);
        Assert.DoesNotContain(line.Attributes, static a => a.Name == "value");
    }

    [Fact]
    public void ATrimWrittenByTheAuthor_IsFollowed()
    {
        Assert.Equal("Left charges", YarnLineTextParser.Parse("Left [value=a trimwhitespace=true/] charges").Text);
        Assert.Equal("Left  charges", YarnLineTextParser.Parse("Left [value=a trimwhitespace=false/] charges").Text);
    }

    [Theory]
    [InlineData("Left [values=a/] charges")]
    [InlineData("Left [pause=1/] charges")]
    public void AnotherTag_IsTrimmedAsBefore(string raw)
        => Assert.Equal("Left charges", YarnLineTextParser.Parse(raw).Text);

    [Theory]
    [InlineData("Left [value=a/")]
    [InlineData("Left [value")]
    [InlineData("[")]
    [InlineData("Left [value=\"a/] charges")]
    public void AnUnfinishedTag_NeverThrows(string raw) => Assert.NotNull(YarnLineTextParser.Parse(raw));

    // ---- Formats ----

    [Theory]
    [InlineData(9.4, "9")]
    [InlineData(9.5, "10")]
    [InlineData(-2.5, "-3")]
    [InlineData(-0.4, "0")]
    [InlineData(1234567.0, "1234567")]
    public void ANumber_IsRounded(double value, string expected)
        => AssertWritten("[value=a/]", value, expected);

    [Theory]
    [InlineData(125.9, "02:05")]
    [InlineData(59.9, "00:59")]
    [InlineData(60.0, "01:00")]
    [InlineData(0.9, "00:00")]
    [InlineData(-1.0, "00:00")]
    [InlineData(6000.0, "100:00")]
    public void ATime_IsInWholeElapsedSeconds(double value, string expected)
        => AssertWritten("[value=a format=time/]", value, expected);

    [Fact]
    public void AValue_IsWrittenTheSame_UnderACultureWithAComma()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("fr-FR").Clone();
        culture.NumberFormat.NegativeSign = "~";
        culture.DateTimeFormat.TimeSeparator = ".";
        try
        {
            CultureInfo.CurrentCulture = culture;
            AssertWritten("[value=a digits=4/]", -1234.6, "-1235");
            AssertWritten("[value=a format=time digits=3/]", 125.9, "02:05");
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(double.MaxValue)]
    [InlineData(double.MinValue)]
    public void TheLargestValues_FitTheRoom(double value)
    {
        Span<char> buffer = stackalloc char[DialogueValueTag.MaxLength];

        Assert.InRange(new DialogueValueTag("a", DialogueValueFormat.Number, null).Write(value, buffer), 1, DialogueValueTag.MaxLength);
        Assert.InRange(new DialogueValueTag("a", DialogueValueFormat.Time, null).Write(value, buffer), 1, DialogueValueTag.MaxLength);
    }

    [Fact]
    public void Writing_AllocatesNothing()
    {
        var number = new DialogueValueTag("a", DialogueValueFormat.Number, null);
        var time = new DialogueValueTag("a", DialogueValueFormat.Time, null);
        Span<char> buffer = stackalloc char[DialogueValueTag.MaxLength];
        int written = number.Write(1, buffer) + time.Write(1, buffer);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            written += number.Write(i, buffer) + time.Write(i, buffer);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(written > 0);
    }

    // ---- Refusals ----

    [Theory]
    [InlineData("[value=5/]", "value", "5")]
    [InlineData("[value=a format=hours/]", "format", "hours")]
    [InlineData("[value=a format=3/]", "format", "3")]
    [InlineData("[value=a digits=0/]", "digits", "0")]
    [InlineData("[value=a digits=-2/]", "digits", "-2")]
    [InlineData("[value=a digits=1.5/]", "digits", "1.5")]
    [InlineData("[value=a digits=19/]", "digits", "19")]
    [InlineData("[value=a digits=two/]", "digits", "two")]
    public void AnInvalidValue_IsRefused_AsAnInvalidSpeedIs(string raw, string property, string value)
    {
        DialogueLine line = YarnLineTextParser.Parse("Left " + raw);

        Assert.False(DialogueRevealSchedule.TryValidate(line.Text, line.Attributes, out string error));
        Assert.Contains($"'{property}'", error);
        Assert.Contains($"'{value}'", error);
        Assert.Throws<FormatException>(() => new DialogueService().ShowLine(line));
    }

    [Fact]
    public void AValidValue_IsAccepted()
    {
        DialogueLine line = YarnLineTextParser.Parse("Left [value=clock format=time digits=2/] and [value=charges format=number digits=18/]");

        Assert.True(DialogueRevealSchedule.TryValidate(line.Text, line.Attributes, out _));
        Assert.True(DialogueValueTag.TryRead(line.Attributes[0], out DialogueValueTag tag, out _, out _));
        Assert.Equal(new DialogueValueTag("clock", DialogueValueFormat.Time, 2), tag);
    }

    // ---- The values ----

    [Fact]
    public void Values_AreSetReadAndRemoved()
    {
        var values = new DialogueValues();
        Assert.False(values.TryGet("clock", out _));

        values.Set("clock", 9.5);
        values.Set("clock", 8.5);
        Assert.True(values.TryGet("clock", out double value));
        Assert.Equal(8.5, value);
        Assert.False(values.TryGet("Clock", out _));

        Assert.True(values.Remove("clock"));
        Assert.False(values.Remove("clock"));
        Assert.False(values.TryGet("clock", out _));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void AValueThatIsNotFinite_IsRefused(double value)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new DialogueValues().Set("clock", value));

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void AnEmptyName_IsRefused(string name)
        => Assert.ThrowsAny<ArgumentException>(() => new DialogueValues().Set(name, 1));

    private static void AssertWritten(string raw, double value, string expected)
    {
        DialogueLine line = YarnLineTextParser.Parse(raw);
        Assert.True(DialogueValueTag.TryRead(Assert.Single(line.Attributes), out DialogueValueTag tag, out _, out _));
        Span<char> buffer = stackalloc char[DialogueValueTag.MaxLength];

        Assert.Equal(expected, buffer[..tag.Write(value, buffer)].ToString());
    }
}
