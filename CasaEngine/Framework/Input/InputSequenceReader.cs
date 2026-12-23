using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Input;

/// <summary>Reads the keys <c>directions</c> and <c>sequences</c> of a <c>.buttonsMapping</c>: their form only, see <see cref="InputSequenceValidator"/>.</summary>
internal static class InputSequenceReader
{
    private static readonly string[] DirectionKeys = { "up", "down", "left", "right" };
    private static readonly string[] SequenceKeys = { "name", "steps" };
    private static readonly string[] PressKeys = { "press", "within" };
    private static readonly string[] RepeatKeys = { "press", "within", "count", "duration" };
    private static readonly string[] RotationKeys = { "rotation", "within", "degrees", "duration" };

    /// <returns>Null when the file has no <c>directions</c>.</returns>
    public static InputDirections ReadDirections(JObject mapping)
    {
        if (mapping["directions"] is not { } token)
        {
            return null;
        }

        const string location = "'directions'";
        var node = ReadObject(token, location);
        CheckKeys(node, DirectionKeys, location);
        return new InputDirections(
            ReadRequiredText(node, "up", location),
            ReadRequiredText(node, "down", location),
            ReadRequiredText(node, "left", location),
            ReadRequiredText(node, "right", location));
    }

    public static List<InputSequence> ReadSequences(JObject mapping)
    {
        var sequences = new List<InputSequence>();
        if (mapping["sequences"] is not { } token)
        {
            return sequences;
        }

        foreach (var entry in ReadArray(token, "'sequences'"))
        {
            string location = $"sequences[{sequences.Count}]";
            var node = ReadObject(entry, location);
            string name = ReadRequiredText(node, "name", location);
            location = $"input sequence '{name}'";
            CheckKeys(node, SequenceKeys, location);
            if (node["steps"] is not { } stepsToken)
            {
                throw Invalid(location, "has no 'steps'");
            }

            var steps = new List<InputSequenceStep>();
            foreach (var step in ReadArray(stepsToken, $"{location}, 'steps'"))
            {
                steps.Add(ReadStep(step, $"{location}, step {steps.Count + 1}"));
            }

            sequences.Add(new InputSequence(name, steps));
        }

        return sequences;
    }

    private static InputSequenceStep ReadStep(JToken token, string location)
    {
        var node = ReadObject(token, location);
        bool isPress = node.ContainsKey("press");
        if (isPress == node.ContainsKey("rotation"))
        {
            throw Invalid(location, "needs either 'press' or 'rotation'");
        }

        float? within = ReadSeconds(node, "within", location);
        if (!isPress)
        {
            CheckKeys(node, RotationKeys, location);
            return new InputSequenceStep
            {
                Kind = InputSequenceStepKind.Rotation,
                Sense = ReadSense(node, location),
                Degrees = ReadInteger(node, "degrees", location),
                Duration = ReadSeconds(node, "duration", location),
                Within = within,
            };
        }

        bool isRepeated = node.ContainsKey("count");
        CheckKeys(node, isRepeated ? RepeatKeys : PressKeys, location);
        return new InputSequenceStep
        {
            Kind = isRepeated ? InputSequenceStepKind.RepeatedPress : InputSequenceStepKind.Press,
            Action = ReadRequiredText(node, "press", location),
            Count = ReadInteger(node, "count", location),
            Duration = ReadSeconds(node, "duration", location),
            Within = within,
        };
    }

    private static InputRotationSense ReadSense(JObject node, string location)
    {
        string text = ReadRequiredText(node, "rotation", location);
        return text switch
        {
            nameof(InputRotationSense.Clockwise) => InputRotationSense.Clockwise,
            nameof(InputRotationSense.CounterClockwise) => InputRotationSense.CounterClockwise,
            _ => throw Invalid(location, $"has 'rotation' '{text}', which is neither Clockwise nor CounterClockwise"),
        };
    }

    private static string ReadRequiredText(JObject node, string key, string location)
        => node[key] switch
        {
            null => throw Invalid(location, $"has no '{key}'"),
            { Type: JTokenType.String } token => token.GetString(),
            { } token => throw Invalid(location, $"has '{key}' as a {token.Type}, but it must be a text"),
        };

    private static float? ReadSeconds(JObject node, string key, string location)
        => node[key] switch
        {
            null => null,
            { Type: JTokenType.Float or JTokenType.Integer } token => token.GetSingle(),
            { } token => throw Invalid(location, $"has '{key}' as a {token.Type}, but it must be a number of seconds"),
        };

    private static int? ReadInteger(JObject node, string key, string location)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        // An integer too large for a long is read as a BigInteger, which is not a long either.
        if (token is not JValue { Value: long and >= int.MinValue and <= int.MaxValue })
        {
            throw Invalid(location, $"has '{key}' {token.ToString(Newtonsoft.Json.Formatting.None)}, but it must be an integer");
        }

        return token.GetInt32();
    }

    private static JObject ReadObject(JToken token, string location)
        => token as JObject ?? throw Invalid(location, $"must be an object, but is a {token.Type}");

    private static JArray ReadArray(JToken token, string location)
        => token as JArray ?? throw Invalid(location, $"must be an array, but is a {token.Type}");

    private static void CheckKeys(JObject node, string[] known, string location)
    {
        foreach (var property in node.Properties())
        {
            if (Array.IndexOf(known, property.Name) < 0)
            {
                throw Invalid(location, $"has the key '{property.Name}', which it does not take (it takes {string.Join(", ", known)})");
            }
        }
    }

    private static InvalidDataException Invalid(string location, string problem) => new($"Buttons mapping: {location} {problem}.");
}
