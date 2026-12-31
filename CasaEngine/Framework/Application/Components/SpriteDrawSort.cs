using CasaEngine.Framework.Rendering.Depth;

namespace CasaEngine.Framework.Application.Components;

/// <summary>
/// What places a sprite among the others in the order they are drawn. The renderer sorts its queue by it, and the editor the
/// sprites under a click. <paramref name="ViewDepth"/> counts for translucent sprites, <paramref name="Z"/> for the others.
/// </summary>
internal readonly record struct SpriteDrawSort(
    bool HasSortKey,
    RenderSortKey2D SortKey,
    bool Translucent,
    int DrawOrder,
    float ViewDepth,
    float Z)
{
    /// <summary>
    /// Negative when <paramref name="x"/> is drawn before <paramref name="y"/>, 0 when only their submission tells them apart.
    /// </summary>
    // ADR-0571: one sequence of criteria for the whole queue, so the entries have a total order whatever the mix of entries with
    // and without a sort key (these carry the default key). CompareTo also gives a place to a position that is not a number.
    public static int Compare(in SpriteDrawSort x, in SpriteDrawSort y)
    {
        if (x.HasSortKey || y.HasSortKey)
        {
            var key = x.SortKey.CompareTo(y.SortKey);
            if (key != 0)
            {
                return key;
            }
        }

        // ADR-0170: at an equal key the translucent entries come after the others.
        if (x.Translucent != y.Translucent)
        {
            return x.Translucent ? 1 : -1;
        }

        int order;
        if (x.Translucent)
        {
            // The draw order is a priority; then the farthest in the view first, as for the translucent meshes.
            order = x.DrawOrder.CompareTo(y.DrawOrder);
            return order != 0 ? order : x.ViewDepth.CompareTo(y.ViewDepth);
        }

        // ADR-0131: the larger z first, then the smaller draw order.
        order = y.Z.CompareTo(x.Z);
        return order != 0 ? order : x.DrawOrder.CompareTo(y.DrawOrder);
    }
}
