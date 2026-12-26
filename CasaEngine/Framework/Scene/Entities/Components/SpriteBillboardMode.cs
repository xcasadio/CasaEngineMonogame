namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// How a <see cref="StaticSpriteComponent"/> turns toward the camera when it is drawn (ADR-0452), like Godot's
/// <c>SpriteBase3D.billboard</c>. Written in the JSON key <c>billboard</c> by the name of the value.
/// </summary>
public enum SpriteBillboardMode
{
    /// <summary>The sprite is drawn with its world transform (default).</summary>
    None = 0,

    /// <summary>
    /// In each view, the sprite is drawn with the world rotation of the camera of that view in place of its own; its world
    /// position and the lengths of its world axes (its scale) are kept. The transform of the component is not changed.
    /// The mirrors of its scale and of those of its parents are kept.
    /// </summary>
    FaceCamera = 1,
}
