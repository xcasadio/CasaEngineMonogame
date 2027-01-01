namespace CasaEngine.Framework.Rendering;

/// <summary>
/// What a model decides of the light it receives (ADR-0608), carried from its submission to its draw. The default value is a model on
/// the default lighting layer.
/// </summary>
internal readonly struct ModelLighting
{
    // Kept as the difference with the default mask, so that the default value is a model that sets nothing.
    private readonly uint _layersFromDefault;

    public ModelLighting(LightingLayers layers)
    {
        _layersFromDefault = (uint)(layers ^ LightingLayers.Default);
    }

    /// <summary>The lighting layers of the model: the lights that share one with it reach it.</summary>
    public LightingLayers Layers => (LightingLayers)_layersFromDefault ^ LightingLayers.Default;

    /// <summary>True when the model is lit by the lights of the public arrays of the view, as one that sets nothing.</summary>
    public bool UsesDefaultLights => _layersFromDefault == 0;
}
