using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>What a scene capture draws, at which size and how often (ADR-0568). Never changed once the capture is requested.</summary>
internal sealed class SceneCaptureDescription
{
    /// <summary>Smallest side of a captured image, in pixels.</summary>
    public const int MinPixelSize = 16;

    /// <summary>Largest side of a captured image, in pixels.</summary>
    public const int MaxPixelSize = 4096;

    /// <param name="name">Names the image in the messages of the log.</param>
    /// <param name="targets">The entities to draw; null when <paramref name="group"/> gives them.</param>
    /// <param name="group">The render group whose members are drawn (ADR-0436), in place of <paramref name="targets"/>.</param>
    /// <param name="updatesEveryRender">False takes the image once; true draws it again at every render of its world.</param>
    public SceneCaptureDescription(
        string name,
        Scene.World.World world,
        IReadOnlyList<Entity> targets,
        in SceneCaptureCamera camera,
        int pixelWidth,
        int pixelHeight,
        Color? background,
        string group = null,
        bool updatesEveryRender = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(world);
        if ((targets == null) == string.IsNullOrEmpty(group))
        {
            throw new ArgumentException($"The image '{name}' takes either entities or a render group.", nameof(targets));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(pixelWidth, MinPixelSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelWidth, MaxPixelSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelHeight, MinPixelSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelHeight, MaxPixelSize);

        Name = name;
        World = world;
        Targets = targets;
        Camera = camera;
        PixelWidth = pixelWidth;
        PixelHeight = pixelHeight;
        Background = background;
        Group = group;
        UpdatesEveryRender = updatesEveryRender;
    }

    public string Name { get; }

    public Scene.World.World World { get; }

    /// <summary>The entities to draw, descendants included, even when one of them or a parent is hidden. Null with a <see cref="Group"/>.</summary>
    public IReadOnlyList<Entity> Targets { get; }

    /// <summary>
    /// The render group whose members are drawn, or null. They are read each time the image is drawn, by the rule of the group: a
    /// descendant that belongs to another group is not drawn. A member is drawn even when it is hidden.
    /// </summary>
    public string Group { get; }

    /// <summary>True when the image is drawn again at every render that draws a view of its world.</summary>
    public bool UpdatesEveryRender { get; }

    /// <summary>The camera at the request; <see cref="SceneCapture.Camera"/> can then move.</summary>
    public SceneCaptureCamera Camera { get; }

    public int PixelWidth { get; }

    public int PixelHeight { get; }

    /// <summary>The display colour shown where the camera sees none of the entities; null for a transparent image.</summary>
    public Color? Background { get; }
}
