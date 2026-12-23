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

    /// <summary>
    /// Index of the direction nearest to an angle, the first of the list when two are equally near, -1 for an empty list. Equal
    /// is within <see cref="DirectionalAnimation2dData.AngleToleranceDegrees"/>, which hides the noise of the measured angle.
    /// </summary>
    public static int FindNearest(List<DirectionalAnimation2dDirection> directions, float angleDegrees)
    {
        var nearestIndex = -1;
        var nearestDistance = float.MaxValue;
        for (var index = 0; index < directions.Count; index++)
        {
            var distance = Distance(directions[index].AngleDegrees, angleDegrees);
            if (nearestIndex < 0 || distance < nearestDistance - DirectionalAnimation2dData.AngleToleranceDegrees)
            {
                nearestIndex = index;
                nearestDistance = distance;
            }
        }

        return nearestIndex;
    }
}
