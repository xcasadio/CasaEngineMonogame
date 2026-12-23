using System.Globalization;
using System.Numerics;
using CasaEngine.Framework.Common;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vector3 = Microsoft.Xna.Framework.Vector3;

namespace CasaEngine.Framework.Splines;

/// <summary>
/// A <see cref="Splines.Spline"/> saved in a <c>.spline</c> JSON file (ADR-0391). Every holder of the asset shares the same
/// curve: a game that changes its curve works on a <see cref="Splines.Spline.Clone"/>. An invalid file throws an
/// <see cref="InvalidDataException"/> that names the file, the element and the field. Unknown keys are ignored. Writing belongs
/// to the editor services.
/// </summary>
public sealed class SplineAsset : ObjectBase
{
    /// <summary>The curve of the asset: never null, never replaced by another instance.</summary>
    public Spline Spline { get; } = new();

    /// <summary>Reads the file <paramref name="fileName"/>, a full path.</summary>
    /// <exception cref="InvalidDataException">The file is not a valid spline.</exception>
    public static SplineAsset LoadFromFile(string fileName) => Parse(File.ReadAllText(fileName), fileName);

    /// <summary>Reads an asset from its JSON text. <paramref name="name"/> names the file in errors.</summary>
    /// <exception cref="InvalidDataException">The text is not a valid spline.</exception>
    public static SplineAsset Parse(string json, string name)
    {
        ArgumentNullException.ThrowIfNull(json);

        JObject root;
        try
        {
            // Dates off: a name that looks like a date stays a text.
            using var reader = new SignedZeroReader(json) { DateParseHandling = DateParseHandling.None };
            root = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            while (reader.Read())
            {
                if (reader.TokenType != JsonToken.Comment)
                {
                    throw new JsonReaderException("Unexpected text after the end of the object.");
                }
            }
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Spline '{name}': invalid JSON. {exception.Message}", exception);
        }

        var asset = new SplineAsset();
        asset.Read(root, name);
        return asset;
    }

    /// <summary>
    /// Reads the whole asset. The curve is unchanged when <paramref name="element"/> is refused. An integer <c>-0</c> has already
    /// lost its sign in a <see cref="JObject"/>: only <see cref="Parse"/> sees it.
    /// </summary>
    /// <exception cref="InvalidDataException"><paramref name="element"/> is not a valid spline.</exception>
    public override void Load(JObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        Read(element, FileName ?? Name);
    }

    private void Read(JObject root, string file)
    {
        var context = new Context(file);
        if (root["id"] is not { } id || (id.Type != JTokenType.Guid && !(id.Type == JTokenType.String && Guid.TryParse(id.Value<string>(), out _))))
        {
            throw context.Invalid(null, "id", "missing or not an identifier");
        }

        context.ReadName(root, null);
        var spline = ReadSpline(root, context);

        base.Load(root);
        Spline.CopyFrom(spline);
    }

    private static Spline ReadSpline(JObject root, Context context)
    {
        var spline = new Spline
        {
            Interpolation = context.ReadText(root, null, "interpolation") switch
            {
                null or "catmull_rom" => SplineInterpolation.CatmullRom,
                "linear" => SplineInterpolation.Linear,
                "bezier" => SplineInterpolation.Bezier,
                var other => throw context.Invalid(null, "interpolation", $"'{other}' is not \"linear\", \"catmull_rom\" or \"bezier\""),
            },
        };

        if (IsPresent(root["closed"]))
        {
            if (root["closed"].Type != JTokenType.Boolean)
            {
                throw context.Invalid(null, "closed", "not a boolean");
            }

            spline.Closed = root["closed"].Value<bool>();
        }

        if (!IsPresent(root["points"]))
        {
            throw context.Invalid(null, "points", "missing");
        }

        var points = context.ReadList(root, null, "points");
        for (int i = 0; i < points.Count; i++)
        {
            string element = $"point {i}";
            var point = context.AsObject(points[i], element);
            spline.AddPoint(new SplinePoint(
                context.ReadVector(point, element, "position", optional: false),
                context.ReadVector(point, element, "tangent_in", optional: true),
                context.ReadVector(point, element, "tangent_out", optional: true)));
        }

        ReadChannels(root, context, spline);
        ReadRanges(root, context, spline);
        ReadMarkers(root, context, spline);
        return spline;
    }

    private static void ReadChannels(JObject root, Context context, Spline spline)
    {
        var channels = context.ReadList(root, null, "channels");
        for (int i = 0; i < channels.Count; i++)
        {
            string element = $"channel {i}";
            var channel = context.AsObject(channels[i], element);
            string name = context.ReadName(channel, element);
            element = $"channel '{name}'";
            if (spline.FindChannel(name) >= 0)
            {
                throw context.Invalid(element, "name", "used by another channel");
            }

            var interpolation = context.ReadText(channel, element, "interpolation") switch
            {
                null or "linear" => SplineChannelInterpolation.Linear,
                "step" => SplineChannelInterpolation.Step,
                "catmull_rom" => SplineChannelInterpolation.CatmullRom,
                var other => throw context.Invalid(element, "interpolation", $"'{other}' is not \"step\", \"linear\" or \"catmull_rom\""),
            };

            float defaultValue = context.ReadNumber(channel["default"], element, "default", optional: true);
            int index = spline.AddChannel(name, defaultValue, interpolation);
            var values = context.ReadList(channel, element, "values");
            if (values.Count != spline.PointCount)
            {
                throw context.Invalid(element, "values", $"{values.Count} values for {spline.PointCount} points");
            }

            for (int point = 0; point < values.Count; point++)
            {
                spline.SetChannelValue(index, point, context.ReadNumber(values[point], element, $"values[{point}]", optional: false));
            }
        }
    }

