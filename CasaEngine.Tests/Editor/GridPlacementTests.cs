using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The 3d grid of the editor viewport scales with the camera distance and follows the pivot
/// (docs/tasks/editor-camera-scale-tasks.md, P3, P4 and P7): the spacing, the origin, the placement of a view and
/// the world matrix that draws the unit lines with them.
/// </summary>
public sealed class GridPlacementTests
{
    // ---- The spacing ----

    [Theory]
    [InlineData(0.5f, 1f)]
    [InlineData(1f, 1f)]
    [InlineData(10f, 1f)]
    [InlineData(99f, 1f)]
    [InlineData(99.99f, 1f)]
    [InlineData(100f, 10f)]
    [InlineData(999f, 10f)]
    [InlineData(1000f, 100f)]
    [InlineData(3000f, 100f)]
    [InlineData(9999f, 100f)]
    [InlineData(10000f, 1000f)]
    [InlineData(100000f, 10000f)]
    public void TheSpacing_IsAPowerOfTenOfTheDistance_WithAFloorOfOne(float distance, float expected)
    {
        Assert.Equal(expected, GridComponent.ComputeSpacing(distance));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-5f)]
    [InlineData(float.NaN)]
    public void TheSpacing_OfAnInvalidDistance_IsOne(float distance)
    {
        Assert.Equal(1f, GridComponent.ComputeSpacing(distance));
    }

    [Fact]
    public void TheSpacing_OfAnInfiniteDistance_Terminates()
    {
        Assert.True(GridComponent.ComputeSpacing(float.PositiveInfinity) >= 1f);
    }

    // ---- The origin ----

    [Fact]
    public void TheOrigin_WhenYIsUp_IsThePivotOnTheXzPlaneRoundedToTenSpacings()
    {
        Vector3 origin = GridComponent.ComputeOrigin(new Vector3(3700f, 28000f, 1234f), 100f, ViewportUpAxis.Y);

        Assert.Equal(new Vector3(4000f, 0f, 1000f), origin);
    }

    [Fact]
    public void TheOrigin_WhenZIsUp_IsThePivotOnTheXyPlaneRoundedToTenSpacings()
    {
        Vector3 origin = GridComponent.ComputeOrigin(new Vector3(3700f, 28000f, 300f), 100f, ViewportUpAxis.Z);

        Assert.Equal(new Vector3(4000f, 28000f, 0f), origin);
    }

    [Theory]
    [InlineData(5f, 10f)]
    [InlineData(-5f, -10f)]
    [InlineData(4.9f, 0f)]
    [InlineData(-4.9f, 0f)]
    public void TheOrigin_RoundsTheHalfwayPointAwayFromZero(float pivotX, float expectedX)
    {
        Vector3 origin = GridComponent.ComputeOrigin(new Vector3(pivotX, 0f, 0f), 1f, ViewportUpAxis.Y);

        Assert.Equal(expectedX, origin.X);
    }

    // ---- The placement of a view ----

    [Fact]
    public void AtTheStartDistanceAndPivotAtTheOrigin_TheWorldMatrixIsTheIdentity()
    {
        GridPlacement placement = GridComponent.ComputeGridPlacement(false, false, false, 10f, Vector3.Zero, ViewportUpAxis.Y);

        Assert.Equal(1f, placement.Spacing);
        Assert.Equal(Vector3.Zero, placement.Origin);
        Assert.Equal(Matrix.Identity, placement.ToWorldMatrix());
    }

    [Theory]
    [InlineData(ViewportUpAxis.Y)]
    [InlineData(ViewportUpAxis.Z)]
    // The view draws no grid in play (GridViewRules): only the value of the placement function is checked here.
    public void InPlayMode_ThePlacementIsTheFixedOne_WhateverTheControllerState(ViewportUpAxis upAxis)
    {
        GridPlacement placement = GridComponent.ComputeGridPlacement(true, false, false, 3000f, new Vector3(3700f, 28000f, 300f), upAxis);

        Assert.Equal(1f, placement.Spacing);
        Assert.Equal(Vector3.Zero, placement.Origin);
    }

    [Fact]
    public void InAFront2dView_TheGridIsTheOneOfTheFixedWorld()
    {
        GridPlacement placement = GridComponent.ComputeGridPlacement(false, true, false, 800f, new Vector3(300f, 200f, 0f), ViewportUpAxis.Y);

        Assert.Equal(1f, placement.Spacing);
        Assert.Equal(Vector3.Zero, placement.Origin);
    }

    [Fact]
    public void InA2dView_TheGridIsTheOneOfTheFixedWorld()
    {
        GridPlacement placement = GridComponent.ComputeGridPlacement(false, false, true, 3000f, new Vector3(3700f, 0f, 300f), ViewportUpAxis.Y);

        Assert.Equal(1f, placement.Spacing);
        Assert.Equal(Vector3.Zero, placement.Origin);
    }

    [Fact]
    public void AnEntityPreviewFramedOnLargeBounds_ScalesAndFollowsItsEntity()
    {
        // Bounds of diagonal 400 centred in (1000, 0, 1000): the framing distance is 1.5 x 400, Y up.
        GridPlacement placement = GridComponent.ComputeGridPlacement(false, false, false, 600f, new Vector3(1000f, 0f, 1000f), ViewportUpAxis.Y);

        Assert.Equal(10f, placement.Spacing);
        Assert.Equal(new Vector3(1000f, 0f, 1000f), placement.Origin);
    }

    [Fact]
    public void TheMainViewOfAZUpWorldFarFromTheOrigin_ScalesAndFollowsItsPivot()
    {
        GridPlacement placement = GridComponent.ComputeGridPlacement(false, false, false, 3000f, new Vector3(3700f, 28000f, 300f), ViewportUpAxis.Z);

        Assert.Equal(100f, placement.Spacing);
        Assert.Equal(new Vector3(4000f, 28000f, 0f), placement.Origin);
    }

    // ---- The world matrix ----

    [Fact]
    public void TheWorldMatrix_ScalesTheUnitLinesToTheSpacing_ThenMovesThemToTheOrigin()
    {
        var placement = new GridPlacement(100f, new Vector3(4000f, 28000f, 0f));

        Vector3 corner = Vector3.Transform(new Vector3(50f, -50f, 0f), placement.ToWorldMatrix());

        Assert.Equal(new Vector3(9000f, 23000f, 0f), corner);
    }

    [Fact]
    public void TheUnitLinesOfTheGrid_StayOnTheHorizonPlane_WhenScaledAndMoved()
    {
        var placement = new GridPlacement(10f, new Vector3(1000f, 0f, 1000f));
        Matrix world = placement.ToWorldMatrix();

        foreach (var vertex in GridComponent.BuildLines(ViewportUpAxis.Y))
        {
            Assert.Equal(0f, Vector3.Transform(vertex.Position, world).Y);
        }

        foreach (var vertex in GridComponent.BuildLines(ViewportUpAxis.Z))
        {
            Assert.Equal(0f, Vector3.Transform(vertex.Position, Matrix.CreateScale(10f) * Matrix.CreateTranslation(new Vector3(1000f, 1000f, 0f))).Z);
        }
    }
}
