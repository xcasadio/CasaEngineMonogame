using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>Where a <see cref="SceneCapture"/> stands.</summary>
internal enum SceneCaptureState
{
    /// <summary>
    /// Waits for a render that draws its world, and its source view for an image of the camera of the view. An image drawn at every
    /// render waits again while its rectangle is out of the depths of the view.
    /// </summary>
    Waiting,

    /// <summary>Its image can be shown.</summary>
    Taken,

    /// <summary>The device lost its image twice: it is not taken again.</summary>
    Lost,

    /// <summary>Its image could not be drawn, or its rectangle was out of the depths of the view: it is not tried again.</summary>
    Failed,

    /// <summary>Given back: it never has an image again.</summary>
    Released,
}

/// <summary>
/// One image requested from a <see cref="SceneCaptureService"/> (ADR-0568). Whoever requested it gives it back with
/// <see cref="SceneCaptureService.Release"/>.
/// </summary>
internal sealed class SceneCapture
{
    private readonly Func<bool> _isDue;

    internal SceneCapture(SceneCaptureDescription description, Func<bool> isDue)
    {
        Description = description;
        Camera = description.Camera;
        _isDue = isDue;
    }

    public SceneCaptureDescription Description { get; }

    /// <summary>
    /// The camera of the next drawing. The requester moves it when it is asked whether the image is due; an image taken once keeps
    /// what it was first drawn with.
    /// </summary>
    public SceneCaptureCamera Camera { get; set; }

    public SceneCaptureState State { get; internal set; }

    /// <summary>
    /// The image, or null while there is none to show. Do not keep it: its target goes back to a pool. Its alpha is 1 with a background
    /// colour; without one it is the coverage of the entities, by which the colour is premultiplied.
    /// </summary>
    public Texture2D Texture => State == SceneCaptureState.Taken ? Target : null;

    /// <summary>True when the image holds linear light, before the tone curve; false when it holds display colours.</summary>
    public bool IsLinear { get; internal set; }

    /// <summary>
    /// What the image was drawn with, null before. An image taken once keeps it, even when it is taken again; an image drawn at every
    /// render has that of the last one.
    /// </summary>
    public SceneCaptureShot? Shot { get; internal set; }

    internal RenderTarget2D Target { get; set; }

    /// <summary>False while the requester still wants the image to wait.</summary>
    internal bool IsDue => _isDue == null || _isDue();

    /// <summary>An image drawn at every render already warned that its rectangle was out of the view.</summary>
    internal bool WarnedOutOfView { get; set; }

    /// <summary>The image already warned that its group had no member.</summary>
    internal bool WarnedEmptyGroup { get; set; }

    /// <summary>The device already lost the image once.</summary>
    internal bool WasLost { get; set; }
}
