namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>
/// Implemented by the renderers an off-screen capture draws with (ADR-0568). Flushing a renderer empties all its queues, so a pass
/// that runs before the views would draw and lose what was already submitted for them: between the two calls the renderer works on
/// queues of its own, and what was pending comes back untouched, in its order.
/// </summary>
internal interface IIsolatedSubmissions
{
    /// <summary>False for a renderer whose isolated submissions are dropped instead of drawn into the image.</summary>
    bool DrawsIsolatedSubmissions => true;

    /// <summary>Sets the pending submissions aside and starts with empty queues. Cannot be nested.</summary>
    void BeginIsolatedSubmissions();

    /// <summary>Drops what is left of the isolated submissions and puts the pending ones back.</summary>
    void EndIsolatedSubmissions();
}
