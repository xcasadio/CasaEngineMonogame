using CasaEngine.EditorServices;
using CasaEngine.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Input;

/// <summary>The keys <c>directions</c> and <c>sequences</c> of a <c>.buttonsMapping</c>.</summary>
public class InputSequenceFormatTests
{
    private const string Directions = """{ "up": "Up", "down": "Down", "left": "Left", "right": "Right" }""";

    private static JObject Document(string? sequences, string? directions = Directions)
    {
        var buttons = new JArray();
        foreach (string name in new[] { "Up", "Down", "Left", "Right", "Attack" })
        {
            var key = new JObject { ["key"] = "None", ["game_pad_button"] = "A", ["mouse_button"] = "LeftButton", ["input_device"] = "GamePad" };
            buttons.Add(new JObject
            {
                ["id"] = Guid.NewGuid().ToString(), ["name"] = name, ["game_pad_number"] = "One", ["button_behavior"] = "DigitalInput",
                ["analog_axis"] = "MouseX", ["invert"] = false, ["dead_zone"] = 0.75, ["key_button"] = key, ["alternative_key_button"] = key.DeepClone(),
            });
        }

        var document = new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "game", ["buttons"] = buttons };
        if (directions != null)
        {
            document["directions"] = JToken.Parse(directions);
        }

        if (sequences != null)
        {
            document["sequences"] = JToken.Parse(sequences);
        }

