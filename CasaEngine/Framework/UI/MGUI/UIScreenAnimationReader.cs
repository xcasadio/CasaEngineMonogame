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
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(window);

        if (data.Animation == null)
        {
            throw new InvalidOperationException($"Animation '{data.Name}' has no 'animation' document.");
        }

        UIAnimation root;
        try
        {
            root = UIAnimationSerializer.Deserialize(
                data.Animation.ToString(Formatting.None),
                name => window.TryGetElementByName(name, out MGElement element) ? element : null);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or System.Text.Json.JsonException)
        {
            throw new InvalidOperationException($"Animation '{data.Name}': {exception.Message}", exception);
        }

        CheckTargets(data.Name, root, window, "root");
        return root;
    }

    /// <summary>
    /// MGUI resolves a node's element the same way when it plays it (<see cref="UIAnimationGroup"/>): a child with no
    /// owner runs on its group's, and the root with no owner on the element that starts it, here the window.
    /// </summary>
    private static void CheckTargets(string animationName, UIAnimation node, MGElement inheritedOwner, string path)
    {
        var owner = node.Owner ?? inheritedOwner;

        if (node is UIAnimationGroup group)
        {
            for (int i = 0; i < group.Children.Count; i++)
            {
                CheckTargets(animationName, group.Children[i], owner, $"{path}/{i}");
            }

            return;
        }

        string property = PropertyOf(node);
        if (property != null && !UIAnimationTargets.IsApplicable(property, owner))
        {
            string elementName = string.IsNullOrEmpty(owner.Name) ? "the window" : $"element '{owner.Name}'";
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
