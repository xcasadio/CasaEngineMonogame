using CasaEngine.Core.Math;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The render transform of ADR-0318: an attached root is drawn between its state before and after the last step while a
/// render scope is open, and read at its logic state outside it.
/// </summary>
public sealed class RenderInterpolationTransformTests
{
    private const double Step = 0.25d;

    private static (RenderInterpolationClock Clock, TransformComponent Root) CreateMovedRoot()
    {
        var clock = new RenderInterpolationClock(Step);
        var root = new TransformComponent();
        var entity = new Entity { RootComponent = root };
        root.AttachRenderInterpolation(clock);

        clock.Commit();
        clock.Advance(Step);
        root.LocalPosition = new Vector3(4f, 0f, 0f);
        root.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        root.LocalScale = new Vector3(3f, 3f, 3f);
        clock.Commit();
        Assert.NotNull(entity);
        return (clock, root);
    }

    private static void Drawn(RenderInterpolationClock clock, Action read)
    {
        clock.OpenRenderScope();
        try
        {
            read();
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void OutsideTheScope_TheLogicStateIsRead_WhateverTheAlpha()
    {
        var (clock, root) = CreateMovedRoot();
        clock.Advance(Step / 2d);

        Assert.Equal(0.5f, clock.Alpha, 4);
        Assert.Equal(new Vector3(4f, 0f, 0f), root.Position);
        Assert.Equal(new Vector3(4f, 0f, 0f), root.WorldMatrixWithScale.Translation);
        Assert.Equal(new Vector3(3f, 3f, 3f), root.LocalScale);
    }

    [Theory]
    [InlineData(0d, 0f)]
    [InlineData(0.5d, 2f)]
    [InlineData(1d, 4f)]
    public void InsideTheScope_TheDrawnStateIsBetweenTheTwoLastSteps(double fraction, float expectedX)
    {
        var (clock, root) = CreateMovedRoot();
        clock.Advance(Step * fraction);

        Drawn(clock, () =>
        {
            Assert.Equal(expectedX, root.Position.X, 4);
            Assert.Equal(expectedX, root.WorldMatrixWithScale.Translation.X, 4);
            Assert.Equal(expectedX, root.WorldMatrixNoScale.Translation.X, 4);
            Assert.Equal(expectedX, root.LocalTransform.LocalMatrixNoScale.Translation.X, 4);

            float expectedScale = 1f + 2f * (float)fraction;
            Assert.Equal(expectedScale, root.LocalScale.X, 4);

            var expectedOrientation = Quaternion.Slerp(Quaternion.Identity, Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2), (float)fraction);
            Assert.Equal(expectedOrientation.Y, root.Orientation.Y, 4);
            Assert.Equal(expectedOrientation.W, root.Orientation.W, 4);
        });

        Assert.Equal(4f, root.Position.X);
    }

    [Fact]
    public void AChildComponentAndAChildEntity_FollowTheDrawnRoot()
    {
        var (clock, root) = CreateMovedRoot();
        var child = new TransformComponent { LocalPosition = new Vector3(0f, 1f, 0f) };
        root.AddChildComponent(child);
        var childEntity = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(0f, 2f, 0f) } };
        root.Owner.AddChild(childEntity);
        clock.Advance(Step / 2d);

        Drawn(clock, () =>
        {
            Assert.Equal(2f, child.WorldMatrixNoScale.Translation.X, 4);
            Assert.Equal(2f, childEntity.RootComponent.WorldMatrixNoScale.Translation.X, 4);
        });

