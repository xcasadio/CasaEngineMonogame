using MGUI.Core.UI;
using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Animation.Composition;
using MGUI.Core.UI.Animation.KeyFrames;
using Newtonsoft.Json;

namespace CasaEngine.Framework.UI.MGUI;

/// <summary>
/// Turns an entry of <see cref="UIScreenAsset.UIAnimations"/> into the MGUI animation it describes, on the window of a
/// screen whose XAML is loaded, and checks it there: what MGUI would only refuse when the animation starts is refused
/// here, when the screen loads. Shared by the screen that plays the animation and by the tools that show it.
/// </summary>
public static class UIScreenAnimationReader
{
    /// <summary>
    /// Reads the document of <paramref name="data"/> with the elements of <paramref name="window"/>, then checks that
    /// every property and key-frame node animates a path its effective element accepts: its own element, else the one
    /// of its parent group, else the window.
    /// </summary>
    /// <returns>The root of the tree, never started. Its <see cref="UIAnimation.Owner"/> is the element the root names,
    /// null when it names none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> or <paramref name="window"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The entry has no document, or the document is invalid. The message
    /// names the animation, not the envelope.</exception>
    public static UIAnimation Read(UIScreenAnimationData data, MGWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        return Read(
            data,
            window,
            name => window.TryGetElementByName(name, out MGElement element) ? element : null,
            owner => string.IsNullOrEmpty(owner.Name) ? "the window" : $"element '{owner.Name}'");
    }

    /// <summary>
    /// Same as <see cref="Read(UIScreenAnimationData, MGWindow)"/>, for a window whose elements do not carry the names
    /// of the document that declares them (the screen editor's preview tags its elements with its own names): the
    /// names of the animation document are resolved by <paramref name="resolveElement"/>, and an error names an
    /// element by the name it was resolved from.
    /// </summary>
    /// <param name="resolveElement">Returns the element a name of the animation document designates, or null.</param>
    /// <exception cref="ArgumentNullException"><paramref name="data"/>, <paramref name="window"/> or
    /// <paramref name="resolveElement"/> is null.</exception>
    /// <exception cref="InvalidOperationException">As <see cref="Read(UIScreenAnimationData, MGWindow)"/>.</exception>
    public static UIAnimation Read(UIScreenAnimationData data, MGWindow window, Func<string, MGElement> resolveElement)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(resolveElement);

        var resolvedNames = new Dictionary<MGElement, string>(ReferenceEqualityComparer.Instance);
        return Read(
            data,
            window,
            name =>
            {
                var element = resolveElement(name);
                if (element != null)
                {
                    resolvedNames.TryAdd(element, name);
                }

                return element;
            },
            owner => resolvedNames.TryGetValue(owner, out string name)
                ? $"element '{name}'"
                : ReferenceEquals(owner, window) ? "the window" : $"element '{owner.Name}'");
    }

    private static UIAnimation Read(UIScreenAnimationData data, MGWindow window, Func<string, MGElement> resolveElement,
        Func<MGElement, string> describeElement)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.Animation == null)
        {
            throw new InvalidOperationException($"Animation '{data.Name}' has no 'animation' document.");
        }

        UIAnimation root;
        try
        {
            root = UIAnimationSerializer.Deserialize(data.Animation.ToString(Formatting.None), resolveElement);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or System.Text.Json.JsonException)
        {
            throw new InvalidOperationException($"Animation '{data.Name}': {exception.Message}", exception);
        }

        CheckTargets(data.Name, root, window, "root", describeElement);
        return root;
    }

    /// <summary>True when a node of the tree of <paramref name="root"/> animates <paramref name="property"/> of <paramref name="element"/>.</summary>
    /// <param name="window">The window a root with no owner runs on.</param>
    internal static bool Animates(UIAnimation root, MGWindow window, MGElement element, string property)
        => AnimatesNode(root, window, element, property);

    private static bool AnimatesNode(UIAnimation node, MGElement inheritedOwner, MGElement element, string property)
    {
        var owner = node.Owner ?? inheritedOwner;

        if (node is not UIAnimationGroup group)
        {
            return ReferenceEquals(owner, element) && string.Equals(PropertyOf(node), property, StringComparison.OrdinalIgnoreCase);
        }

        for (int i = 0; i < group.Children.Count; i++)
        {
            if (AnimatesNode(group.Children[i], owner, element, property))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// MGUI resolves a node's element the same way when it plays it (<see cref="UIAnimationGroup"/>): a child with no
    /// owner runs on its group's, and the root with no owner on the element that starts it, here the window.
    /// </summary>
    private static void CheckTargets(string animationName, UIAnimation node, MGElement inheritedOwner, string path,
        Func<MGElement, string> describeElement)
    {
        var owner = node.Owner ?? inheritedOwner;

        if (node is UIAnimationGroup group)
        {
            for (int i = 0; i < group.Children.Count; i++)
            {
                CheckTargets(animationName, group.Children[i], owner, $"{path}/{i}", describeElement);
            }

            return;
        }

        string property = PropertyOf(node);
        if (property != null && !UIAnimationTargets.IsApplicable(property, owner))
        {
            string elementName = describeElement(owner);
            throw new InvalidOperationException(
                $"Animation '{animationName}': {path} animates '{property}', which {elementName}, a {owner.GetType().Name}, does not have.");
        }
    }

    /// <summary>
    /// The path of a property or key-frame node, null for any other node. Both are a <see cref="UIPropertyAnimation{T}"/>
    /// of some value type, which only reflection reaches without knowing it; this runs at load, never per frame.
    /// </summary>
    private static string PropertyOf(UIAnimation node)
    {
        for (var type = node.GetType(); type != null; type = type.BaseType)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(UIPropertyAnimation<>))
            {
                return (string)type.GetProperty(nameof(UIPropertyAnimation<float>.Property)).GetValue(node);
            }
        }

        return null;
    }
}
