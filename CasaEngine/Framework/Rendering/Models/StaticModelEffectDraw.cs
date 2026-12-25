using CasaEngine.Core.Logging;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Captures;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// How a static model is drawn while an effect plays it (ADR-0351 P10): without lighting, with the vertex colours of its
/// meshes, in a blend mode, with an opacity, a colour multiplier and a base tint (ADR-0296). Set on
/// <see cref="Scene.Entities.Components.StaticModelComponent.EffectDraw"/>, it replaces the material of every slot of the
/// model by a <see cref="StaticEffectMaterial"/> that keeps the texture, the colour factor, the sampler and the rasterizer of
/// the original. Runtime only: it is not serialized, nor copied with the component.
/// </summary>
/// <remarks>
/// The values are read at each draw, so changing them every frame allocates nothing. The effect material of an original
/// material is created the first time it is drawn.
/// </remarks>
public sealed class StaticModelEffectDraw
{
    private readonly Dictionary<MaterialBase, StaticEffectMaterial> _materials = new(ReferenceEqualityComparer.Instance);
    private float _opacity = 1.0f;
    private float _baseTintAmount;
    private Vector3 _colorMultiplier = Vector3.One;
    private Vector3 _colorIntensity = Vector3.One;
    private Vector3 _baseTintColor = Vector3.One;
    private bool _disposedOverrideReported;
    private Texture2D _textureOverride;
    private SceneCapture _image;
    private bool _showsImage;

    /// <summary>The UV transform that draws the whole texture: scale 1, offset 0.</summary>
    public static readonly Vector4 IdentityUvTransform = new(1f, 1f, 0f, 0f);

    /// <summary>How the model combines with the target. Default <see cref="RiggedMaterialBlendMode.Alpha"/>.</summary>
    public RiggedMaterialBlendMode BlendMode { get; set; } = RiggedMaterialBlendMode.Alpha;

    /// <summary>
    /// True draws the model as an opaque surface, with the depth, the depth warp and the fog of the scenery (ADR-0413), and without
    /// reading <see cref="BlendMode"/> nor <see cref="Opacity"/>; false, the default, blends it over the scene.
    /// </summary>
    public bool IsOpaque { get; set; }

    /// <summary>
    /// Multiplies the coverage of the model, from 0 to 1 (default 1), so for the additive and subtractive modes it weights the
    /// contribution. Clamped to [0, 1]; a NaN becomes 0.
    /// </summary>
    public float Opacity
    {
        get => _opacity;
        set => _opacity = float.IsNaN(value) ? 0.0f : Math.Clamp(value, 0.0f, 1.0f);
    }

    /// <summary>
    /// The colour the colour of every pixel is multiplied by, after the vertex colour (display colour, default white). Components
    /// are brought to 0 or more with no upper bound; a NaN or infinite component becomes 0.
    /// </summary>
    public Vector3 ColorMultiplier
    {
        get => _colorMultiplier;
        set => _colorMultiplier = Normalize(value);
    }

    /// <summary>
    /// The HDR factor of the colour of a particle drawn as a mesh, kept apart from its 8-bit colour in
    /// <see cref="ColorMultiplier"/> (ADR-0397 R1): the intensity k of the draw is that of this factor, so the particle has the
    /// value it has as a quad. Default (1, 1, 1); same bounds as <see cref="ColorMultiplier"/>. Not a state of a step: the
    /// particle renderer sets it before each draw.
    /// </summary>
    public Vector3 ColorIntensity
    {
        get => _colorIntensity;
        set => _colorIntensity = Normalize(value);
    }

    /// <summary>
    /// The colour the modulation colour of every pixel tends to by <see cref="BaseTintAmount"/>, before its product with the
    /// texture (ADR-0296). Default white; same bounds as <see cref="ColorMultiplier"/>.
    /// </summary>
    public Vector3 BaseTintColor
    {
        get => _baseTintColor;
        set => _baseTintColor = Normalize(value);
    }

