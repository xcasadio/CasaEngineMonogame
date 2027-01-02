namespace CasaEngine.Framework.Materials.Definitions;

/// <summary>How the surface of a material type is drawn: it fixes the render queue, the blending and the depth (ADR-0658).</summary>
public enum MaterialSurfaceMode
{
    Opaque,
    Masked,
    Transparent,
    Additive,
}