        return document;
    }

    private static ButtonsMapping Load(JObject document)
    {
        var mapping = new ButtonsMapping();
        mapping.Load(document);
        return mapping;
    }

    [Fact]
    public void Sequences_AreReadAndWrittenTheSame()
    {
        const string sequences = """
            [
              { "name": "Dash", "steps": [ { "press": "Right", "count": 2, "duration": 0.25 } ] },
              { "name": "Fireball", "steps": [ { "press": "Down" }, { "press": "Right", "within": 0.2 }, { "press": "Attack", "within": 0.2 } ] },
              { "name": "Spin", "steps": [ { "rotation": "CounterClockwise", "degrees": 180, "duration": 0.4 }, { "press": "Attack", "within": 0.15 } ] }
            ]
            """;

        var mapping = Load(Document(sequences));

        Assert.Equal(new InputDirections("Up", "Down", "Left", "Right"), mapping.Directions);
        Assert.Equal(new[] { "Dash", "Fireball", "Spin" }, mapping.Sequences.Select(sequence => sequence.Name));
        Assert.Equal(InputSequenceStep.Repeat("Right", 2, 0.25f), mapping.Sequences[0].Steps[0]);
        Assert.Equal(InputSequenceStep.Press("Attack", 0.2f), mapping.Sequences[1].Steps[2]);
        Assert.Equal(InputSequenceStep.Rotate(InputRotationSense.CounterClockwise, 180, 0.4f), mapping.Sequences[2].Steps[0]);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var saved));
        Assert.True(JToken.DeepEquals(JToken.Parse(Directions), saved["directions"]));
        var reloaded = Load(JObject.Parse(saved.ToString()));
        for (int i = 0; i < mapping.Sequences.Count; i++)
        {
            Assert.Equal(mapping.Sequences[i].Name, reloaded.Sequences[i].Name);
            Assert.Equal(mapping.Sequences[i].Steps, reloaded.Sequences[i].Steps);
        }

        Assert.Equal(JToken.Parse(sequences).ToString(), JToken.Parse(saved["sequences"]!.ToString()).ToString());
    }

    [Fact]
    public void AFileWithoutSequences_GainsNoKey()
    {
        var mapping = Load(Document(null, null));

        Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var saved));

        Assert.Empty(mapping.Sequences);
        Assert.Equal(new[] { "buttons", "id", "name" }, saved.Properties().Select(property => property.Name).Order());
    }

    [Theory]
    // The sequence.
    [InlineData("""{ "steps": [] }""", "name")]
    [InlineData("""{ "name": " ", "steps": [ { "press": "Up", "count": 2, "duration": 1 } ] }""", "'name' is empty")]
    [InlineData("""{ "name": "Attack", "steps": [ { "press": "Up", "count": 2, "duration": 1 } ] }""", "'Attack'", "action")]
    [InlineData("""{ "name": "S" }""", "'S'", "steps")]
    [InlineData("""{ "name": "S", "steps": [] }""", "'S'", "empty")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" } ] }""", "'S'", "single press")]
    [InlineData("""{ "name": "S", "mirrored": true, "steps": [] }""", "'S'", "'mirrored'")]
    // The form of a step.
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "hold": "Down" } ] }""", "'S', step 2", "'rotation'")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up", "rotation": "Clockwise" } ] }""", "'S', step 1", "either")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up", "duration": 1 }, { "press": "Up", "within": 1 } ] }""", "'S', step 1", "'duration'")]
    [InlineData("""{ "name": "S", "steps": [ { "rotation": "Left", "degrees": 90, "duration": 1 } ] }""", "'S', step 1", "'Left'")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up", "count": 2.5, "duration": 1 } ] }""", "'S', step 1", "'count'")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up", "count": 99999999999999999999, "duration": 1 } ] }""", "'S', step 1", "'count'")]
    // Actions.
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "press": "Atack", "within": 0.2 } ] }""", "'S', step 2", "'Atack'")]
    // Times.
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "press": "Down" } ] }""", "'S', step 2", "'within' is missing")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "press": "Down", "within": 0 } ] }""", "'S', step 2", "'within' is 0")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "press": "Down", "within": -1 } ] }""", "'S', step 2", "'within'")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "press": "Down", "within": 10.5 } ] }""", "'S', step 2", "'within'")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "press": "Down", "within": "0.2" } ] }""", "'S', step 2", "'within'")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "press": "Down", "within": NaN } ] }""", "'S', step 2", "'within'")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up", "within": 0.2 }, { "press": "Down", "within": 0.2 } ] }""", "'S', step 1", "'within'")]
    // Repeated presses.
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up", "count": 1, "duration": 1 } ] }""", "'S', step 1", "'count' is 1")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up", "count": 21, "duration": 1 } ] }""", "'S', step 1", "'count' is 21")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up", "count": 2 } ] }""", "'S', step 1", "'duration' is missing")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "press": "Up", "count": 2, "duration": 1, "within": 1 } ] }""", "'S', step 2", "first step")]
    // Rotations.
    [InlineData("""{ "name": "S", "steps": [ { "rotation": "Clockwise", "degrees": 45, "duration": 1 } ] }""", "'S', step 1", "'degrees' is 45")]
    [InlineData("""{ "name": "S", "steps": [ { "rotation": "Clockwise", "degrees": 100, "duration": 1 } ] }""", "'S', step 1", "'degrees' is 100")]
    [InlineData("""{ "name": "S", "steps": [ { "rotation": "Clockwise", "degrees": 765, "duration": 1 } ] }""", "'S', step 1", "'degrees' is 765")]
    [InlineData("""{ "name": "S", "steps": [ { "rotation": "Clockwise", "duration": 1 } ] }""", "'S', step 1", "'degrees' is missing")]
    [InlineData("""{ "name": "S", "steps": [ { "press": "Up" }, { "rotation": "Clockwise", "degrees": 90, "duration": 1, "within": 1 } ] }""", "'S', step 2", "first step")]
    public void AnInvalidSequence_IsRefused_WithAMessageThatNamesIt(string sequence, params string[] expected)
    {
        var message = Assert.Throws<InvalidDataException>(() => Load(Document($"[ {sequence} ]"))).Message;

        Assert.All(expected, text => Assert.Contains(text, message));
    }

    [Fact]
    public void TwoSequencesOfTheSameName_AreRefused()
    {
        const string dash = """{ "name": "Dash", "steps": [ { "press": "Up", "count": 2, "duration": 1 } ] }""";

        Assert.Contains("'Dash'", Assert.Throws<InvalidDataException>(() => Load(Document($"[ {dash}, {dash} ]"))).Message);
    }

    [Fact]
    public void TheNumberOfSteps_IsLimitedTo16()
    {
        static string Sequence(int steps) => $$"""[ { "name": "S", "steps": [ { "press": "Up" }{{string.Concat(Enumerable.Repeat(""", { "press": "Up", "within": 1 }""", steps - 1))}} ] } ]""";

        Assert.Equal(16, Load(Document(Sequence(16))).Sequences[0].Steps.Count);
        Assert.Contains("17", Assert.Throws<InvalidDataException>(() => Load(Document(Sequence(17)))).Message);
    }

    [Fact]
    public void Directions_AreNeededByARotation_AndNameActions()
    {
        const string spin = """[ { "name": "Spin", "steps": [ { "rotation": "Clockwise", "degrees": 180, "duration": 0.4 } ] } ]""";

        var message = Assert.Throws<InvalidDataException>(() => Load(Document(spin, null))).Message;
        Assert.Contains("'Spin'", message);
        Assert.Contains("'directions'", message);
        Assert.Contains("'Nord'", Assert.Throws<InvalidDataException>(() => Load(Document(null, Directions.Replace("\"Up\"", "\"Nord\"")))).Message);
        Assert.Contains("'right'", Assert.Throws<InvalidDataException>(() => Load(Document(null, """{ "up": "Up", "down": "Down", "left": "Left" }"""))).Message);
    }

    [Fact]
    public void TwoDirectionsOfTheSameAction_AreRefused()
    {
        var message = Assert.Throws<InvalidDataException>(() => Load(Document(null, Directions.Replace("\"Right\"", "\"Up\"")))).Message;

        Assert.All(new[] { "'Up'", "'up'", "'right'" }, text => Assert.Contains(text, message));
    }

    [Fact]
    public void FindProblems_ReportsEveryProblemWithItsPlace()
    {
        var mapping = Load(Document(null));
        mapping.Sequences.Add(new InputSequence("S", new[] { InputSequenceStep.Press("Nope"), InputSequenceStep.Press("Attack") }));

        var problems = InputSequenceValidator.FindProblems(mapping);

        Assert.Equal(new[] { (0, 0), (0, 1) }, problems.Select(problem => (problem.SequenceIndex, problem.StepIndex)));
    }
}
