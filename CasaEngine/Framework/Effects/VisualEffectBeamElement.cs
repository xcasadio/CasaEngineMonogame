using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Models;

namespace CasaEngine.Framework.Effects;

/// <summary>How the texture of a beam is laid along it (ADR-0416).</summary>
public enum VisualEffectBeamTextureMode
{
    /// <summary>The texture is stretched once from the first end to the second one.</summary>
    Stretch,

    /// <summary>Each segment shows the whole texture, and carries it along when the shape scrolls.</summary>
    RepeatPerSegment,

    /// <summary>The texture is repeated every <see cref="VisualEffectBeamElement.TextureTileLength"/> metres from the first end.</summary>
    Tile,
}

/// <summary>
/// The branches of a beam (ADR-0416): each one leaves from the drawn line of the beam, takes its colour there and tapers to nothing.
/// </summary>
public sealed class VisualEffectBeamBranches
{
    /// <summary>The most branches a beam can have.</summary>
    public const int MaxCount = 8;

    public const float DefaultLengthMin = 0.2f;
    public const float DefaultLengthMax = 0.4f;
    public const float DefaultAngleDegrees = 30f;
    public const int DefaultSegments = 6;
    public const float DefaultWidthScale = 0.5f;

    /// <summary>How many branches, 1 to <see cref="MaxCount"/>. Required.</summary>
    public int Count { get; set; }

    /// <summary>The shortest length of a branch, as a part of the length of the beam, above 0 and at most 1.</summary>
    public float LengthMin { get; set; } = DefaultLengthMin;

    /// <summary>The longest length of a branch, as a part of the length of the beam, <see cref="LengthMin"/> to 1.</summary>
    public float LengthMax { get; set; } = DefaultLengthMax;

    /// <summary>The largest angle between a branch and the beam, in degrees, 0 to 90.</summary>
    public float AngleDegrees { get; set; } = DefaultAngleDegrees;

    /// <summary>How many segments a branch has, 1 to <see cref="VisualEffectBeamElement.MaxSegments"/>.</summary>
    public int Segments { get; set; } = DefaultSegments;

    /// <summary>The width of a branch at its start, as a part of the width of the beam there, above 0 and at most 1.</summary>
    public float WidthScale { get; set; } = DefaultWidthScale;
}

/// <summary>
/// A ribbon that faces the camera, drawn between two anchors at the same instant (ADR-0416): a ray, an electric arc, a bolt. Its
/// shape is a pure function of the seed of the play, of the rank of the element and of the time since its declared start.
/// </summary>
public sealed class VisualEffectBeamElement : VisualEffectElement, IVisualEffectTwoAnchorElement
{
    /// <summary>The most segments a beam or a branch can have.</summary>
    public const int MaxSegments = 64;

    /// <summary>The segments a beam has when the file does not say.</summary>
    public const int DefaultSegments = 16;

    public override VisualEffectElementType Type => VisualEffectElementType.Beam;

    /// <summary>The first end, or null to take the anchor of the action. It takes neither a camera nor the rotation of a bone.</summary>
    public EffectAnchorData? Anchor { get; set; }

    /// <summary>The second end. Required. It takes neither a camera, nor the rotation of a bone, nor a bone walk.</summary>
    public EffectAnchorData? EndAnchor { get; set; }

    /// <summary>How many equal parts the line is cut into, 1 to <see cref="MaxSegments"/>, 2 or more with <see cref="Branches"/>.</summary>
    public int Segments { get; set; } = DefaultSegments;

    /// <summary>The width of the ribbon, in metres, above 0. Required.</summary>
    public float Width { get; set; }

    /// <summary>The factor of the width along the beam, 0 at its first end and 1 at the second one, or null for the same width.</summary>
    public FloatCurve? WidthOverLength { get; set; }

    /// <summary>The colour along the beam, 0 at its first end and 1 at the second one, or null for white.</summary>
    public ColorGradient? ColorOverLength { get; set; }

    /// <summary>How far a point is moved off the line at most, in metres, 0 or more. The two ends never move.</summary>
    public float Jitter { get; set; }

    /// <summary>The time between two shapes, in seconds, or 0 to keep the same one.</summary>
    public double JitterIntervalSeconds { get; set; }

    /// <summary>True eases each point from one shape to the next, on its own phase; false changes the whole shape at once.</summary>
    public bool JitterSmooth { get; set; }

    /// <summary>How fast the points travel along the beam, in lengths of the beam per second; below 0 towards the first end.</summary>
    public float JitterScrollSpeed { get; set; }

    /// <summary>The branches, or null for none.</summary>
    public VisualEffectBeamBranches? Branches { get; set; }

    /// <summary>The asset id of the texture, u along the beam, or null for a white ribbon.</summary>
    public Guid? TextureAssetId { get; set; }

    /// <summary>How the texture is laid along the beam.</summary>
    public VisualEffectBeamTextureMode TextureMode { get; set; }

    /// <summary>The length one texture covers with <see cref="VisualEffectBeamTextureMode.Tile"/>, in metres, above 0; null in the other modes.</summary>
    public float? TextureTileLength { get; set; }

    /// <summary>The blend mode the beam starts with; a <c>blend</c> track changes it.</summary>
    public RiggedMaterialBlendMode Blend { get; set; } = RiggedMaterialBlendMode.Alpha;
}
