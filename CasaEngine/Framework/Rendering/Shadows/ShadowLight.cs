using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Shadows;

public enum ShadowLightType
{
    Directional,
    Spot,
    Point,
}

/// <summary>
/// Runtime description of one visible light that owns a shadow projection in the forward pipeline.
/// </summary>
public readonly struct ShadowLight
{
    public ShadowLight(
        ShadowLightType type,
        int lightIndex,
        Matrix lightViewProjection,
        Rectangle atlasViewport,
        float depthBias,
        float normalBias,
        float linearDepthNear = 0.0f,
        float linearDepthScale = 0.0f)
    {
        Type = type;
        LightIndex = lightIndex;
        LightViewProjection = lightViewProjection;
        AtlasViewport = atlasViewport;
        DepthBias = depthBias;
        NormalBias = normalBias;
        LinearDepthNear = linearDepthNear;
        LinearDepthScale = linearDepthScale;
    }

    public ShadowLightType Type { get; }

    /// <summary>
    /// Rank of the light among all the directional lights of the view, in the order of the world. It is its index in
    /// <see cref="LightingContext.DirectionalLights"/> as long as the lights before it are all on the default lighting layer.
    /// </summary>
    public int LightIndex { get; }

    public Matrix LightViewProjection { get; }

    public Rectangle AtlasViewport { get; }

    public float DepthBias { get; }

    public float NormalBias { get; }

    /// <summary>
    /// Perspective shadow map only: the distance from the light along the view axis (clip <c>w</c>) that maps to a stored depth
    /// of 0. The casters write <c>(w - LinearDepthNear) * LinearDepthScale</c> and the receiver compares the same value.
    /// </summary>
    public float LinearDepthNear { get; }

    /// <summary>
    /// <c>1 / (far plane - near plane)</c> of a perspective shadow map. 0 (default, and always 0 for an orthographic map) means
    /// the casters and the receiver keep the post-projection depth.
    /// </summary>
    public float LinearDepthScale { get; }
}