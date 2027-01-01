using CasaEngine.Core.Logging;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Tests.ContentBrowser;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

[Collection(ProjectEnvironmentCollection.Name)]
public sealed class YarnLineTextParserTests
{
    [Fact]
    public void Parse_PlainText_ReturnsItUnchanged()
    {
        DialogueLine line = YarnLineTextParser.Parse("Hello there.");

        Assert.Equal("Hello there.", line.Text);
        Assert.Equal(string.Empty, line.Speaker);
        Assert.Empty(line.Attributes);
    }

    [Fact]
    public void Parse_CharacterPrefix_SetsSpeakerAndRemovesItFromText()
    {
        DialogueLine line = YarnLineTextParser.Parse("Nom: some text");

        Assert.Equal("some text", line.Text);
        Assert.Equal("Nom", line.Speaker);
    }

    [Fact]
    public void Parse_RangedMarker_HasCorrectLength()
    {
        DialogueLine line = YarnLineTextParser.Parse("Hello [b]bold[/b] world.");

        Assert.Equal("Hello bold world.", line.Text);
        DialogueMarkupAttribute attribute = Assert.Single(line.Attributes);
        Assert.Equal("b", attribute.Name);
        Assert.Equal(6, attribute.Position);
        Assert.Equal(4, attribute.Length);
    }

    [Fact]
    public void Parse_InvalidMarkup_IsDeliveredRawWithoutThrowing()
    {
        DialogueLine line = YarnLineTextParser.Parse("Hello [b foo=] world.");

        Assert.Equal("Hello [b foo=] world.", line.Text);
        Assert.Empty(line.Attributes);
    }

    [Fact]
    public void Parse_InvalidMarkup_WritesAWarningWithTheLineText()
    {
        var log = new WarningRecorder();
        Logs.AddLogger(log);

        YarnLineTextParser.Parse("Warned [b foo=] line.");

        Assert.Contains(log.Warnings, warning => warning.Contains("Warned [b foo=] line."));
        Logs.RemoveLogger(log);
    }

    [Fact]
    public void ExpandSubstitutions_ReplacesIndexedMarkers()
    {
        string expanded = YarnLineTextParser.ExpandSubstitutions("Hello {0}!", new[] { "Bob" });

        Assert.Equal("Hello Bob!", expanded);
    }

    [Fact]
    public void ExpandSubstitutions_ThenParse_MatchesRunnerBehavior()
    {
        string expanded = YarnLineTextParser.ExpandSubstitutions("Hello {0}.", new[] { "Bob" });
        DialogueLine line = YarnLineTextParser.Parse(expanded);

        Assert.Equal("Hello Bob.", line.Text);
    }

    [Fact]
    public void Parse_FromSeveralThreadsAtOnce_GivesEachLineItsOwnResult()
    {
        // Lines are parsed by several tests, and games, at once: every thread must get the result of its own line.
        const int Threads = 8;
        const int LinesPerThread = 400;
        int wrong = 0;
        using var start = new ManualResetEventSlim(false);
        var workers = new Thread[Threads];
        for (int t = 0; t < Threads; t++)
        {
            int thread = t;
            workers[t] = new Thread(() =>
            {
                start.Wait();
                for (int i = 0; i < LinesPerThread; i++)
                {
                    string word = $"w{thread}x{i}";
                    DialogueLine line = YarnLineTextParser.Parse($"Speaker{thread}: say [b]{word}[/b] now.");
                    if (line.Text != $"say {word} now." || line.Speaker != $"Speaker{thread}"
                        || line.Attributes.Count != 1 || line.Attributes[0].Position != 4 || line.Attributes[0].Length != word.Length)
                    {
                        Interlocked.Increment(ref wrong);
                    }
                }
            });
            workers[t].Start();
        }

        start.Set();
        foreach (Thread worker in workers)
        {
            worker.Join();
        }

        Assert.Equal(0, wrong);
    }
}
