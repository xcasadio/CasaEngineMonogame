namespace CasaEngine.Framework.Scene.Entities.Components;

public enum CharacterMovementState
{
    Disabled,
    Grounded,
    Falling,
    Jumping,
    Sliding,

    /// <summary>The character is in <see cref="CharacterMovementMode.Flying"/> mode (ADR-0402).</summary>
    Flying
}