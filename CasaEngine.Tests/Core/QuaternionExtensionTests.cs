using CasaEngine.Core.Math.Extensions;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Core;

/// <summary>ADR-0399: GetYawPitchRoll is the inverse of Quaternion.CreateFromYawPitchRoll.</summary>
public sealed class QuaternionExtensionTests
{
    private const float Tolerance = 1e-4f;

    private static readonly float[] Yaws = [-3.1f, -2f, -MathHelper.PiOver2, -0.4f, 0f, 0.5f, MathHelper.PiOver2, 2.7f, MathHelper.Pi];
    private static readonly float[] Pitches = [-MathHelper.PiOver2, -1.5f, -0.7f, 0f, 0.3f, 1.2f, 1.5f, MathHelper.PiOver2, 2.2f];
    private static readonly float[] Rolls = [-3.1f, -1f, 0f, 0.2f, MathHelper.PiOver2, 3f];

    [Fact]
    public void Identity_ReadsAsZero()
    {
        Assert.Equal(Vector3.Zero, Quaternion.Identity.GetYawPitchRoll());
    }

    [Fact]
    public void ReadAngles_ComposeTheSameRotation_OnAGridOfAngles()
    {
        foreach (float yaw in Yaws)
        {
            foreach (float pitch in Pitches)
            {
                foreach (float roll in Rolls)
                {
                    Quaternion rotation = Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll);

                    AssertRoundTrip(rotation);
                    AssertRoundTrip(-rotation);
                }
            }
        }
    }

    [Theory]
    [InlineData(MathHelper.PiOver2)]
    [InlineData(-MathHelper.PiOver2)]
    public void PitchAtNinetyDegrees_PutsTheRotationInTheYaw(float pitch)
    {
        Quaternion rotation = Quaternion.CreateFromYawPitchRoll(0.6f, pitch, 0.25f);

        Vector3 angles = rotation.GetYawPitchRoll();

        Assert.Equal(pitch, angles.Y, Tolerance);
        Assert.Equal(0f, angles.Z);
        AssertRoundTrip(rotation);
    }

    private static void AssertRoundTrip(Quaternion rotation)
    {
        Vector3 angles = rotation.GetYawPitchRoll();
        Assert.True(float.IsFinite(angles.X) && float.IsFinite(angles.Y) && float.IsFinite(angles.Z), $"{rotation} gave {angles}");

        Quaternion composed = Quaternion.CreateFromYawPitchRoll(angles.X, angles.Y, angles.Z);
        AssertSameAxis(Vector3.UnitX, rotation, composed, angles);
        AssertSameAxis(Vector3.UnitY, rotation, composed, angles);
        AssertSameAxis(Vector3.UnitZ, rotation, composed, angles);
    }

    private static void AssertSameAxis(Vector3 axis, Quaternion expected, Quaternion actual, Vector3 angles)
    {
        float distance = Vector3.Distance(Vector3.Transform(axis, expected), Vector3.Transform(axis, actual));
        Assert.True(distance < Tolerance, $"{expected} read as {angles}: axis {axis} is off by {distance}");
    }
}
