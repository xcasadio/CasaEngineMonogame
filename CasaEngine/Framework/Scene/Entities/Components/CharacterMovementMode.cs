namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>How a character controller moves its entity (ADR-0418). Serialized as <c>movement_mode</c>, omitted at its default.</summary>
public enum CharacterMovementMode
{
    /// <summary>On the ground, with gravity, jumps and steps, as <see cref="CharacterControllerSettings.FieldMoveMode"/> says.</summary>
    Walking = 0,

    /// <summary>In three dimensions, without gravity nor ground, against the physics volumes only.</summary>
    Flying = 1,
}
