using Microsoft.Xna.Framework;

namespace CasaEngine.Core.Math.Extensions;

public static class QuaternionExtension
{
    private const float GimbalLockCosine = 1e-5f;

    /// <summary>
    /// Yaw (X), pitch (Y) and roll (Z), in radians, that <see cref="Quaternion.CreateFromYawPitchRoll"/> turns back into
    /// the rotation of this unit quaternion (same rotation, the sign of the quaternion may differ). The pitch is in
    /// [-pi/2, pi/2]; at its two ends (gimbal lock) the roll is 0 and the yaw holds the whole rotation.
    /// </summary>
    public static Vector3 GetYawPitchRoll(this Quaternion quaternion)
    {
        // Rotation = roll (Z), then pitch (X), then yaw (Y). "0f - x" keeps the identity free of negative zeros.
        Matrix matrix = Matrix.CreateFromQuaternion(quaternion);

        float cosPitch = MathF.Sqrt(matrix.M31 * matrix.M31 + matrix.M33 * matrix.M33);
        float pitch = MathF.Atan2(0f - matrix.M32, cosPitch);

        if (cosPitch < GimbalLockCosine)
        {
            return new Vector3(MathF.Atan2(0f - matrix.M13, matrix.M11), pitch, 0f);
        }

        float yaw = MathF.Atan2(matrix.M31, matrix.M33);
        float sinYaw = MathF.Sin(yaw);
        float cosYaw = MathF.Cos(yaw);

        // Read the roll against the yaw found, which stays accurate when the pitch is close to pi/2.
        float roll = MathF.Atan2(
            matrix.M23 * sinYaw - matrix.M21 * cosYaw,
            matrix.M11 * cosYaw - matrix.M13 * sinYaw);

        return new Vector3(yaw, pitch, roll);
    }
}
