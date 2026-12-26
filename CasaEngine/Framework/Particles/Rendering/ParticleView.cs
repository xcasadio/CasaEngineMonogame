using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>What the particles drawn for a view read from its camera.</summary>
/// <param name="CameraPosition">The place of the eye in the world.</param>
/// <param name="CameraRotation">The orientation of the camera: its axes X, Y and Z are the right, the top and the back of the view.</param>
/// <param name="IsOrthographic">True when every point is seen along the same direction.</param>
internal readonly record struct ParticleView(Vector3 CameraPosition, Quaternion CameraRotation, bool IsOrthographic)
{
    public ParticleView(in RenderFrame frame) : this(frame.CameraPosition, frame.CameraRotation, frame.Projection.M34 == 0f)
    {
    }

    /// <summary>A perspective camera at a place, that is not turned.</summary>
    public static ParticleView At(Vector3 cameraPosition) => new(cameraPosition, Quaternion.Identity, false);

    /// <summary>The direction from a point to the eye, of length 1; the back of the view for a point at the eye.</summary>
    public Vector3 GetSight(Vector3 point)
    {
        if (!IsOrthographic)
        {
            Vector3 sight = CameraPosition - point;
            float length = sight.Length();
            if (length > 1e-6f)
            {
                return sight / length;
            }
        }

        return Vector3.Transform(Vector3.UnitZ, CameraRotation);
    }
}
