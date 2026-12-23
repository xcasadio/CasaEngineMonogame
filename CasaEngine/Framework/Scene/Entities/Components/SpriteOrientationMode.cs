namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>How a sprite component is turned when it is drawn (ADR-0411).</summary>
public enum SpriteOrientationMode
{
    /// <summary>The sprite is drawn in the XY plane of the world: the orientation of its component is ignored.</summary>
    Planar,

    /// <summary>The sprite follows the whole world transform of its component.</summary>
    World,

    /// <summary>The sprite is parallel to the screen of the view that draws it, its top along the top of the camera.</summary>
    FaceCamera,

    /// <summary>
    /// The sprite stands on the vertical axis of the world and turns about it only, toward the view that draws it.
    /// </summary>
    FaceCameraUpright,
}
