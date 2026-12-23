using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace Spinner;

/// <summary>Turns its entity around the vertical axis.</summary>
public class SpinnerComponent : EntityComponent
{
    public SpinnerComponent()
    {
    }

    private SpinnerComponent(SpinnerComponent other)
        : base(other)
    {
        DegreesPerSecond = other.DegreesPerSecond;
    }

    /// <summary>The speed, in degrees per second. Negative turns the other way.</summary>
    [SerializedProperty("degrees_per_second")]
    public float DegreesPerSecond { get; set; } = 45f;

    /// <summary>The angle turned since the component was created, in degrees.</summary>
    public float TurnedDegrees { get; private set; }

    public override void Update(float elapsedTime)
    {
        // From the elapsed time, so the angle after one second does not depend on the frame rate.
        float degrees = DegreesPerSecond * elapsedTime;
        TurnedDegrees += degrees;
        if (Owner?.RootComponent is { } root)
        {
            root.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(degrees)) * root.LocalOrientation;
        }
    }

    public override EntityComponent Clone() => new SpinnerComponent(this);
}
