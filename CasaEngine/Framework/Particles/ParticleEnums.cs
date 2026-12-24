namespace CasaEngine.Framework.Particles;

/// <summary>
/// Blend mode used by a particle emitter renderer.
/// </summary>
public enum ParticleBlendMode
{
    Alpha,
    Additive,
    Multiply,

    /// <summary>The target minus the colour times its alpha, channel by channel (ADR-0438).</summary>
    Subtractive,
}

/// <summary>
/// How the texture of a particle quad is read when it is drawn larger or smaller than its size (ADR-0472).
/// </summary>
public enum ParticleTextureFilter
{
    /// <summary>The neighbouring texels are mixed: a soft image (the default).</summary>
    Linear,

    /// <summary>The nearest texel is read: sharp blocks, for pixel art.</summary>
    Point,
}

/// <summary>
/// Sorting strategy used before drawing particle quads.
/// </summary>
public enum ParticleSortMode
{
    None,
    Distance,
    Layer,
}

/// <summary>
/// Shape used to sample initial particle positions and directions.
/// </summary>
public enum ParticleShapeType
{
    Point,
    Circle,
    Box,
    Sphere,
    Cone,
}

/// <summary>
/// Space in which particle simulation is evaluated.
/// </summary>
public enum ParticleSimulationSpace
{
    Local,
    World,
}

/// <summary>
/// Runtime render mode for particle geometry.
/// </summary>
public enum ParticleRenderMode
{
    Billboard,
    Sprite,
    Mesh,

    /// <summary>A quad that faces the camera around the motion of its particle and gets longer with its speed (ADR-0409).</summary>
    StretchedBillboard,
}

/// <summary>The orientation the own rotation of a mesh particle is added to (ADR-0408).</summary>
public enum ParticleMeshAlignment
{
    /// <summary>That of the emitter: at the birth of the particle in World space, the current one in Local space (the default).</summary>
    Emitter,

    /// <summary>The front of the model (-Z) follows the motion of the particle, forces included, its top as close to world Y as it can be.</summary>
    Velocity,

    /// <summary>That of the camera of each view: every model of the emitter faces the plane of the camera.</summary>
    CameraPlane,
}

/// <summary>How a texture is laid along a ribbon (ADR-0409).</summary>
public enum RibbonTextureMode
{
    /// <summary>Once over the lifetime of the ribbon, from the head to the tail (the default).</summary>
    Stretch,

    /// <summary>Once on each segment.</summary>
    RepeatPerSegment,
}

/// <summary>The direction of the width of a ribbon (ADR-0409).</summary>
public enum RibbonAlignment
{
    /// <summary>Across the line and the sight: the ribbon faces the camera of each view (the default).</summary>
    Camera,

    /// <summary>A fixed axis of what the ribbon follows.</summary>
    Axis,
}

/// <summary>
/// Playback state of a particle runtime instance.
/// </summary>
public enum ParticlePlaybackState
{
    Stopped,
    Playing,
    Paused,
}