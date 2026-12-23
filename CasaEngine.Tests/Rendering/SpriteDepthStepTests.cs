using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The step between the parts of a sprite when its origin is beside the camera or on it (ADR-0391).</summary>
public sealed class SpriteDepthStepTests
{
    private const int Ranks = 10;

    [Theory]
    [InlineData(0f, -5f, 0f)]
    [InlineData(0f, -5f, -0.01f)]
    [InlineData(0f, -5f, 0.01f)]
    [InlineData(1000f, -5f, 0f)]
    [InlineData(1000f, -5f, -0.01f)]
    [InlineData(0f, 0f, 0f)]
    public void ASpriteWhoseOriginIsInThePlaneOfTheCamera_KeepsItsPartsApart_ByASmallStep(float cameraX, float side, float forward)
    {
        var camera = new Vector3(cameraX, 2f, 0f);
        var view = new ViewBasis(Matrix.CreateLookAt(camera, camera + Vector3.Forward, Vector3.Up));
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, 1f, 1000f);

        //  A panel beside the camera, turned a quarter of a turn: its local x runs along the line of sight.
        Matrix plane = Matrix.CreateRotationY(MathHelper.PiOver2) * Matrix.CreateTranslation(camera + new Vector3(side, 0f, forward));
        var step = new SpriteDepthStep(in view, in projection, plane.Translation);

        //  A point of the panel that the camera sees.
        var point = new Vector3(20f, 0f, 0f);
        float full = Vector3.Distance(camera, Vector3.Transform(point, plane));
        float previous = float.PositiveInfinity;
        for (int rank = 0; rank < Ranks; rank++)
        {
            float distance = Vector3.Distance(camera, Vector3.Transform(point, step.Apply(in plane, rank)));
            Assert.True(float.IsFinite(distance), $"rank {rank}: {distance}");
            Assert.True(distance < previous, $"rank {rank}: {distance} after {previous}");
            Assert.True(distance > full * 0.98f, $"rank {rank}: {distance} of {full}");
            previous = distance;
        }
    }
}
