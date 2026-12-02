using System.ComponentModel;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// A lens flare in the manner of Unity's: a list of elements drawn additively by <see cref="LensFlareRendererComponent"/>
/// after the tone curve and before the interface (ADR-0186), occluded by the geometry of the scene only when
/// <see cref="Occlusion"/> is set (ADR-0187). The source is the world position of the
/// component, or an offset from the camera of the view when <see cref="CameraRelative"/> is set (a sun). The component
/// registers with the renderer in <see cref="OnEnable"/> and leaves it in <see cref="OnDisable"/> (ADR-0180, ADR-0182);
/// the renderer draws it while its entity is visible in the hierarchy.
/// </summary>
/// <remarks>
/// The settings carry no <c>[SerializedProperty]</c>: the editor writes them in a case of its own, which also writes the
/// list of elements (a list is not a serialized property).
/// </remarks>
[DisplayName("Lens Flare")]
public class LensFlareComponent : SceneComponent
{
    /// <summary>Default reference size, as a fraction of the view width.</summary>
    public const float DefaultSize = 0.25f;

    /// <summary>Default side of the occlusion test square, as a fraction of the reference size.</summary>
    public const float DefaultOcclusionSize = 0.2f;

    /// <summary>Default rate of the fade of the visibility, per second (about a tenth of the gap per frame at 60 frames per second).</summary>
    public const float DefaultOcclusionFadeSpeed = 6.3f;

    /// <summary>Smallest <see cref="OcclusionSize"/>: the editor could otherwise save a value that <see cref="Load"/> refuses.</summary>
    public const float MinimumOcclusionSize = 0.001f;

    private LensFlareRendererComponent _registeredRenderer;
    private float _occlusionSize = DefaultOcclusionSize;
    private float _occlusionFadeSpeed = DefaultOcclusionFadeSpeed;

    public LensFlareComponent()
    {
    }

    public LensFlareComponent(LensFlareComponent other) : base(other)
    {
        CameraRelative = other.CameraRelative;
        Intensity = other.Intensity;
        Size = other.Size;
        EdgeFadeStart = other.EdgeFadeStart;
        Occlusion = other.Occlusion;
        OcclusionSize = other.OcclusionSize;
        OcclusionFadeSpeed = other.OcclusionFadeSpeed;

        foreach (LensFlareElement element in other.Elements)
        {
            Elements.Add(element == null ? null : new LensFlareElement(element));
        }
    }

    /// <summary>When true, the world position of the component is an offset from the camera of the view.</summary>
    public bool CameraRelative { get; set; }

    /// <summary>Factor of the opacity of every element (1 by default); at zero or less nothing is drawn.</summary>
    public float Intensity { get; set; } = 1f;

    /// <summary>Reference size of the elements, as a fraction of the view width (0.25 by default).</summary>
    public float Size { get; set; } = DefaultSize;

    /// <summary>
    /// Distance from the centre of the view, as a fraction of its height, where the elements that fade start to fade;
    /// their opacity reaches zero at twice that distance. 0 (the default): no fade.
    /// </summary>
    public float EdgeFadeStart { get; set; }

    /// <summary>
    /// When true, the flare fades out while its source is hidden by the geometry of the scene: the renderer counts, with an
    /// occlusion query, the pixels of a small square at the source that pass the depth test, and the share that passes
    /// multiplies the intensity (ADR-0187). False by default: the flare is then drawn as without this feature.
    /// </summary>
    public bool Occlusion { get; set; }

    /// <summary>
    /// Side of the occlusion test square, as a fraction of the reference size of the flare (<see cref="Size"/> times the width
    /// of the view); 0.2 by default. A value below <see cref="MinimumOcclusionSize"/> is raised to it, and a value that is not
    /// finite is replaced by the default, so that what is saved can always be loaded.
    /// </summary>
    public float OcclusionSize
    {
        get => _occlusionSize;
        set => _occlusionSize = float.IsFinite(value) ? MathF.Max(value, MinimumOcclusionSize) : DefaultOcclusionSize;
    }

    /// <summary>
    /// Rate, per second, at which the visibility reaches its measure: each frame it covers the share
    /// <c>1 - exp(-rate * dt)</c> of the gap; 6.3 by default. 0: the visibility follows its measure at once. A negative value is
    /// raised to 0, and a value that is not finite is replaced by the default, so that what is saved can always be loaded.
    /// </summary>
    public float OcclusionFadeSpeed
    {
        get => _occlusionFadeSpeed;
        set => _occlusionFadeSpeed = float.IsFinite(value) ? MathF.Max(value, 0f) : DefaultOcclusionFadeSpeed;
    }

    /// <summary>The elements, drawn in this order.</summary>
    public List<LensFlareElement> Elements { get; } = new();

    /// <summary>The renderer this component is registered with while it is active; null otherwise.</summary>
    internal LensFlareRendererComponent RegisteredRenderer => _registeredRenderer;

    public override LensFlareComponent Clone() => new(this);

    // The life cycle contract alternates the pair (ADR-0180): no idempotence guard, an assertion only.
    protected override void OnEnable()
    {
        base.OnEnable();

        System.Diagnostics.Debug.Assert(_registeredRenderer == null, "LensFlareComponent.OnEnable twice in a row (ADR-0180).");

        var renderer = Owner?.World?.Game?.GetGameComponent<LensFlareRendererComponent>();

        if (renderer == null)
        {
            return;
        }

        renderer.Register(this);
        _registeredRenderer = renderer;
    }

