using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools;

/// <summary>A value without allocation: one kind and its fields.</summary>
public readonly struct DebugToolValue
{
    private readonly Vector3 _vector;
    private readonly int _integer;
    private readonly string _text;

    private DebugToolValue(DebugToolKind kind, int integer = 0, Vector3 vector = default, string text = null)
    {
        Kind = kind;
        _integer = integer;
        _vector = vector;
        _text = text;
    }

    public DebugToolKind Kind { get; }

    public static DebugToolValue Toggle(bool value) => new(DebugToolKind.Toggle, value ? 1 : 0);

    public static DebugToolValue Number(float value) => new(DebugToolKind.Number, vector: new Vector3(value, 0f, 0f));

    /// <summary>The index of an option of a <see cref="DebugChoice"/>.</summary>
    public static DebugToolValue Choice(int index) => new(DebugToolKind.Choice, index);

    public static DebugToolValue Vector(Vector3 value) => new(DebugToolKind.Vector, vector: value);

    /// <summary>The value of a readout, and the error of a read that failed.</summary>
    public static DebugToolValue Text(string value) => new(DebugToolKind.Readout, text: value);

    /// <summary>What an action reads as: it has no value.</summary>
    internal static DebugToolValue NoValue => new(DebugToolKind.Action);

    public bool AsBool() => Expect(DebugToolKind.Toggle)._integer != 0;

    public float AsNumber() => Expect(DebugToolKind.Number)._vector.X;

    public int AsChoice() => Expect(DebugToolKind.Choice)._integer;

    public Vector3 AsVector() => Expect(DebugToolKind.Vector)._vector;

    public string AsText() => Expect(DebugToolKind.Readout)._text;

    private DebugToolValue Expect(DebugToolKind kind)
        => Kind == kind ? this : throw new InvalidOperationException($"The value is a {Kind}, not a {kind}.");
}
