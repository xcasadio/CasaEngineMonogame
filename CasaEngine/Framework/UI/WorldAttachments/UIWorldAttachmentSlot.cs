using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Animation.Targets;

namespace CasaEngine.Framework.UI;

/// <summary>
/// One entry of <c>world_attachments</c> resolved on the window of a screen (ADR-0399). It lives as long as the screen, attached
/// or not, so attaching allocates nothing.
/// </summary>
internal sealed class UIWorldAttachmentSlot
{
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
            for (var parent = slot.Element.Parent; parent != null; parent = parent.Parent)
            {
                if (Array.Find(slots, other => ReferenceEquals(other.Element, parent)) is { } outer)
                {
                    throw Refuse(slot.Name, $"which is inside '{outer.Name}', attached too: it would be moved twice");
                }
            }
        }

        return slots;
    }

    private static MGElement FindElement(string name, MGWindow window)
    {
        if (!window.TryGetElementByName(name, out MGElement element))
        {
            // The names of a window are those of what it holds: not its own.
            throw Refuse(name, name == window.Name ? "a window: attach an element inside it" : "which the XAML does not declare");
        }

        if (element is MGWindow)
        {
            throw Refuse(name, "a window: attach an element inside it");
        }

        if (element.Visibility != Visibility.Hidden)
        {
            throw Refuse(name, $"which the XAML declares {element.Visibility}: it must be Hidden until the game attaches it");
        }

        // An exit would keep the element visible after the attachment hid it.
        if (element.EnterExit is { } enterExit
            && (enterExit.EnterAnimation != null || enterExit.ExitAnimation != null
                || enterExit.EnterEffect != UIEnterExitEffect.None || enterExit.ExitEffect != UIEnterExitEffect.None))
        {
            throw Refuse(name, "which has an enter or exit effect: put it on a child");
        }

        const string translation = UIBuiltInAnimationTargets.Paths.RenderTransformTranslation;
        if (element.Transitions[translation] != null)
        {
            throw Refuse(name, $"which has a transition on '{translation}': put it on a child");
        }

        foreach (var state in element.VisualStates)
        {
            if (state.HasPath(translation))
            {
                throw Refuse(name, $"whose visual state '{state.Name}' sets '{translation}': put it on a child");
            }
        }

        return element;
    }

    private static InvalidOperationException Refuse(string name, string reason)
        => new($"'{UIScreenWorldAttachmentReader.FieldName}' names element '{name}', {reason}.");
}
