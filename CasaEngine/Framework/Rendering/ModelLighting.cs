using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// What a model decides of the light it receives (ADR-0608), carried from its submission to its draw. The default value is a model on
/// the default lighting layer, under the ambient of the world.
/// </summary>
internal readonly struct ModelLighting
{
    // Kept as the difference with the default mask, so that the default value is a model that sets nothing.
    private readonly uint _layersFromDefault;

    public ModelLighting(LightingLayers layers, Color? ambientOverride = null)
    {
        _layersFromDefault = (uint)(layers ^ LightingLayers.Default);
        AmbientOverride = ambientOverride;
    }

    /// <summary>The lighting layers of the model: the lights that share one with it reach it.</summary>
    public LightingLayers Layers => (LightingLayers)_layersFromDefault ^ LightingLayers.Default;

    /// <summary>The ambient of the model, a display colour that replaces the one of the world; null keeps the one of the world.</summary>
    public Color? AmbientOverride { get; }

    /// <summary>True when the model sets nothing: the lights of the public arrays of the view and the ambient of the world.</summary>
    public bool IsDefault => _layersFromDefault == 0 && AmbientOverride is null;
}
