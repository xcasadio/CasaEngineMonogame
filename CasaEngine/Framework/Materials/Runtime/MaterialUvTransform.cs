using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Materials.Runtime;

/// <summary>
/// The texture coordinate transform of one draw (ADR-0324): <c>uv' = uv * Scale + Offset</c>, applied by the static mesh shaders
/// to the vertex coordinates, then the optional wrap inside a sub-rectangle of the textures (ADR-0325), applied per pixel. The
/// default value is the identity with no wrap, so a draw that never sets one is drawn untransformed.
/// </summary>
public readonly struct MaterialUvTransform : IEquatable<MaterialUvTransform>
{
    /// <summary>The identity: scale (1, 1), offset (0, 0).</summary>
    public static readonly Vector4 IdentityScaleOffset = new(1.0f, 1.0f, 0.0f, 0.0f);

    private readonly Vector4 _scaleOffset;
    private readonly Vector4 _wrapRect;
    private readonly Vector4 _wrapClamp;
    private readonly bool _isSet;

    public MaterialUvTransform(Vector2 scale, Vector2 offset)
        : this(scale, offset, Vector4.Zero, Vector4.Zero)
    {
    }

    /// <param name="scale">Scale of the vertex texture coordinates.</param>
    /// <param name="offset">Offset added after the scale.</param>
    /// <param name="wrapRect">xy = minimum, zw = size of the wrap sub-rectangle; a size of zero means no wrap.</param>
    /// <param name="wrapClamp">xy = lower bound, zw = upper bound of the wrapped coordinate.</param>
    public MaterialUvTransform(Vector2 scale, Vector2 offset, Vector4 wrapRect, Vector4 wrapClamp)
    {
        _scaleOffset = new Vector4(scale.X, scale.Y, offset.X, offset.Y);
        bool wraps = wrapRect.Z > 0.0f && wrapRect.W > 0.0f;
        _wrapRect = wraps ? wrapRect : Vector4.Zero;
        _wrapClamp = wraps ? wrapClamp : Vector4.Zero;
        _isSet = true;
    }

    /// <summary>The identity transform with no wrap (also the default value of the struct).</summary>
    public static MaterialUvTransform Identity => default;

    /// <summary>xy = scale, zw = offset: the value of the shader constant <c>UvTransform</c>.</summary>
    public Vector4 ScaleOffset => _isSet ? _scaleOffset : IdentityScaleOffset;

    public Vector2 Scale => new(ScaleOffset.X, ScaleOffset.Y);

    public Vector2 Offset => new(ScaleOffset.Z, ScaleOffset.W);

    /// <summary>xy = minimum, zw = size of the wrap sub-rectangle, zero when nothing wraps: the shader constant <c>UvWrapRect</c>.</summary>
    public Vector4 WrapRect => _wrapRect;

    /// <summary>xy = lower bound, zw = upper bound of the wrapped coordinate: the shader constant <c>UvWrapClamp</c>.</summary>
    public Vector4 WrapClamp => _wrapClamp;

    /// <summary>True when the coordinates wrap inside a sub-rectangle.</summary>
    public bool Wraps => _wrapRect.Z > 0.0f;

    public bool Equals(MaterialUvTransform other)
        => ScaleOffset.Equals(other.ScaleOffset) && _wrapRect.Equals(other._wrapRect) && _wrapClamp.Equals(other._wrapClamp);

    public override bool Equals(object obj) => obj is MaterialUvTransform other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(ScaleOffset, _wrapRect, _wrapClamp);

    public static bool operator ==(MaterialUvTransform left, MaterialUvTransform right) => left.Equals(right);

    public static bool operator !=(MaterialUvTransform left, MaterialUvTransform right) => !left.Equals(right);
}
