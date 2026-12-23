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

    /// <summary>The row a single row flipbook plays, fixed or drawn at birth (ADR-0383); 0 for the whole sheet.</summary>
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

    /// <summary>The detached mesh orientation acquired at birth in world simulation space.</summary>
    public Quaternion WorldMeshOrientation;

    internal int GroundContactCount;
    internal bool Grounded;
    internal Vector3? PendingGroundImpactVelocity;
}

internal readonly record struct ParticleGroundContact(Vector3 Position, int Ordinal);