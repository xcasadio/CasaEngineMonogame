using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Animation.Targets;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// One entry of <c>world_attachments</c> resolved on the window of a screen (ADR-0435). It lives as long as the screen, attached
/// or not, so attaching allocates nothing.
/// </summary>
internal sealed class UIWorldAttachmentSlot
{
    private readonly UIWorldAnchorReader _reader = new();
    private Vector3 _lastPoint;
    private bool _hasLastPoint;

    private UIWorldAttachmentSlot(UIScreenWorldAttachmentData data, MGElement element)
    {
        Name = data.Element;
        Settings = data.Settings;
        Element = element;

        // MGUI allocates the transform on its first access: not while the game draws.
        Transform = element.RenderTransform;
    }

    public string Name { get; }

    public UIWorldAttachmentSettings Settings { get; }

    public MGElement Element { get; }

    public UIRenderTransform Transform { get; }

    /// <summary>True between an attachment and its end.</summary>
    public bool IsAttached { get; private set; }

    /// <summary>One more on each attachment, so that the handle of a former one is told apart.</summary>
    public int Generation { get; private set; }

    /// <summary>The entity the slot holds, or null.</summary>
    internal Entity Target => _reader.Anchor.Entity;

    /// <summary>Attaches the element, in place of what it was attached to. It shows when the view is next drawn.</summary>
    /// <exception cref="InvalidOperationException">The entity has no such bone. The former attachment is kept.</exception>
    public void Attach(in UIWorldAnchor anchor)
    {
        _reader.Bind(anchor);
        Generation++;
        IsAttached = true;
        _hasLastPoint = false;
    }

    /// <summary>Hides the element and lets go of the entity.</summary>
    public void End()
    {
        if (!IsAttached)
        {
            return;
        }

        IsAttached = false;
        _reader.Release();
        Element.Visibility = Visibility.Hidden;
    }

    /// <summary>Hides the element for this frame, and keeps the attachment.</summary>
    public void HideForThisFrame()
    {
        if (IsAttached)
        {
            Element.Visibility = Visibility.Hidden;
        }
    }

    /// <summary>
    /// Puts the element on its point, seen through <paramref name="viewProjection"/>. Called after the layout and before the draw,
    /// on every frame: it allocates nothing and invalidates no layout.
    /// </summary>
    /// <param name="viewProjection">The camera the view is drawn with.</param>
    /// <param name="surface">The bounds of the desktop of the view.</param>
    /// <param name="screenDescription">Names the screen in a warning.</param>
    public void Place(in Matrix viewProjection, Rectangle surface, string screenDescription)
    {
        if (!IsAttached)
        {
            return;
        }

        if (TryReadPoint(screenDescription, out var point)
            && UIWorldAttachmentPlacement.TryProject(in viewProjection, point, out var normalizedPoint)
            && UIWorldAttachmentPlacement.TryPlace(normalizedPoint, surface, GetWindow(), GetBounds(), Settings, out var translation))
        {
            Transform.Translation = translation;
            Element.Visibility = Visibility.Visible;
            return;
        }

        Element.Visibility = Visibility.Hidden;
    }

    private bool TryReadPoint(string screenDescription, out Vector3 point)
    {
        switch (_reader.Read(out point))
        {
            case UIWorldAnchorState.Ready:
                _lastPoint = point;
                _hasLastPoint = true;
                return true;

            case UIWorldAnchorState.Lost when Settings.WhenTargetLost == UIWorldTargetLostMode.Keep && _hasLastPoint:
                // A fixed point from now on: the entity is let go of.
                point = _lastPoint;
                _reader.Bind(UIWorldAnchor.AtPoint(point));
                return true;

            case UIWorldAnchorState.Lost:
                End();
                return false;

            case UIWorldAnchorState.BoneMissing:
                Logs.WriteWarning($"UIScreen '{screenDescription}': element '{Name}' is no longer attached: {UIWorldAnchorReader.DescribeMissingBone(_reader.Anchor)}");
                End();
                return false;

            default:
                return false;
        }
    }

