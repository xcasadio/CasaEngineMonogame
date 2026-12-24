using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.CameraShakes;

/// <summary>The offset of a shaken view in the axes of its camera (ADR-0417 D1): metres, and degrees of pitch, yaw and roll.</summary>
internal readonly record struct CameraShakeOffset(Vector3 Position, Vector3 RotationDegrees)
{
    public bool IsZero => Position == Vector3.Zero && RotationDegrees == Vector3.Zero;

    public static CameraShakeOffset operator +(CameraShakeOffset left, CameraShakeOffset right)
        => new(left.Position + right.Position, left.RotationDegrees + right.RotationDegrees);

    public static CameraShakeOffset Lerp(CameraShakeOffset from, CameraShakeOffset to, float amount)
        => new(Vector3.Lerp(from.Position, to.Position, amount), Vector3.Lerp(from.RotationDegrees, to.RotationDegrees, amount));

    /// <summary>What goes after the view of a camera to shake it: the inverse of the offset, a turn then a move in the axes of the camera.</summary>
    public Matrix ToViewMatrix()
    {
        Matrix turn = Matrix.CreateFromYawPitchRoll(
            MathHelper.ToRadians(RotationDegrees.Y),
            MathHelper.ToRadians(RotationDegrees.X),
            MathHelper.ToRadians(RotationDegrees.Z));
        return Matrix.CreateTranslation(-Position) * Matrix.Transpose(turn);
    }
}
