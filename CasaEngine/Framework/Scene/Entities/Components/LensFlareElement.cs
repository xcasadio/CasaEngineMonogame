using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// One sprite of a <see cref="LensFlareComponent"/>: a texture drawn additively on the line that joins the flare source to
/// the centre of the view (ADR-0261).
/// </summary>
public class LensFlareElement
{
    public LensFlareElement()
    {
    }

    public LensFlareElement(LensFlareElement other)
    {
        ArgumentNullException.ThrowIfNull(other);

        TextureAssetId = other.TextureAssetId;
        Position = other.Position;
        Scale = other.Scale;
        Color = other.Color;
        Intensity = other.Intensity;
        FadesAtScreenEdge = other.FadesAtScreenEdge;
    }

    /// <summary>Identifier of the <c>Texture</c> asset drawn.</summary>
    public Guid TextureAssetId { get; set; }

    /// <summary>Place on the line: 1 on the source, 0 on the centre of the view, negative on the opposite side.</summary>
    public float Position { get; set; }

    /// <summary>Side of the sprite, as a factor of the reference size of the component.</summary>
    public float Scale { get; set; }

    /// <summary>Tint (RGB) and opacity (A).</summary>
    public Color Color { get; set; } = Color.White;

    /// <summary>Factor of the opacity, 1 by default.</summary>
    public float Intensity { get; set; } = 1f;

    /// <summary>True (the default) when the element fades out as the source nears the edge of the view.</summary>
    public bool FadesAtScreenEdge { get; set; } = true;
}