    private UIWorldAttachmentWindow GetWindow()
    {
        var window = Element.ParentWindow;
        return new UIWorldAttachmentWindow(new Vector2(window.Left, window.Top), new Vector2(window.WindowWidth, window.WindowHeight), window.Scale);
    }

    private Rectangle GetBounds() => Element.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, Element.LayoutBounds);

    /// <summary>Resolves the entries of an envelope whose format was already checked.</summary>
    /// <exception cref="InvalidOperationException">An element cannot be attached. The message names it, not the envelope.</exception>
    public static UIWorldAttachmentSlot[] Resolve(IReadOnlyList<UIScreenWorldAttachmentData> attachments, MGWindow window)
    {
        var slots = new UIWorldAttachmentSlot[attachments.Count];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = new UIWorldAttachmentSlot(attachments[i], FindElement(attachments[i].Element, window));
        }

        foreach (var slot in slots)
        {
            foreach (var other in slots)
            {
                if (IsInside(slot.Element, other.Element))
                {
                    throw Refuse(slot.Name, DescribeNesting(other.Name));
                }
            }
        }

        return slots;
    }

    /// <summary>True when <paramref name="element"/> is a descendant of <paramref name="other"/>.</summary>
    internal static bool IsInside(MGElement element, MGElement other)
    {
        for (var parent = element.Parent; parent != null; parent = parent.Parent)
        {
            if (ReferenceEquals(parent, other))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Why an element inside the attached element <paramref name="outerName"/> cannot be attached too.</summary>
    internal static string DescribeNesting(string outerName) => $"which is inside '{outerName}', attached too: it would be moved twice";

    /// <summary>What is wrong with the entry of <c>world_attachments</c> for the element <paramref name="name"/>, as one sentence.</summary>
    internal static string DescribeRefusal(string name, string reason) => $"'{UIScreenWorldAttachmentReader.FieldName}' names element '{name}', {reason}.";

    private static MGElement FindElement(string name, MGWindow window)
    {
        if (!window.TryGetElementByName(name, out MGElement element))
        {
            // The names of a window are those of what it holds: not its own.
            throw Refuse(name, name == window.Name ? WindowReason : UndeclaredReason);
        }

        return FindReasonToRefuse(element) is { } reason ? throw Refuse(name, reason) : element;
    }

    /// <summary>Why the document cannot have <paramref name="element"/> attached, or null when it can. The screen editor shows it too.</summary>
    internal static string FindReasonToRefuse(MGElement element)
    {
        if (element is MGWindow)
        {
            return WindowReason;
        }

        if (element.Visibility != Visibility.Hidden)
        {
            return $"which the XAML declares {element.Visibility}: it must be Hidden until the game attaches it";
        }

        // An exit would keep the element visible after the attachment hid it.
        if (element.EnterExit is { } enterExit
            && (enterExit.EnterAnimation != null || enterExit.ExitAnimation != null
                || enterExit.EnterEffect != UIEnterExitEffect.None || enterExit.ExitEffect != UIEnterExitEffect.None))
        {
            return "which has an enter or exit effect: put it on a child";
        }

        const string translation = UIBuiltInAnimationTargets.Paths.RenderTransformTranslation;
        if (element.Transitions[translation] != null)
        {
            return $"which has a transition on '{translation}': put it on a child";
        }

        foreach (var state in element.VisualStates)
        {
            if (state.HasPath(translation))
            {
                return $"whose visual state '{state.Name}' sets '{translation}': put it on a child";
            }
        }

        return null;
    }

    /// <summary>The reason of a name no element of the document has.</summary>
    internal const string UndeclaredReason = "which the XAML does not declare";

    private const string WindowReason = "a window: attach an element inside it";

    private static InvalidOperationException Refuse(string name, string reason) => new(DescribeRefusal(name, reason));
}
