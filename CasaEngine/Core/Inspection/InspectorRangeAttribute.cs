namespace CasaEngine.Core.Inspection;

/// <summary>
/// Range of a numeric property in the editor inspector: values typed outside it are clamped, and the inspector may show a slider.
/// Display information only: the runtime does not read it, and the property's own setter still decides which values it accepts
/// (ADR-0308).
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class InspectorRangeAttribute : Attribute
{
    /// <exception cref="ArgumentException"><paramref name="minimum"/> is greater than <paramref name="maximum"/>, or a bound is not a number.</exception>
    public InspectorRangeAttribute(double minimum, double maximum)
    {
        if (double.IsNaN(minimum) || double.IsNaN(maximum))
        {
            throw new ArgumentException("The bounds of an inspector range must be numbers.");
        }

        if (minimum > maximum)
        {
            throw new ArgumentException($"The minimum of an inspector range ({minimum}) is greater than its maximum ({maximum}).");
        }

        Minimum = minimum;
        Maximum = maximum;
    }

    public double Minimum { get; }

    public double Maximum { get; }
}
