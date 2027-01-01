using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// A simple directional light with direction, diffuse color, specular color and intensity.
/// </summary>
public struct DirectionalLight
{
    public Vector3 Direction;
    public Vector3 DiffuseColor;
    public Vector3 SpecularColor;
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

    public DirectionalLight(Vector3 direction, Vector3 diffuseColor, Vector3 specularColor, float intensity = 1.0f, bool castShadows = false)
    {
        Direction = Vector3.Normalize(direction);
        DiffuseColor = diffuseColor;
        SpecularColor = specularColor;
        Intensity = intensity;
        CastShadows = castShadows;
    }
}
