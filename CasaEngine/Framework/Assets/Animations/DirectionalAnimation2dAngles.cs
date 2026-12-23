namespace CasaEngine.Framework.Assets.Animations;

/// <summary>Arithmetic of the angles of a directional animation, in degrees. Pure and allocation free.</summary>
public static class DirectionalAnimation2dAngles
{
    /// <summary>Brings an angle into [0, 360[.</summary>
    public static float Normalize(float angleDegrees)
    {
        var angle = angleDegrees % 360f;
        if (angle < 0f)
        {
            angle += 360f;
        }

        //  A tiny negative angle rounds up to 360 when the turn is added.
        return angle >= 360f ? 0f : angle;
    }

    /// <summary>Shortest distance between two angles, in [0, 180].</summary>
    public static float Distance(float firstDegrees, float secondDegrees)
    {
        var difference = MathF.Abs(Normalize(firstDegrees) - Normalize(secondDegrees));
        return difference > 180f ? 360f - difference : difference;
    }
}
