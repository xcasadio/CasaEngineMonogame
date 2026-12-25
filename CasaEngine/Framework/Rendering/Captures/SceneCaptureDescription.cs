using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>What a scene capture draws and at which size (ADR-0413). Never changed once the capture is requested.</summary>
internal sealed class SceneCaptureDescription
{
    /// <summary>Smallest side of a captured image, in pixels.</summary>
    public const int MinPixelSize = 16;

    /// <summary>Largest side of a captured image, in pixels.</summary>
    public const int MaxPixelSize = 4096;

    /// <param name="name">Names the image in the messages of the log.</param>
    public SceneCaptureDescription(
        string name,
        Scene.World.World world,
        IReadOnlyList<Entity> targets,
        in SceneCaptureCamera camera,
        int pixelWidth,
        int pixelHeight,
        Color? background)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(targets);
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
    }

    public string Name { get; }

    public Scene.World.World World { get; }

    /// <summary>The entities to draw, descendants included, even when one of them or a parent is hidden.</summary>
    public IReadOnlyList<Entity> Targets { get; }

    public SceneCaptureCamera Camera { get; }

    public int PixelWidth { get; }

    public int PixelHeight { get; }

    /// <summary>The display colour shown where the camera sees none of the entities; null for a transparent image.</summary>
    public Color? Background { get; }
}
