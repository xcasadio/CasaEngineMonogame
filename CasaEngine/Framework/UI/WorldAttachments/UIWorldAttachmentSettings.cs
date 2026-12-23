using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>What an element attached to the world does when its anchor point goes out of the window of its screen (ADR-0399).</summary>
public enum UIWorldAttachmentBoundsMode
{
    /// <summary>The element follows its point, even out of the window.</summary>
    None,

    /// <summary>The point is held inside the window minus the margins.</summary>
    Clamp,

    /// <summary>The element is hidden while the point is outside the window minus the margins.</summary>
    Hide,
}

/// <summary>What becomes of an element attached to the world when the entity or the skeleton it follows is gone (ADR-0399).</summary>
public enum UIWorldTargetLostMode
{
    /// <summary>The element is hidden.</summary>
    Hide,

    /// <summary>The element stays on the last point that was read, projected again on each frame.</summary>
    Keep,
}

/// <summary>The margins, in design pixels, that <see cref="UIWorldAttachmentBoundsMode"/> takes off the window.</summary>
public readonly record struct UIWorldAttachmentMargins(float Left, float Top, float Right, float Bottom);

/// <summary>
/// How an element of a screen is placed on the point of the world it is attached to (ADR-0399): the values of an entry of
/// <c>world_attachments</c>, without the names.
/// </summary>
/// <param name="Pivot">The point of the element put on the anchor point: (0, 0) is its top-left corner, (1, 1) its bottom-right one.</param>
/// <param name="Offset">Added to the anchor point, in design pixels, positive to the right and down.</param>
/// <param name="BoundsMode">What happens when the anchor point, offset included, goes out of the window.</param>
/// <param name="Margins">Taken off the window by <paramref name="BoundsMode"/>.</param>
/// <param name="WhenTargetLost">What happens when the entity or the skeleton followed is gone.</param>
public readonly record struct UIWorldAttachmentSettings(
    Vector2 Pivot,
    Vector2 Offset,
    UIWorldAttachmentBoundsMode BoundsMode,
    UIWorldAttachmentMargins Margins,
    UIWorldTargetLostMode WhenTargetLost)
{
    /// <summary>The values of an entry that only names its element: centred on the point, no bounds, hidden without its target.</summary>
    public static UIWorldAttachmentSettings Default { get; } = new(
        new Vector2(0.5f), Vector2.Zero, UIWorldAttachmentBoundsMode.None, default, UIWorldTargetLostMode.Hide);
}
