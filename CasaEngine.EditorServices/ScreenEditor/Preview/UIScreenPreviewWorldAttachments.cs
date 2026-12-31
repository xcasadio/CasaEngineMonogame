using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.ScreenEditor.Preview;

/// <summary>
/// The elements a previewed screen can attach to the world (<c>world_attachments</c>, ADR-0435), shown on their preview point
/// with the pivot, the offset and the bounds of the game (<see cref="UIWorldAttachmentPlacement"/>). The names are resolved
/// through the document and the builder's node map, as <see cref="UIScreenPreviewAnimations"/> does. A new preview window takes
/// a new instance.
/// </summary>
public sealed class UIScreenPreviewWorldAttachments
{
    private readonly MGWindow _window;
    private readonly List<Entry> _entries = new();
    private readonly List<string> _errors = new();

    private readonly record struct Entry(UIScreenWorldAttachmentData Data, MGElement Element);

    private UIScreenPreviewWorldAttachments(MGWindow window) => _window = window;

    /// <summary>What the game refuses when it loads the screen, one message per entry.</summary>
    public IReadOnlyList<string> Errors => _errors;

    /// <summary>An instance with no attachment.</summary>
    public static UIScreenPreviewWorldAttachments None { get; } = new(null);

    /// <summary>
    /// Finds the elements of <see cref="UIScreenDocument.WorldAttachments"/> on <paramref name="window"/>, built from
    /// <paramref name="document"/> with <paramref name="nodeMap"/> and not shown yet.
    /// </summary>
    public static UIScreenPreviewWorldAttachments Read(UIScreenDocument document, MGWindow window,
        IReadOnlyDictionary<DocumentNodeId, MGElement> nodeMap)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(nodeMap);

        if (document.WorldAttachments.Count == 0)
        {
            return None;
        }

        var elements = new Dictionary<string, MGElement>(StringComparer.Ordinal);
        if (document.Root != null)
        {
            UIScreenPreviewAnimations.CollectNamedElements(document.Root, nodeMap, elements);
        }

        var result = new UIScreenPreviewWorldAttachments(window);
        foreach (var data in document.WorldAttachments)
        {
            if (!elements.TryGetValue(data.Element, out var element))
            {
                result.Refuse(data, UIWorldAttachmentSlot.UndeclaredReason);
                continue;
            }

            if (UIWorldAttachmentSlot.FindReasonToRefuse(element) is { } reason)
            {
                result.Refuse(data, reason);
            }

            // Shown all the same, so that the author sees what is being corrected. A collapsed element has no size to show, and
            // making it visible would lay the window out again.
            if (element is not MGWindow && element.Visibility != Visibility.Collapsed)
            {
                result._entries.Add(new Entry(data, element));
            }
        }

        result.RefuseNested();
        return result;
    }

    private void Refuse(UIScreenWorldAttachmentData data, string reason) => _errors.Add(UIWorldAttachmentSlot.DescribeRefusal(data.Element, reason));

    private void RefuseNested()
    {
        foreach (var entry in _entries)
        {
            foreach (var other in _entries)
            {
                if (UIWorldAttachmentSlot.IsInside(entry.Element, other.Element))
                {
                    Refuse(entry.Data, UIWorldAttachmentSlot.DescribeNesting(other.Data.Element));
                }
            }
        }
    }

    /// <summary>True when <paramref name="element"/> is shown on a preview point.</summary>
    public bool IsAttached(MGElement element) => _entries.Exists(entry => ReferenceEquals(entry.Element, element));

    /// <summary>
    /// Puts every element on its preview point, or hides it when its bounds do, for the layout the window has now. Lays nothing
    /// out, so it can run before each draw.
    /// </summary>
    /// <param name="layout">The geometry of the preview.</param>
    /// <param name="fillsView">True for a screen with <c>fill_view</c>.</param>
    /// <param name="windowTopLeft">Where the preview puts the window, in screen design pixels; unused with <paramref name="fillsView"/>.</param>
    public void Place(in UIScreenPreviewLayout layout, bool fillsView, Point windowTopLeft)
    {
        if (_entries.Count == 0)
        {
            return;
        }

        var surface = new Rectangle(0, 0, layout.PreviewWidth, layout.PreviewHeight);
        var window = layout.GetWindowInGame(fillsView, windowTopLeft, new Point(_window.WindowWidth, _window.WindowHeight));
        var windowCorner = _window.LayoutBounds.Location - _window.Origin;
        foreach (var (data, element) in _entries)
        {
            // Where the layout of the game puts the element: as far from the corner of its window as here.
            var corner = element.LayoutBounds.Location - element.Origin - windowCorner + window.Origin.ToPoint();
            var bounds = new Rectangle(corner, element.LayoutBounds.Size);
            if (UIWorldAttachmentPlacement.TryPlace(data.PreviewPoint, surface, in window, bounds, data.Settings, out var translation))
            {
                element.RenderTransform.Translation = translation;
                element.Visibility = Visibility.Visible;
            }
            else
            {
                element.Visibility = Visibility.Hidden;
            }
        }
    }

    /// <summary>How far from its layout <see cref="Place"/> draws <paramref name="element"/>, attached or inside an attached one,
    /// in screen design pixels.</summary>
    public Vector2 GetTranslation(MGElement element)
    {
        var translation = Vector2.Zero;
        if (_entries.Count == 0)
        {
            return translation;
        }

        for (var current = element; current != null; current = current.Parent)
        {
            if (IsAttached(current))
            {
                translation += current.RenderTransform.Translation;
            }
        }

        return translation;
    }
}
