using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace Spinner;

/// <summary>Turns its entity around the vertical axis.</summary>
public class SpinnerComponent : EntityComponent, IEntityPolicyDefaultsProvider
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
        // The editor also updates the components of the world being edited: turning there would change what it saves.
        if (Owner?.World?.ExecutionPolicy?.UpdateGameplayScripts == false)
        {
            return;
        }

        // From the elapsed time, so the angle after one second does not depend on the frame rate.
        float degrees = DegreesPerSecond * elapsedTime;
        TurnedDegrees += degrees;
        if (Owner?.RootComponent is { } root)
        {
            root.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(degrees)) * root.LocalOrientation;
        }
    }

    /// <summary>Asks for an update every frame: an entity that only shows a static model gets none.</summary>
    public void ApplyEntityPolicyDefaults(Entity owner, ref EntityPolicyDefaultsBuilder defaults) => defaults.Apply(EntityPolicySet.DynamicDefault);

    public override EntityComponent Clone() => new SpinnerComponent(this);
}
