namespace CasaEngine.Core.Inspection;

/// <summary>
/// Increment of a numeric property in the editor inspector (dragging, arrow keys, slider). Display information only (ADR-0301).
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class InspectorStepAttribute : Attribute
{
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="step"/> is not a positive finite number.</exception>
    public InspectorStepAttribute(double step)
    {
        if (!(step > 0) || double.IsInfinity(step))
        {
            throw new ArgumentOutOfRangeException(nameof(step), step, "The step of an inspector property must be a positive finite number.");
        }

        Step = step;
    }

    public double Step { get; }
}