    protected override void OnDisable()
    {
        _registeredRenderer?.Unregister(this);
        _registeredRenderer = null;

        base.OnDisable();
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        if (element.ContainsKey("camera_relative"))
        {
            CameraRelative = ReadBoolean(element, "camera_relative");
        }

        if (element.ContainsKey("intensity"))
        {
            Intensity = ReadSingle(element, "intensity");
        }

        if (element.ContainsKey("size"))
        {
            Size = ReadSingle(element, "size");
        }

        if (element.ContainsKey("edge_fade_start"))
        {
            EdgeFadeStart = ReadSingle(element, "edge_fade_start");
        }

        if (element.ContainsKey("occlusion"))
        {
            Occlusion = ReadBoolean(element, "occlusion");
        }

        if (element.ContainsKey("occlusion_size"))
        {
            float occlusionSize = ReadSingle(element, "occlusion_size");

            if (occlusionSize <= 0f)
            {
                throw new InvalidDataException("LensFlareComponent: 'occlusion_size' must be greater than zero.");
            }

            OcclusionSize = occlusionSize;
        }

        if (element.ContainsKey("occlusion_fade_speed"))
        {
            float occlusionFadeSpeed = ReadSingle(element, "occlusion_fade_speed");

            if (occlusionFadeSpeed < 0f)
            {
                throw new InvalidDataException("LensFlareComponent: 'occlusion_fade_speed' must not be negative.");
            }

            OcclusionFadeSpeed = occlusionFadeSpeed;
        }

        Elements.Clear();

        if (!element.TryGetValue("elements", out JToken elementsToken))
        {
            return;
        }

        if (elementsToken is not JArray elementsNode)
        {
            throw new InvalidDataException("LensFlareComponent: 'elements' must be an array.");
        }

        foreach (JToken elementToken in elementsNode)
        {
            if (elementToken is not JObject elementNode)
            {
                throw new InvalidDataException("LensFlareComponent: every entry of 'elements' must be an object.");
            }

            Elements.Add(LoadElement(elementNode));
        }
    }

    private static LensFlareElement LoadElement(JObject node)
    {
        var element = new LensFlareElement
        {
            TextureAssetId = ReadGuid(node, "texture_asset_id"),
            Position = ReadSingle(node, "position"),
            Scale = ReadSingle(node, "scale"),
            Color = ReadColor(node, "color"),
        };

        if (node.ContainsKey("intensity"))
        {
            element.Intensity = ReadSingle(node, "intensity");
        }

        if (node.ContainsKey("fades_at_screen_edge"))
        {
            element.FadesAtScreenEdge = ReadBoolean(node, "fades_at_screen_edge");
        }

        return element;
    }

    private static JToken ReadRequired(JObject node, string key)
    {
        if (!node.TryGetValue(key, out JToken token) || token.Type == JTokenType.Null)
        {
            throw new InvalidDataException($"LensFlareComponent: the key '{key}' is missing.");
        }

        return token;
    }

    private static float ReadSingle(JObject node, string key)
    {
        JToken token = ReadRequired(node, key);

        if (token.Type is not (JTokenType.Float or JTokenType.Integer))
        {
            throw new InvalidDataException($"LensFlareComponent: '{key}' must be a number.");
        }

        float value = token.Value<float>();

        if (!float.IsFinite(value))
        {
            throw new InvalidDataException($"LensFlareComponent: '{key}' must be a finite number.");
        }

        return value;
    }

    private static bool ReadBoolean(JObject node, string key)
    {
        JToken token = ReadRequired(node, key);

        if (token.Type != JTokenType.Boolean)
        {
            throw new InvalidDataException($"LensFlareComponent: '{key}' must be a boolean.");
        }

        return token.Value<bool>();
    }

    private static Guid ReadGuid(JObject node, string key)
    {
        JToken token = ReadRequired(node, key);

        if (token.Type == JTokenType.Guid)
        {
            return token.Value<Guid>();
        }

        if (token.Type == JTokenType.String && Guid.TryParse(token.Value<string>(), out Guid value))
        {
            return value;
        }

        throw new InvalidDataException($"LensFlareComponent: '{key}' must be a GUID.");
    }

    private static Color ReadColor(JObject node, string key)
    {
        if (ReadRequired(node, key) is not JObject colorNode)
        {
            throw new InvalidDataException($"LensFlareComponent: '{key}' must be an object with r, g, b and a.");
        }

        return new Color(ReadByte(colorNode, "r"), ReadByte(colorNode, "g"), ReadByte(colorNode, "b"), ReadByte(colorNode, "a"));
    }

    private static byte ReadByte(JObject node, string key)
    {
        JToken token = ReadRequired(node, key);

        if (token.Type != JTokenType.Integer)
        {
            throw new InvalidDataException($"LensFlareComponent: the colour channel '{key}' must be an integer.");
        }

        long value = token.Value<long>();

        if (value is < 0 or > 255)
        {
            throw new InvalidDataException($"LensFlareComponent: the colour channel '{key}' must be within 0..255.");
        }

        return (byte)value;
    }
}
