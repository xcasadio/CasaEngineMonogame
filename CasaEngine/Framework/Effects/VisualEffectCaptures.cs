using CasaEngine.Framework.Rendering.Captures;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>What an image of an effect shows (ADR-0568).</summary>
public enum VisualEffectCaptureSource
{
    /// <summary>Entities of the world, or the members of a render group, and nothing else.</summary>
    Entities,
}

/// <summary>The camera an image is taken with (ADR-0568).</summary>
public enum VisualEffectCaptureCameraType
{
    /// <summary>An orthographic camera written in the effect: the default.</summary>
    Declared,

    /// <summary>The camera of the view, on a rectangle parallel to its image plane.</summary>
    View,
}

/// <summary>How often an image is drawn (ADR-0568).</summary>
public enum VisualEffectCaptureUpdate
{
    /// <summary>One time, at <see cref="VisualEffectCapture.StartSeconds"/>: the default.</summary>
    Once,

    /// <summary>At every render, until the last element that shows the image ended.</summary>
    EveryFrame,
}

/// <summary>
/// An image of the scene that the effect takes while it plays (ADR-0568), shown by the <c>mesh</c> elements that name it in
/// <see cref="VisualEffectMeshElement.TextureCapture"/>. Exactly one of <see cref="Targets"/> and <see cref="Group"/> says what it shows.
/// </summary>
public sealed class VisualEffectCapture
{
    /// <summary>The bounds of <see cref="PixelWidth"/> and <see cref="PixelHeight"/>.</summary>
    public const int MinPixelSize = SceneCaptureDescription.MinPixelSize;
    public const int MaxPixelSize = SceneCaptureDescription.MaxPixelSize;

    /// <summary>The name the elements cite. Not empty, unique in the effect.</summary>
    public string Name { get; set; } = string.Empty;

    public VisualEffectCaptureSource Source { get; set; }

    /// <summary>The entities to draw with their descendants, by name or <c>$role</c>, even when they are hidden. Empty with a group.</summary>
    public List<string> Targets { get; } = new();

    /// <summary>The render group whose members are drawn (ADR-0436), read each time the image is drawn, or null.</summary>
    public string? Group { get; set; }

    /// <summary>When the image is taken, in seconds since the start of the effect. Zero or more.</summary>
    public double StartSeconds { get; set; }

    public VisualEffectCaptureCamera Camera { get; set; } = new();

    /// <summary>True keeps the background transparent; false (default) fills it with <see cref="Background"/>.</summary>
    public bool Transparent { get; set; }

    /// <summary>
    /// The display colour (red, green, blue, 0 to 1) shown where the camera sees none of the entities, or null for black. Exclusive with
    /// <see cref="Transparent"/>.
    /// </summary>
    public Vector3? Background { get; set; }

    public VisualEffectCaptureUpdate Update { get; set; }

    /// <summary>The width of the image, 16 to 4096 pixels. Required.</summary>
    public int PixelWidth { get; set; }

    /// <summary>The height of the image, 16 to 4096 pixels. Required.</summary>
    public int PixelHeight { get; set; }
}

/// <summary>
/// The camera of an image. Without rotation a declared camera looks towards -Z with +Y up; at -90 degrees about X it looks down, and
/// the top of the image is towards -Z. With the camera of the view, the anchor and the sizes give a frame: a rectangle centred on the
/// anchor, parallel to the image plane.
/// </summary>
public sealed class VisualEffectCaptureCamera
{
    public VisualEffectCaptureCameraType Type { get; set; }

    /// <summary>
    /// The eye of a declared camera, or the centre of the frame. Required. It is read once at the start of the image, and at every step
    /// with <see cref="EffectAnchorData.Follow"/> for an image drawn at every render. A declared camera turns with the axes the
    /// anchor inherits.
    /// </summary>
    public EffectAnchorData? Anchor { get; set; }

    /// <summary>The rotation of a declared camera, X pitch, Y yaw and Z roll, before the one of its anchor.</summary>
    public Vector3 RotationDegrees { get; set; }

    /// <summary>The width of what the image shows, in metres. Required.</summary>
    public float Width { get; set; }

    /// <summary>The height of what the image shows, in metres. Required.</summary>
    public float Height { get; set; }

    /// <summary>The near plane of a declared camera, in metres, 0 or more. Required, and refused with the camera of the view.</summary>
    public float? Near { get; set; }

    /// <summary>The far plane of a declared camera, in metres, beyond <see cref="Near"/>. Required, and refused with the camera of the view.</summary>
    public float? Far { get; set; }
}

/// <summary>How an effect mesh is drawn (ADR-0568).</summary>
public enum VisualEffectMeshSurface
{
    /// <summary>Blended over the scene, without writing the depth: the default.</summary>
    Transparent,

    /// <summary>
    /// Reads and writes the depth as the scenery does, and drops the pixels whose alpha is below 0.5. It casts and receives no shadow.
    /// </summary>
    Opaque,
}
