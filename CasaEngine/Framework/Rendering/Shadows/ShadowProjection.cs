namespace CasaEngine.Framework.Rendering.Shadows;

/// <summary>
/// Selects the projection of the shadow map of the shadow-casting directional light.
/// </summary>
public enum ShadowProjection
{
    /// <summary>
    /// An orthographic map centred on the focus point (the camera unless <see cref="ShadowSettings.FocusPosition"/> is set),
    /// moved by whole texels. This is the historical behaviour.
    /// </summary>
    Orthographic,

    /// <summary>
    /// A perspective map seen from a virtual light placed <see cref="ShadowSettings.LightDistance"/> from the focus point, with a
    /// linear depth. Its shadows spread out as they move away from the virtual light.
    /// </summary>
    Perspective,
}
