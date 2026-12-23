namespace CasaEngine.Framework.Animations;

public readonly record struct AnimationEventKeyframe(float TimeSeconds, string EventName)
{
    /// <summary>Sound the engine plays when the event is crossed (ADR-0408); null for an event without sound.</summary>
    public AnimationEventSound Sound { get; init; }
}
