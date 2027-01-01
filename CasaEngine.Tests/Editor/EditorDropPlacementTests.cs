using CasaEngine.Editor.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>An asset dropped in the view goes under the pointer.</summary>
public sealed class EditorDropPlacementTests
{
    private static readonly Ray Down = new(new Vector3(2, 10, 5), Vector3.Normalize(new Vector3(0, -1, -1)));

    private static void Near(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"expected {expected}, got {actual}");

    [Fact]
    public void ASurfaceUnderThePointer_HoldsTheDrop()
        => Near(Down.Position + Down.Direction * 3, EditorDropPlacement.InSpace(Down, 3f, Vector3.Up, 10f));

    [Fact]
    public void ASurfaceWithinTwentyTimesTheDistanceOfTheTarget_HoldsTheDrop()
        => Near(Down.Position + Down.Direction * 199, EditorDropPlacement.InSpace(Down, 199f, Vector3.Up, 10f));

    [Fact]
    public void ASurfaceFartherThanThat_IsOutOfReach_AsTheGridIs()
    {
        var ray = new Ray(new Vector3(0, 10, 0), Vector3.Normalize(new Vector3(0, -0.001f, -1)));

        Near(ray.Position + ray.Direction * 10, EditorDropPlacement.InSpace(ray, 10000f, Vector3.Up, 10f));
    }

    [Fact]
    public void WithoutSurface_TheDropGoesOnTheGrid()
        => Near(new Vector3(2, 0, -5), EditorDropPlacement.InSpace(Down, null, Vector3.Up, 10f));

    [Fact]
    public void TheGridFollowsTheUpAxis()
    {
        var ray = new Ray(new Vector3(1, 2, 10), Vector3.Normalize(new Vector3(0, 1, -1)));

        Near(new Vector3(1, 12, 0), EditorDropPlacement.InSpace(ray, null, Vector3.UnitZ, 10f));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0f)]
    [InlineData(-0.001f)]
    public void WithoutSurfaceOrReachableGrid_TheDropGoesAtTheDistanceOfTheTarget(float vertical)
    {
        var ray = new Ray(new Vector3(0, 10, 0), Vector3.Normalize(new Vector3(0, vertical, -1)));

        Near(ray.Position + ray.Direction * 7, EditorDropPlacement.InSpace(ray, null, Vector3.Up, 7f));
    }

    [Fact]
    public void InA2dView_TheDropGoesUnderThePointer_AtTheDepthOfTheTarget()
    {
        var ray = new Ray(new Vector3(30, 40, 1000), Vector3.Forward);

        Near(new Vector3(30, 40, 2), EditorDropPlacement.InPlane(ray, 2f));
    }
}