    private static void ReadRanges(JObject root, Context context, Spline spline)
    {
        var ranges = context.ReadList(root, null, "ranges");
        for (int i = 0; i < ranges.Count; i++)
        {
            string element = $"range {i}";
            var range = context.AsObject(ranges[i], element);
            string name = context.ReadName(range, element);
            element = $"range {i} '{name}'";
            spline.AddRange(new SplineRange(
                name,
                context.ReadLocation(range, element, "start", spline.SegmentCount),
                context.ReadLocation(range, element, "end", spline.SegmentCount)));
        }
    }

    private static void ReadMarkers(JObject root, Context context, Spline spline)
    {
        var markers = context.ReadList(root, null, "markers");
        for (int i = 0; i < markers.Count; i++)
        {
            string element = $"marker {i}";
            var marker = context.AsObject(markers[i], element);
            string name = context.ReadName(marker, element);
            element = $"marker {i} '{name}'";
            spline.AddMarker(new SplineMarker(
                name,
                context.ReadVector(marker, element, "position", optional: false),
                context.ReadNumber(marker["value"], element, "value", optional: true)));
        }
    }

    private static bool IsPresent(JToken token) => token != null && token.Type != JTokenType.Null;

    // Newtonsoft reads the integer "-0" as 0, without its sign: this reader looks at the text and gives -0.0 instead.
    private sealed class SignedZeroReader : JsonTextReader
    {
        private readonly string _text;
        private readonly List<int> _lineStarts = [0];

        public SignedZeroReader(string text)
            : base(new StringReader(text))
        {
            _text = text;

            // The same line ends as the reader: \r\n, \n or \r.
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n' || (text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n')))
                {
                    _lineStarts.Add(i + 1);
                }
            }
        }

        public override bool Read()
        {
            bool hasToken = base.Read();
            if (hasToken && TokenType == JsonToken.Integer && Value is 0L)
            {
                // The position is right after the number.
                int sign = _lineStarts[LineNumber - 1] + LinePosition - 2;
                if (sign >= 0 && _text[sign] == '-' && _text[sign + 1] == '0')
                {
                    SetToken(JsonToken.Float, -0.0, updateIndex: false);
                }
            }

            return hasToken;
        }
    }

    // Reads the fields of one file, and says where a wrong one is.
    private readonly record struct Context(string File)
    {
        public InvalidDataException Invalid(string element, string field, string problem)
            => new($"Spline '{File}': {(element == null ? string.Empty : element + ", ")}field \"{field}\": {problem}.");

        public JObject AsObject(JToken token, string element)
            => token as JObject ?? throw new InvalidDataException($"Spline '{File}': {element} is not an object.");

        // An absent list is an empty one.
        public JArray ReadList(JObject owner, string element, string field)
        {
            var token = owner[field];
            return !IsPresent(token) ? new JArray() : token as JArray ?? throw Invalid(element, field, "not a list");
        }

        public string ReadText(JObject owner, string element, string field)
        {
            var token = owner[field];
            if (!IsPresent(token))
            {
                return null;
            }

            return token.Type == JTokenType.String ? token.Value<string>() : throw Invalid(element, field, "not a text");
        }

        public string ReadName(JObject owner, string element)
        {
            string name = ReadText(owner, element, "name");
            return string.IsNullOrWhiteSpace(name) ? throw Invalid(element, "name", "missing or empty") : name;
        }

        public Vector3 ReadVector(JObject owner, string element, string field, bool optional)
        {
            var token = owner[field];
            if (!IsPresent(token))
            {
                return optional ? Vector3.Zero : throw Invalid(element, field, "missing");
            }

            if (token is not JObject vector)
            {
                throw Invalid(element, field, "not an object");
            }

            return new Vector3(
                ReadNumber(vector["x"], element, $"{field}.x", optional: false),
                ReadNumber(vector["y"], element, $"{field}.y", optional: false),
                ReadNumber(vector["z"], element, $"{field}.z", optional: false));
        }

        public SplineLocation ReadLocation(JObject owner, string element, string field, int segmentCount)
        {
            if (owner[field] is not JObject location)
            {
                throw Invalid(element, field, "missing or not an object");
            }

            var segmentToken = location["segment"];
            if (segmentToken is not JValue { Type: JTokenType.Integer, Value: long segment })
            {
                throw Invalid(element, $"{field}.segment", "missing or not an integer");
            }

            if (segment < 0 || segment >= segmentCount)
            {
                throw Invalid(element, $"{field}.segment", $"{segment} is not one of the {segmentCount} segments of the curve");
            }

            float t = ReadNumber(location["t"], element, $"{field}.t", optional: false);
            if (t < 0f || t > 1f)
            {
                throw Invalid(element, $"{field}.t", $"{location["t"].ToString(Formatting.None)} is not between 0 and 1");
            }

            return new SplineLocation((int)segment, t);
        }

        // The text is read as a double, then rounded to a float: the writer makes sure that this gives the same bits back.
        public float ReadNumber(JToken token, string element, string field, bool optional)
        {
            if (!IsPresent(token))
            {
                return optional ? 0f : throw Invalid(element, field, "missing");
            }

            if (token.Type is not (JTokenType.Integer or JTokenType.Float))
            {
                throw Invalid(element, field, $"{token.ToString(Formatting.None)} is not a number");
            }

            // An integer beyond 64 bits comes as a BigInteger, which Newtonsoft does not convert.
            float value = (float)(token is JValue { Value: BigInteger integer }
                ? double.Parse(integer.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)
                : token.Value<double>());
            return float.IsFinite(value) ? value : throw Invalid(element, field, $"{token.ToString(Formatting.None)} is not a finite single-precision number");
        }
    }
}
