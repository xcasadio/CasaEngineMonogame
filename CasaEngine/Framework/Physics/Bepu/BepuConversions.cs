using BepuPhysics;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Physics.Bepu;

/// <summary>
/// <see cref="Matrix"/> (no-scale world matrix) &lt;-&gt; Bepu <see cref="RigidPose"/> conversions.
/// Expects a matrix without scale (<c>PhysicsWorldMatrix</c>), so this never needs <see cref="Matrix.Decompose"/>. The public
/// world-axis placement of <c>SpriteCollisionHelper</c> still passes a scaled one; no engine component calls it.
/// </summary>
internal static class BepuConversions
{
    public static RigidPose ToRigidPose(this Matrix matrix)
    {
        var orientation = Quaternion.CreateFromRotationMatrix(matrix);
        return new RigidPose(matrix.Translation.ToNumerics(), orientation.ToNumerics());
    }

    public static Matrix ToMatrix(this RigidPose pose)
    {
        Quaternion orientation = pose.Orientation;
        var matrix = Matrix.CreateFromQuaternion(orientation);
        matrix.Translation = pose.Position;
        return matrix;
    }
}
