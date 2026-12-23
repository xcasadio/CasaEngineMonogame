using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Animations;

public readonly record struct SkeletonJointDefinition(
    string Name,
    int ParentIndex,
    BoneTransform LocalBindTransform,
    Matrix InverseBindMatrix,
    int SkinPaletteIndex = -1)
{
    /// <summary>
    /// True when the source asset declares the joint an attach point (<c>extras.attach_point</c> of the glTF node,
    /// <c>attach_point</c> of the <c>.skeleton</c>, ADR-0395). It changes neither the palette, the pose nor the skin.
    /// </summary>
    public bool IsDeclaredAttachPoint { get; init; }

    /// <summary>True for a joint out of the skin palette (ADR-0381) or declared an attach point (ADR-0395).</summary>
    public bool IsAttachPoint => SkinPaletteIndex < 0 || IsDeclaredAttachPoint;

    /// <summary>True for a joint of the skin palette that is not a declared attach point.</summary>
    public bool IsSkeletonBone => !IsAttachPoint;
}