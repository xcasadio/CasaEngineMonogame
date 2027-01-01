namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The lighting layers of a light or of a model (ADR-0608). A light reaches a model when the two masks share at least one layer.
/// Both are on <see cref="Default"/> unless they say otherwise, so a world that sets nothing is lit as if the layers did not exist.
/// The layers concern the direct light a model receives: neither the ambient, nor the shadows it casts.
/// </summary>
[Flags]
public enum LightingLayers : uint
{
    /// <summary>No layer: a light that reaches nothing, a model that receives no direct light.</summary>
    None = 0,
    Layer1 = 1u << 0,
    Layer2 = 1u << 1,
    Layer3 = 1u << 2,
    Layer4 = 1u << 3,
    Layer5 = 1u << 4,
    Layer6 = 1u << 5,
    Layer7 = 1u << 6,
    Layer8 = 1u << 7,
    Layer9 = 1u << 8,
    Layer10 = 1u << 9,
    Layer11 = 1u << 10,
    Layer12 = 1u << 11,
    Layer13 = 1u << 12,
    Layer14 = 1u << 13,
    Layer15 = 1u << 14,
    Layer16 = 1u << 15,

    /// <summary>The layer of every light and of every model that sets none: the first one.</summary>
    Default = Layer1,

    /// <summary>The sixteen layers.</summary>
    All = 0xFFFF,
}
