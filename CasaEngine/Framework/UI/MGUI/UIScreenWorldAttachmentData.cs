using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI.MGUI;

/// <summary>
/// An entry of <c>world_attachments</c>: an element the game can attach to the world with
/// <see cref="XamlUIScreenBase.AttachToWorld"/>, and how it is placed on its point (ADR-0435).
/// </summary>
public sealed class UIScreenWorldAttachmentData
{
    /// <summary>The point of <see cref="PreviewPoint"/> when the file does not say: the centre of the view.</summary>
    public static Vector2 DefaultPreviewPoint { get; } = new(0.5f);

    /// <summary>Name of the XAML element. The document declares it <c>Hidden</c>.</summary>
    public string Element { get; set; } = string.Empty;

    /// <summary>How the element is placed on its point.</summary>
    public UIWorldAttachmentSettings Settings { get; set; } = UIWorldAttachmentSettings.Default;

    /// <summary>
    /// Where the preview of the screen editor puts the anchor point, from (0, 0), the top-left corner of the view, to (1, 1).
    /// The game never reads it.
    /// </summary>
    public Vector2 PreviewPoint { get; set; } = DefaultPreviewPoint;

    /// <summary>A copy that shares nothing with this one.</summary>
    public UIScreenWorldAttachmentData Clone() => new() { Element = Element, Settings = Settings, PreviewPoint = PreviewPoint };

    /// <summary>True when the two entries would be written the same.</summary>
    public bool HasSameValues(UIScreenWorldAttachmentData other)
        => other != null && Element == other.Element && Settings == other.Settings && PreviewPoint == other.PreviewPoint;
}

/// <summary>The names of <see cref="UIWorldAttachmentBoundsMode"/> and <see cref="UIWorldTargetLostMode"/> in a <c>.uiscreen</c> file.</summary>
public static class UIScreenWorldAttachmentNames
{
    public const string None = "none";
    public const string Clamp = "clamp";
    public const string Hide = "hide";
    public const string Keep = "keep";

    public static string ToName(UIWorldAttachmentBoundsMode mode) => mode switch
    {
        UIWorldAttachmentBoundsMode.Clamp => Clamp,
        UIWorldAttachmentBoundsMode.Hide => Hide,
        _ => None,
    };

    public static string ToName(UIWorldTargetLostMode mode) => mode == UIWorldTargetLostMode.Keep ? Keep : Hide;

    public static bool TryParse(string name, out UIWorldAttachmentBoundsMode mode)
    {
        mode = name switch
        {
            Clamp => UIWorldAttachmentBoundsMode.Clamp,
            Hide => UIWorldAttachmentBoundsMode.Hide,
            _ => UIWorldAttachmentBoundsMode.None,
        };

        return mode != UIWorldAttachmentBoundsMode.None || name == None;
    }

    public static bool TryParse(string name, out UIWorldTargetLostMode mode)
    {
        mode = name == Keep ? UIWorldTargetLostMode.Keep : UIWorldTargetLostMode.Hide;
        return name is Keep or Hide;
    }
}
