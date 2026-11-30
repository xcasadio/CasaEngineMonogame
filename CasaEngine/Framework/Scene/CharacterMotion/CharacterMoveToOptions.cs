using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Scene.CharacterMotion;

public struct CharacterMoveToOptions
{
    public float StoppingDistance { get; set; }

    public float TimeoutSeconds { get; set; }

    public CharacterControlMode ControlMode { get; set; }

    /// <summary>
    /// When greater than 0, the distance at which the request arrives, instead of <see cref="StoppingDistance"/>
    /// (measured on the horizontal plane of the character). When the request follows an entity that has a
    /// <see cref="SolidCylinderComponent"/>, the radius of that solid is added to it. Default 0: <see cref="StoppingDistance"/> is used.
    /// </summary>
    public float ArrivalRadius { get; set; }

    /// <summary>
    /// Walk mesh mode only: when true, a request whose remaining horizontal distance is below one step (the max horizontal
    /// speed times the step duration) ends by walking the walk mesh straight to the target instead of stepping again; the
    /// character then stands on the triangle of arrival. The jump is refused, and the request goes on stepping, when the
    /// walk reaches a wall. The move intent is then always of full length, so that the step is the one of a full speed.
    /// Default false.
    /// </summary>
    public bool JumpToTargetWithinStep { get; set; }

    public static CharacterMoveToOptions Default => new()
    {
        StoppingDistance = 0.1f,
        TimeoutSeconds = 0f,
        ControlMode = CharacterControlMode.Cutscene,
    };

    public void Validate()
    {
        if (StoppingDistance < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(StoppingDistance));
        }

        if (TimeoutSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(TimeoutSeconds));
        }

        if (ArrivalRadius < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(ArrivalRadius));
        }
    }
}