        Assert.Equal(4f, child.WorldMatrixNoScale.Translation.X, 4);
        Assert.Equal(4f, childEntity.RootComponent.WorldMatrixNoScale.Translation.X, 4);
    }

    [Fact]
    public void ResetInterpolation_DrawsTheCurrentStateWithoutInterpolating()
    {
        var (clock, root) = CreateMovedRoot();
        root.ResetInterpolation();
        clock.Advance(Step / 4d);

        Drawn(clock, () => Assert.Equal(4f, root.Position.X, 4));
    }

    [Fact]
    public void TwoStepsAtTheSameInstant_DrawFromTheStateBeforeTheFirst()
    {
        var (clock, root) = CreateMovedRoot();
        clock.Advance(Step);
        root.LocalPosition = new Vector3(6f, 0f, 0f);
        clock.Commit();
        root.LocalPosition = new Vector3(8f, 0f, 0f);
        clock.Commit();
        clock.Advance(Step / 2d);

        Drawn(clock, () => Assert.Equal(6f, root.Position.X, 4));
    }

    [Fact]
    public void AnEarlyStep_DrawsOnFromTheStateDrawnAtItsInstant()
    {
        var (clock, root) = CreateMovedRoot();
        clock.Advance(Step / 2d);
        root.LocalPosition = new Vector3(8f, 0f, 0f);
        clock.Commit();

        // Drawn at 2 when the step came, half way from 0 to 4: the drawing goes on from 2, not back to 4.
        Drawn(clock, () => Assert.Equal(2f, root.Position.X, 4));
        clock.Advance(Step / 4d);
        Drawn(clock, () => Assert.Equal(5f, root.Position.X, 4));
        clock.Advance(Step / 4d);
        Drawn(clock, () => Assert.Equal(8f, root.Position.X, 4));
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2d)]
    public void AStepOnTimeOrLate_DrawsFromTheLastStep(double intervals)
    {
        var (clock, root) = CreateMovedRoot();
        clock.Advance(Step * intervals);
        root.LocalPosition = new Vector3(8f, 0f, 0f);
        clock.Commit();

        Drawn(clock, () => Assert.Equal(4f, root.Position.X));
    }

    [Fact]
    public void AnEarlyStep_WithoutInterpolation_DrawsFromTheLastStep()
    {
        var (clock, root) = CreateMovedRoot();
        clock.IsEnabled = false;
        clock.Advance(Step / 2d);
        root.LocalPosition = new Vector3(8f, 0f, 0f);
        clock.Commit();
        clock.IsEnabled = true;

        Drawn(clock, () => Assert.Equal(4f, root.Position.X, 4));
    }

    [Fact]
    public void DrawingRaisesNoTransformEvent()
    {
        var (clock, root) = CreateMovedRoot();
        int events = 0;
        root.LocalTransform.PositionChanged += (_, _) => events++;
        root.LocalTransform.OrientationChanged += (_, _) => events++;
        root.LocalTransform.ScaleChanged += (_, _) => events++;
        clock.Advance(Step / 2d);

        Drawn(clock, () =>
        {
            _ = root.WorldMatrixWithScale;
            _ = root.Position;
            _ = root.Orientation;
        });

        Assert.Equal(0, events);
    }

    [Fact]
    public void DetachRenderInterpolation_DrawsTheLogicStateAgain()
    {
        var (clock, root) = CreateMovedRoot();
        clock.Advance(Step / 2d);
        root.DetachRenderInterpolation();

        Drawn(clock, () => Assert.Equal(4f, root.Position.X, 4));
        Assert.Null(root.RenderInterpolationClock);
        Assert.Equal(0, clock.AttachedCount);
    }

#if DEBUG
    [Fact]
    public void WritingATransformInsideTheScope_Throws()
    {
        var (clock, root) = CreateMovedRoot();
        var child = new TransformComponent();
        root.AddChildComponent(child);

        clock.OpenRenderScope();
        try
        {
            Assert.Throws<InvalidOperationException>(() => child.Position = new Vector3(1f, 2f, 3f));
            Assert.Throws<InvalidOperationException>(() => root.LocalTransform.Position = new Vector3(1f, 2f, 3f));
            Assert.Throws<InvalidOperationException>(() => root.LocalTransform.CopyFrom(new LocalTransform()));

            // A scope is per thread: another thread may write.
            var other = new TransformComponent();
            var thread = new Thread(() => other.LocalPosition = new Vector3(5f, 0f, 0f));
            thread.Start();
            thread.Join();
            Assert.Equal(new Vector3(5f, 0f, 0f), other.LocalPosition);
        }
        finally
        {
            clock.CloseRenderScope();
        }

        child.Position = new Vector3(1f, 2f, 3f);
    }
#endif

    [Fact]
    public void DrawnState_AllocatesNothing()
    {
        var (clock, root) = CreateMovedRoot();
        clock.Advance(Step / 3d);
        Drawn(clock, () => _ = root.WorldMatrixWithScale);

        clock.OpenRenderScope();
        try
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int index = 0; index < 1000; index++)
            {
                _ = root.WorldMatrixWithScale;
                _ = root.Position;
            }

            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }
}