    /// <summary>How far the modulation goes towards <see cref="BaseTintColor"/>, 0 (default) to 1. Clamped; a NaN becomes 0.</summary>
    public float BaseTintAmount
    {
        get => _baseTintAmount;
        set => _baseTintAmount = float.IsNaN(value) ? 0.0f : Math.Clamp(value, 0.0f, 1.0f);
    }

    /// <summary>True draws both faces of every triangle; false keeps the rasterizer of the original material.</summary>
    public bool DoubleSided { get; set; }

    /// <summary>
    /// The transform of the UV of every textured slot, scale in xy and offset in zw: the cell of an atlas a flipbook shows
    /// (ADR-0384) or the offset of a scrolling texture (ADR-0414). <see cref="IdentityUvTransform"/> by default.
    /// </summary>
    public Vector4 UvTransform { get; set; } = IdentityUvTransform;

    /// <summary>How each view changes the place of the model (ADR-0412); null, the default, draws it where it is.</summary>
    internal ViewPlacement ViewPlacement { get; set; }

    /// <summary>
    /// The time of the morph clip the model plays (ADR-0410), in seconds that go on past the end of the clip; 0 when it plays none.
    /// </summary>
    internal double MorphTime { get; set; }

    /// <summary>The time of the morph clip to draw: the one of the drawn state of the element inside a render scope, else the logic one.</summary>
    internal double DrawnMorphTime => RenderState != null && RenderState.TryGetDrawnValues(out var drawn) ? drawn.MorphTime : MorphTime;

    /// <summary>
    /// A texture produced by the running game that replaces the base texture of every slot of the model, an untextured slot
    /// included, from the next draw on (ADR-0414); null, the default, draws the model with its own textures. The colour factor,
    /// the sampler and the coordinates of the model are kept, and the texture is read in display colours as any base texture.
    /// Whoever sets it owns it: it is neither copied nor disposed here, it must live as long as it is drawn, and it cannot be the
    /// target being drawn. Once disposed, the model takes its own textures back and one warning is written.
    /// </summary>
    public Texture2D TextureOverride
    {
        get => _textureOverride;
        set
        {
            if (!ReferenceEquals(_textureOverride, value))
            {
                _textureOverride = value;
                _disposedOverrideReported = false;
            }
        }
    }

    /// <summary>
    /// Shows <paramref name="image"/> on every slot of the model in place of its textures (ADR-0413). It is read at each draw, with the
    /// colours it was taken in; the model is not drawn while there is none to show, nor ever when <paramref name="image"/> is null.
    /// </summary>
    internal void ShowImage(SceneCapture image)
    {
        _image = image;
        _showsImage = true;
    }

    /// <summary>
    /// The drawn state of the effect element this draw belongs to, when the element is drawn at the render time of a clock
    /// (ADR-0378); null otherwise, and the values above are drawn as they are.
    /// </summary>
    internal Effects.EffectElementRenderState RenderState { get; set; }

    /// <summary>The values set on this object, as the logic left them.</summary>
    internal StaticModelEffectDrawValues LogicValues => new(BlendMode, _opacity, _colorMultiplier, _baseTintColor, _baseTintAmount, UvTransform, MorphTime);

    /// <summary>False when the element is drawn on a clock and its drawn state hides it (ADR-0378), or while its image is missing (ADR-0413).</summary>
    internal bool IsDrawn => (RenderState == null || RenderState.IsDrawnVisible) && (!_showsImage || _image?.Texture != null)
        && ViewPlacement is not { IsPlaced: false };

