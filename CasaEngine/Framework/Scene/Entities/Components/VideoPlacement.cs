namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>Where a <see cref="VideoSpriteComponent"/> draws its film.</summary>
public enum VideoPlacement
{
    /// <summary>As a sprite of the world, at the position of its entity (the default).</summary>
    Sprite,

    /// <summary>Behind everything else of the view, fitted to its viewport, whatever the camera looks at.</summary>
    ViewBackground,
}
