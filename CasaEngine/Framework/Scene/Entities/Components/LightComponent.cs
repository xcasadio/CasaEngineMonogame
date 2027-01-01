using System.ComponentModel;
using CasaEngine.Core.Inspection;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

public enum LightType
{
    Directional,
    Point,
    Spot,
}

[DisplayName("Light")]
public class LightComponent : SceneComponent, IRenderLightSource
{
    private float _intensity = 1.0f;
    private float _range = 10.0f;
    private float _innerConeAngleDegrees = 20.0f;
    private float _outerConeAngleDegrees = 35.0f;

    public LightType Type { get; set; } = LightType.Directional;

    public Color Color { get; set; } = Color.White;

    [InspectorAdvanced]
    public Color SpecularColor { get; set; } = Color.White;

    public bool CastShadows { get; set; }

    /// <summary>The lighting layers this light reaches (ADR-0608): the models that share at least one with it.</summary>
    public LightingLayers LightingLayers { get; set; } = LightingLayers.Default;

    [InspectorStep(0.1)]
    public float Intensity
    {
        get => _intensity;
        set => _intensity = MathF.Max(0.0f, value);
    }

    public float Range
    {
        get => _range;
        set => _range = MathF.Max(0.0f, value);
    }

    [InspectorRange(0.0, 89.0)]
    public float InnerConeAngleDegrees
    {
        get => _innerConeAngleDegrees;
        set => _innerConeAngleDegrees = Math.Clamp(value, 0.0f, OuterConeAngleDegrees);
    }

    [InspectorRange(0.0, 89.0)]
    public float OuterConeAngleDegrees
    {
        get => _outerConeAngleDegrees;
        set
        {
            _outerConeAngleDegrees = Math.Clamp(value, 0.0f, 89.0f);
            _innerConeAngleDegrees = Math.Clamp(_innerConeAngleDegrees, 0.0f, _outerConeAngleDegrees);
        }
    }

    [Browsable(false)]
    public Vector3 Direction => Forward;

    [Browsable(false)]
    public Vector3 DiffuseColorVector => Color.ToVector3();

    [Browsable(false)]
    public Vector3 SpecularColorVector => SpecularColor.ToVector3();

    [Browsable(false)]
    public float InnerConeAngleRadians => MathHelper.ToRadians(InnerConeAngleDegrees);

    [Browsable(false)]
    public float OuterConeAngleRadians => MathHelper.ToRadians(OuterConeAngleDegrees);

    public LightComponent()
    {
    }

    protected LightComponent(LightComponent other)
        : base(other)
    {
        Type = other.Type;
        Color = other.Color;
        SpecularColor = other.SpecularColor;
        CastShadows = other.CastShadows;
        LightingLayers = other.LightingLayers;
        _intensity = other._intensity;
        _range = other._range;
        _innerConeAngleDegrees = other._innerConeAngleDegrees;
        _outerConeAngleDegrees = other._outerConeAngleDegrees;
    }

    /// <summary>Draws nothing: its box only marks its place (ADR-0274).</summary>
    internal override bool DrawsContent => false;

    public override LightComponent Clone() => new(this);

    public void AppendLights(LightingContext lightingContext)
    {
        ArgumentNullException.ThrowIfNull(lightingContext);

        if (Intensity <= 0.0f)
        {
            return;
        }

        switch (Type)
        {
            case LightType.Directional:
                AppendDirectionalLight(lightingContext);
                break;

            case LightType.Point:
                AppendPointLight(lightingContext);
                break;

            case LightType.Spot:
                AppendSpotLight(lightingContext);
                break;
        }
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        if (element["light_type"] is JToken lightTypeNode)
        {
            Type = lightTypeNode.GetEnum<LightType>();
        }

        if (element["color"] is JToken colorNode)
        {
            Color = colorNode.GetColor();
        }

        if (element["specular_color"] is JToken specularColorNode)
        {
            SpecularColor = specularColorNode.GetColor();
        }

        if (element["cast_shadows"] is JToken castShadowsNode)
        {
            CastShadows = castShadowsNode.Value<bool>();
        }

        LightingLayers = LightingLayersText.Read(element, $"light '{Name}'");

        if (element["intensity"] is JToken intensityNode)
        {
            Intensity = intensityNode.GetSingle();
        }

        if (element["range"] is JToken rangeNode)
        {
            Range = rangeNode.GetSingle();
        }

        if (element["outer_cone_angle_degrees"] is JToken outerConeAngleNode)
        {
            OuterConeAngleDegrees = outerConeAngleNode.GetSingle();
        }

        if (element["inner_cone_angle_degrees"] is JToken innerConeAngleNode)
        {
            InnerConeAngleDegrees = innerConeAngleNode.GetSingle();
        }
    }

    private void AppendDirectionalLight(LightingContext lightingContext)
    {
        lightingContext.AddDirectionalLight(new DirectionalLight(
            Direction,
            DiffuseColorVector,
            SpecularColorVector,
            Intensity,
            CastShadows)
        {
            LightingLayers = LightingLayers,
        });
    }

    private void AppendPointLight(LightingContext lightingContext)
    {
        if (Range <= 0.0f)
        {
            return;
        }

        lightingContext.AddPointLight(new PointLight(
            Position,
            DiffuseColorVector,
            SpecularColorVector,
            Range,
            Intensity,
            CastShadows)
        {
            LightingLayers = LightingLayers,
        });
    }

    private void AppendSpotLight(LightingContext lightingContext)
    {
        if (Range <= 0.0f || OuterConeAngleRadians <= 0.0f)
        {
            return;
        }

        lightingContext.AddSpotLight(new SpotLight(
            Position,
            Direction,
            DiffuseColorVector,
            SpecularColorVector,
            Range,
            InnerConeAngleRadians,
            OuterConeAngleRadians,
            Intensity,
            CastShadows)
        {
            LightingLayers = LightingLayers,
        });
    }
}