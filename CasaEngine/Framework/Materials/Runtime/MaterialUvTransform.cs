using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Materials.Runtime;

/// <summary>
/// The texture coordinate transform of one draw (ADR-0324): <c>uv' = uv * Scale + Offset</c>, applied by the static mesh shaders
/// to the vertex coordinates. The default value is the identity, so a draw that never sets one is drawn untransformed.
/// </summary>
public readonly struct MaterialUvTransform : IEquatable<MaterialUvTransform>
{
    /// <summary>The identity: scale (1, 1), offset (0, 0).</summary>
    public static readonly Vector4 IdentityScaleOffset = new(1.0f, 1.0f, 0.0f, 0.0f);

    private readonly Vector4 _scaleOffset;
    private readonly bool _isSet;

    public MaterialUvTransform(Vector2 scale, Vector2 offset)
    {
        _scaleOffset = new Vector4(scale.X, scale.Y, offset.X, offset.Y);
        _isSet = true;
    }

    /// <summary>The identity transform (also the default value of the struct).</summary>
    public static MaterialUvTransform Identity => default;

    /// <summary>xy = scale, zw = offset: the value of the shader constant <c>UvTransform</c>.</summary>
    public Vector4 ScaleOffset => _isSet ? _scaleOffset : IdentityScaleOffset;

    public Vector2 Scale => new(ScaleOffset.X, ScaleOffset.Y);

    public Vector2 Offset => new(ScaleOffset.Z, ScaleOffset.W);

    public bool Equals(MaterialUvTransform other) => ScaleOffset.Equals(other.ScaleOffset);

    public override bool Equals(object obj) => obj is MaterialUvTransform other && Equals(other);

    public override int GetHashCode() => ScaleOffset.GetHashCode();

    public static bool operator ==(MaterialUvTransform left, MaterialUvTransform right) => left.Equals(right);

    public static bool operator !=(MaterialUvTransform left, MaterialUvTransform right) => !left.Equals(right);
}
