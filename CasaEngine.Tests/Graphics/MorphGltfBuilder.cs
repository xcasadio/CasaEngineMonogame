using System.Globalization;
using System.Text;

namespace CasaEngine.Tests.Graphics;

/// <summary>A glTF file with morph targets, written by a test: accessors of floats and indices in one embedded buffer.</summary>
internal sealed class MorphGltfBuilder
{
    private readonly List<byte> _buffer = new();
    private readonly List<string> _views = new();
    private readonly List<string> _accessors = new();

    /// <summary>The <c>nodes</c>, <c>meshes</c>, <c>animations</c>… of the file.</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>The nodes of the scene.</summary>
    public string Scene { get; set; } = "[ 0 ]";

    /// <summary>Adds an accessor of floats and returns its index.</summary>
    public int Floats(string type, params float[] values)
        => AddAccessor(AddView(Bytes(values)), 5126, values.Length / Components(type), type);

    /// <summary>Adds an accessor of 16-bit indices and returns its index.</summary>
    public int Indices(params ushort[] values)
        => AddAccessor(AddView(values.SelectMany(BitConverter.GetBytes)), 5123, values.Length, "SCALAR");

    /// <summary>Adds an accessor of vectors that is zero everywhere but at the given vertices, stored as glTF sparse values.</summary>
    public int SparseVectors(int count, params (ushort Vertex, float X, float Y, float Z)[] entries)
    {
        int indices = AddView(entries.SelectMany(entry => BitConverter.GetBytes(entry.Vertex)));
        int values = AddView(Bytes(entries.SelectMany(entry => new[] { entry.X, entry.Y, entry.Z })));
        _accessors.Add(FormattableString.Invariant(
            $$"""{ "componentType": 5126, "count": {{count}}, "type": "VEC3", "sparse": { "count": {{entries.Length}}, "indices": { "bufferView": {{indices}}, "componentType": 5123 }, "values": { "bufferView": {{values}} } } }"""));
        return _accessors.Count - 1;
    }

    /// <summary>Writes the file and returns its path.</summary>
    public string Write(string directory, string name)
    {
        string json = $$"""
            {
              "asset": { "version": "2.0" },
              "scene": 0,
              "scenes": [ { "nodes": {{Scene}} } ],
              {{Body}},
              "buffers": [ { "uri": "data:application/octet-stream;base64,{{Convert.ToBase64String(_buffer.ToArray())}}", "byteLength": {{_buffer.Count.ToString(CultureInfo.InvariantCulture)}} } ],
              "bufferViews": [ {{string.Join(", ", _views)}} ],
              "accessors": [ {{string.Join(", ", _accessors)}} ]
            }
            """;
        string path = Path.Combine(directory, name + ".gltf");
        File.WriteAllText(path, json, new UTF8Encoding(false));
        return path;
    }

    /// <summary>
    /// A square of four vertices with <paramref name="shapes"/> targets, shape k moving every vertex by k + 1 along Z, played one
    /// after the other by the clip <c>shapes</c>, one key a shape, 0.1 s apart.
    /// </summary>
    public static MorphGltfBuilder ShapeSequence(int shapes, string interpolation = "LINEAR")
    {
        var gltf = new MorphGltfBuilder();
        int positions = gltf.Floats("VEC3", 0f, 0f, 0f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, 1f, 0f);
        int indices = gltf.Indices(0, 1, 2, 0, 2, 3);
        var targets = new List<string>();
        var weights = new float[shapes * shapes];
        for (int shape = 0; shape < shapes; shape++)
        {
            float z = shape + 1f;
            targets.Add($$"""{ "POSITION": {{gltf.Floats("VEC3", 0f, 0f, z, 0f, 0f, z, 0f, 0f, z, 0f, 0f, z)}} }""");
            weights[shape * shapes + shape] = 1f;
        }

        int times = gltf.Floats("SCALAR", Enumerable.Range(0, shapes).Select(shape => shape * 0.1f).ToArray());
        int values = gltf.Floats("SCALAR", weights);
        gltf.Body = $$"""
            "nodes": [ { "name": "Square", "mesh": 0 } ],
            "meshes": [ { "name": "Square", "primitives": [ { "attributes": { "POSITION": {{positions}} }, "indices": {{indices}}, "targets": [ {{string.Join(", ", targets)}} ] } ] } ],
            "animations": [ { "name": "shapes", "channels": [ { "sampler": 0, "target": { "node": 0, "path": "weights" } } ], "samplers": [ { "input": {{times}}, "output": {{values}}, "interpolation": "{{interpolation}}" } ] } ]
            """;
        return gltf;
    }

    private static int Components(string type) => type switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, _ => throw new ArgumentOutOfRangeException(nameof(type)) };

    private static IEnumerable<byte> Bytes(IEnumerable<float> values) => values.SelectMany(BitConverter.GetBytes);

    private int AddView(IEnumerable<byte> bytes)
    {
        while (_buffer.Count % 4 != 0)
        {
            _buffer.Add(0);
        }

        int start = _buffer.Count;
        _buffer.AddRange(bytes);
        _views.Add(FormattableString.Invariant($$"""{ "buffer": 0, "byteOffset": {{start}}, "byteLength": {{_buffer.Count - start}} }"""));
        return _views.Count - 1;
    }

    private int AddAccessor(int view, int componentType, int count, string type)
    {
        _accessors.Add(FormattableString.Invariant($$"""{ "bufferView": {{view}}, "componentType": {{componentType}}, "count": {{count}}, "type": "{{type}}" }"""));
        return _accessors.Count - 1;
    }
}
