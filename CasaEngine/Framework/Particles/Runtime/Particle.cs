using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Runtime;

public struct Particle
{
    public bool IsAlive;
    public float Age;
    public float Lifetime;
    public Vector3 Position;
    public Vector3 InitialVelocity;
    public Vector3 Velocity;
    public Vector2 StartSize;
    public Vector2 Size;
    public float Rotation;
    public float AngularVelocity;
    public Color StartColor;
    public Color Color;
    public float Alpha;
    public int FlipbookStartFrame;

    /// <summary>
    /// The cell of the sheet drawn: the frame of the sequence, plus <c>FlipbookRow × columns</c> in a single row animation.
    /// </summary>
    public int FlipbookFrame;

    /// <summary>The row a single row flipbook plays, fixed or drawn at birth (ADR-0384); 0 for the whole sheet.</summary>
    public int FlipbookRow;

    /// <summary>Drawn mirrored along X (drawn once, at birth, from the flip module of the emitter).</summary>
    public bool FlipX;

    /// <summary>Drawn mirrored along Y.</summary>
    public bool FlipY;

    /// <summary>Whole steps lived, counted by a stepped playback only (<see cref="ParticleEmitterRuntime.Step"/>).</summary>
    public int AgeSteps;

    /// <summary>Whole steps the particle lives, at least 1 once a stepped playback has seen it; 0 until then.</summary>
    public int LifeSteps;

    /// <summary>The local mesh yaw sampled at birth, in degrees. Does not affect billboard rotation.</summary>
    public float MeshYawDegrees;

    /// <summary>
    /// The detached mesh orientation acquired at birth in world simulation space: that of the emitter, after <see cref="MeshYawDegrees"/>
    /// unless the particle keeps a rotation of its own (ADR-0408), which then holds the yaw.
    /// </summary>
    public Quaternion WorldMeshOrientation;

    private float _colorIntensity;
    private bool _hasColorIntensity;

    /// <summary>
    /// The intensity that multiplies the colour of the particle (ADR-0397): that of <c>start_color</c> at 0, times that of
    /// <c>color_over_lifetime</c> at the relative age. 1 for a particle that has none, a default one included.
    /// </summary>
    public float ColorIntensity
    {
        readonly get => _hasColorIntensity ? _colorIntensity : 1.0f;
        internal set
        {
            _colorIntensity = value;
            _hasColorIntensity = true;
        }
    }

    internal int GroundContactCount;
    internal bool Grounded;
    internal Vector3? PendingGroundImpactVelocity;
}

internal readonly record struct ParticleGroundContact(Vector3 Position, int Ordinal);