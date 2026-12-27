namespace CasaEngine.Framework.DebugTools;

/// <summary>A number between two bounds, both included.</summary>
public sealed class DebugNumber : DebugTool
{
    public DebugNumber(string id, string title, string category, string help, float minimum, float maximum, string unit,
        Func<float> read, Action<float> write)
        : base(id, title, category, help)
    {
        Minimum = minimum;
        Maximum = maximum;
        Unit = unit ?? string.Empty;
        Read = read ?? throw new ArgumentNullException(nameof(read));
        Write = write ?? throw new ArgumentNullException(nameof(write));
    }

    public override DebugToolKind Kind => DebugToolKind.Number;

    public float Minimum { get; }

    public float Maximum { get; }

    public string Unit { get; }

    internal Func<float> Read { get; }

    internal Action<float> Write { get; }

    internal override string Validate()
        => base.Validate()
           ?? (float.IsFinite(Minimum) && float.IsFinite(Maximum) && Minimum < Maximum
               ? null
               : "The bounds must be finite, the minimum below the maximum.");
}
