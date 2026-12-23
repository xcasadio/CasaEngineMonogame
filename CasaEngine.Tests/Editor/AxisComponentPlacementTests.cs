using CasaEngine.Framework.Application.Components.DebugTools;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The axis triad of the editor views stays whole at the bottom left of the view.</summary>
public sealed class AxisComponentPlacementTests
{
    private static readonly Vector3[] Ends = { Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ };

    [Theory]
    [InlineData(1600, 900)]
    [InlineData(1200, 750)]
    [InlineData(500, 505)]
    [InlineData(915, 592)]
    [InlineData(300, 900)]
    [InlineData(2400, 300)]
    [InlineData(90, 60)]
    public void EveryEndOfTheAxes_ProjectsInsideTheBottomLeftOfTheView(int width, int height)
    {
        // Every orientation of the camera, its position included: the triad must not depend on it.
        for (int yaw = 0; yaw < 360; yaw += 15)
        {
            for (int pitch = -90; pitch <= 90; pitch += 15)
            {
                Matrix camera = Matrix.CreateFromYawPitchRoll(MathHelper.ToRadians(yaw), MathHelper.ToRadians(pitch), 0f);
                camera.Translation = new Vector3(100f, -50f, 700f);
                Matrix transform = AxisComponent.ComputeTriadTransform(Matrix.Invert(camera), width, height);

                foreach (Vector3 end in Ends)
                {
                    Vector4 clip = Vector4.Transform(new Vector4(end, 1f), transform);
                    Assert.True(clip.W > 0f);
                    Assert.InRange(clip.Z / clip.W, 0f, 1f);
                    float x = (clip.X / clip.W + 1f) * 0.5f * width;
                    float y = (clip.Y / clip.W + 1f) * 0.5f * height;
                    // Pixels from the left and bottom edges.
                    Assert.InRange(x, 0f, MathHelper.Min(100f, width));
                    Assert.InRange(y, 0f, MathHelper.Min(100f, height));
                }
            }
        }
    }

    [Theory]
    [InlineData(1600, 900, 30f)]
    [InlineData(300, 900, 30f)]
    [InlineData(100, 60, 12f)]
    public void AnAxisAcrossTheView_HasTheSameLengthAtAnyAspect(int width, int height, float expectedLength)
    {
        Matrix transform = AxisComponent.ComputeTriadTransform(Matrix.Identity, width, height);

        Vector4 origin = Vector4.Transform(new Vector4(Vector3.Zero, 1f), transform);
        Vector4 end = Vector4.Transform(new Vector4(Vector3.UnitY, 1f), transform);

        Assert.Equal(expectedLength, (end.Y / end.W - origin.Y / origin.W) * 0.5f * height, 2);
        Assert.Equal(2f * expectedLength, (origin.X / origin.W + 1f) * 0.5f * width, 2);
        Assert.Equal(2f * expectedLength, (origin.Y / origin.W + 1f) * 0.5f * height, 2);
    }
}
