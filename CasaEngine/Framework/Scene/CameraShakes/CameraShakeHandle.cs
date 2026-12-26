namespace CasaEngine.Framework.Scene.CameraShakes;

/// <summary>
/// The hold of a source on a camera shake (ADR-0417 D4), given by <see cref="CameraShakeSystem.Start"/>. The handle of a shake that
/// ended or was stopped, or the default value, is stale: using it does nothing.
/// </summary>
public readonly struct CameraShakeHandle : IEquatable<CameraShakeHandle>
{
    internal CameraShakeHandle(CameraShake shake, int generation)
    {
        Shake = shake;
        Generation = generation;
    }

    internal CameraShake Shake { get; }

    internal int Generation { get; }

    /// <summary>True while the shake is on its camera.</summary>
    public bool IsValid => Shake != null && Shake.IsHeld && Shake.Generation == Generation;

    public bool Equals(CameraShakeHandle other) => ReferenceEquals(Shake, other.Shake) && Generation == other.Generation;

    public override bool Equals(object obj) => obj is CameraShakeHandle other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Shake, Generation);

    public static bool operator ==(CameraShakeHandle left, CameraShakeHandle right) => left.Equals(right);

    public static bool operator !=(CameraShakeHandle left, CameraShakeHandle right) => !left.Equals(right);
}
