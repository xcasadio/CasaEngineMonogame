using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// A simple point light with position, diffuse/specular colors, range and intensity.
/// </summary>
public struct PointLight
{
    public Vector3 Position;
    public Vector3 DiffuseColor;
    public Vector3 SpecularColor;
    public float Range;
    public float Intensity;
    public bool CastShadows;

    // Kept as the difference with the default mask, so that a light created without one is on the default layer.
    private uint _layersFromDefault;

    /// <summary>The lighting layers this light reaches (ADR-0608); <see cref="Rendering.LightingLayers.Default"/> unless set.</summary>
    public LightingLayers LightingLayers
    {
        readonly get => (LightingLayers)_layersFromDefault ^ LightingLayers.Default;
        set => _layersFromDefault = (uint)(value ^ LightingLayers.Default);
    }

    public PointLight(Vector3 position, Vector3 diffuseColor, Vector3 specularColor, float range, float intensity = 1.0f, bool castShadows = false)
    {
        Position = position;
        DiffuseColor = diffuseColor;
        SpecularColor = specularColor;
        Range = MathF.Max(0.0f, range);
        Intensity = intensity;
        CastShadows = castShadows;
    }
}