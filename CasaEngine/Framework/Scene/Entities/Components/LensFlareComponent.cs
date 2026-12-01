using System.ComponentModel;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// A lens flare in the manner of Unity's: a list of elements drawn additively by <see cref="LensFlareRendererComponent"/>
/// after the tone curve and before the interface, without occlusion (ADR-0186). The source is the world position of the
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

    private LensFlareRendererComponent _registeredRenderer;

    public LensFlareComponent()
    {
    }

    public LensFlareComponent(LensFlareComponent other) : base(other)
    {
        CameraRelative = other.CameraRelative;
        Intensity = other.Intensity;
        Size = other.Size;
        EdgeFadeStart = other.EdgeFadeStart;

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
