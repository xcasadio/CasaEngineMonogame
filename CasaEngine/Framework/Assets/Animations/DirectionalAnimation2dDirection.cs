namespace CasaEngine.Framework.Assets.Animations;

/// <summary>One view of a <see cref="DirectionalAnimation2dData"/>: the animation shown from an angle around the entity.</summary>
public sealed class DirectionalAnimation2dDirection
{
    /// <summary>
    /// Angle in degrees around the vertical axis of the world, from the forward of the entity to the camera. 0 is a camera in
    /// front of the entity, 90 a camera on its left.
    /// </summary>
    public float AngleDegrees { get; set; }

    /// <summary>Id of the <c>.anim2d</c> asset shown from this angle.</summary>
    public Guid AnimationId { get; set; }

    /// <summary>Mirrors the whole composed animation around the origin of the sprite.</summary>
    public bool FlipX { get; set; }
}
