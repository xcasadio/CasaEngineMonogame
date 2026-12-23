namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Flying mode of the character controller (<see cref="CharacterMovementMode.Flying"/>, ADR-0402).
/// </summary>
public partial class CharacterControllerComponent
{
    /// <summary>
    /// How the controller moves its entity: a state, like <see cref="ControlMode"/>, changed by <see cref="SetMovementMode"/> and
    /// loaded from <c>movement_mode</c>.
    /// </summary>
    public CharacterMovementMode MovementMode { get; private set; } = CharacterMovementMode.Walking;

    /// <summary>Changes the movement mode. The position, the velocity and the control mode are kept.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a movement mode.</exception>
    public void SetMovementMode(CharacterMovementMode mode)
    {
        if (mode != CharacterMovementMode.Walking && mode != CharacterMovementMode.Flying)
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown character movement mode.");
        }

        MovementMode = mode;
    }
}