    /// <summary>
    /// The effect material that draws <paramref name="source"/> now: created at the first call for a material, then the same
    /// instance, with the values of this object and the texture, colour factor, sampler and rasterizer of the source copied
    /// in. Called by the static mesh renderer for every drawn slot.
    /// </summary>
    internal StaticEffectMaterial Resolve(MaterialBase source)
    {
        if (!_materials.TryGetValue(source, out var material))
        {
            material = new StaticEffectMaterial();
            _materials.Add(source, material);
        }

        Texture2D texture;
        Color factor;
        switch (source)
        {
            case LitDiffuseMaterial diffuse:
                texture = diffuse.BasColor;
                factor = diffuse.DiffuseColor;
                break;
            case LitPbrMaterial pbr:
                texture = pbr.BaseColorTexture;
                factor = pbr.BaseColor;
                break;
            case UnlitTextureMaterial unlit:
                texture = unlit.BasColor;
                factor = unlit.Tint;
                break;
            default:
                texture = null;
                factor = Color.White;
                break;
        }

        Texture2D image = _image?.Texture;
        if (image != null)
        {
            texture = image;
        }
        else if (_textureOverride != null)
        {
            if (!_textureOverride.IsDisposed)
            {
                texture = _textureOverride;
            }
            else if (!_disposedOverrideReported)
            {
                _disposedOverrideReported = true;
                Logs.WriteWarning("The texture override of an effect draw was disposed while the model is still drawn: the model takes its own textures back.");
            }
        }

        StaticModelEffectDrawValues values = RenderState != null && RenderState.TryGetDrawnValues(out var drawn) ? drawn : LogicValues;
        material.BasColor = texture;
        material.TextureIsLinear = image != null && _image.IsLinear;
        material.TextureIsPremultiplied = image != null && _image.Description.Background == null;
        material.SamplerState = source.SamplerState;
        material.RasterizerState = DoubleSided ? RasterizerState.CullNone : source.RasterizerState;
        if (IsOpaque)
        {
            material.SetOpaque(cutsOut: image == null);
            // The item carries the transform to the colour and the depth passes.
            material.UvScale = new Vector2(values.UvTransform.X, values.UvTransform.Y);
            material.UvOffset = new Vector2(values.UvTransform.Z, values.UvTransform.W);
        }
        else
        {
            material.SetBlended(values.BlendMode);
        }

        material.Opacity = values.Opacity;
        material.BaseTintColor = values.BaseTintColor;
        material.BaseTintAmount = values.BaseTintAmount;
        material.UvTransform = values.UvTransform;

        // ADR-0397: an HDR colour c reaches the shader as c / k with k = max(1, max(c)), and the decoded colour is multiplied by
        // lerp(k, 1, base tint amount). The colour multiplier and the intensity each have their own k, so a particle drawn as a
        // mesh takes its k from its factor alone (R1). For colours up to 1 both k are 1 and every number below is the one it was.
        float colorK = HdrIntensity(values.ColorMultiplier);
        float intensityK = HdrIntensity(_colorIntensity);
        float k = colorK * intensityK;
        material.Modulation = new Vector4(
            values.ColorMultiplier.X / colorK * (_colorIntensity.X / intensityK) * factor.R / 255.0f,
            values.ColorMultiplier.Y / colorK * (_colorIntensity.Y / intensityK) * factor.G / 255.0f,
            values.ColorMultiplier.Z / colorK * (_colorIntensity.Z / intensityK) * factor.B / 255.0f,
            factor.A / 255.0f);
        material.ColorIntensity = k + (1.0f - k) * values.BaseTintAmount;
        return material;
    }

    /// <summary>The intensity of an HDR colour: its largest component, at least 1 (ADR-0397).</summary>
    internal static float HdrIntensity(Vector3 color) => MathF.Max(1.0f, MathF.Max(color.X, MathF.Max(color.Y, color.Z)));

    private static Vector3 Normalize(Vector3 value)
        => new(NormalizeComponent(value.X), NormalizeComponent(value.Y), NormalizeComponent(value.Z));

    private static float NormalizeComponent(float value)
        => float.IsFinite(value) ? Math.Max(value, 0.0f) : 0.0f;
}

/// <summary>The values of a <see cref="StaticModelEffectDraw"/> that change while an effect plays, as one state of a step (ADR-0378).</summary>
internal readonly record struct StaticModelEffectDrawValues(
    RiggedMaterialBlendMode BlendMode,
    float Opacity,
    Vector3 ColorMultiplier,
    Vector3 BaseTintColor,
    float BaseTintAmount,
    Vector4 UvTransform,
    double MorphTime);
