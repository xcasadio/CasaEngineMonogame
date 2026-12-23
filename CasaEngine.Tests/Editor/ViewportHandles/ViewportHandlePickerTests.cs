#nullable enable
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.ViewportHandles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

public sealed class ViewportHandlePickerTests
{
    private static readonly Viewport Viewport = new(0, 0, 800, 600);
    private static readonly Matrix PerspectiveView = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
    private static readonly Matrix Perspective = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 800f / 600f, 0.1f, 100f);

    // One world unit is one pixel, the origin at the center.
    private static readonly Matrix Orthographic = Matrix.CreateOrthographic(800f, 600f, 0.1f, 100f);

    private static List<ViewportHandleItem> Items(params Vector3[] positions)
    {
        var items = new List<ViewportHandleItem>();
        for (int index = 0; index < positions.Length; index++)
        {
            items.Add(new ViewportHandleItem(null!, new ViewportHandle(new ViewportHandleId("point", index), positions[index], ViewportHandleStyle.Primary, true)));
        }

        return items;
    }

    private static int Pick2d(Vector2 pointer, params Vector3[] positions)
        => ViewportHandlePicker.Pick(pointer, Viewport, PerspectiveView, Orthographic, Items(positions));

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(9f, 0)]
    [InlineData(11f, -1)]
    public void AHandle_IsHitWithinTenPixels(float offset, int expected)
        => Assert.Equal(expected, Pick2d(new Vector2(400f + offset, 300f), Vector3.Zero));

    [Fact]
    public void TheClosestToThePointer_Wins_WhateverItsDepth()
        => Assert.Equal(1, Pick2d(new Vector2(400f, 300f), new Vector3(5f, 0f, 5f), new Vector3(2f, 0f, -20f), new Vector3(-4f, 0f, 5f)));

    [Fact]
    public void OnATie_TheClosestToTheCameraWins()
    {
        Assert.Equal(1, Pick2d(new Vector2(400f, 300f), new Vector3(0f, 0f, -5f), new Vector3(0f, 0f, 5f)));
        Assert.Equal(0, Pick2d(new Vector2(400f, 300f), new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, -5f)));
    }

    [Fact]
    public void InPerspective_AHandleIsHitWhereItIsDrawn()
    {
        var position = new Vector3(2f, 1f, -3f);
        Vector3 projected = Viewport.Project(position, Perspective, PerspectiveView, Matrix.Identity);

        Assert.Equal(0, ViewportHandlePicker.Pick(new Vector2(projected.X + 3f, projected.Y), Viewport, PerspectiveView, Perspective, Items(position)));
    }

    [Fact]
    public void AHandleBehindTheCamera_IsNeverHit()
        => Assert.Equal(-1, ViewportHandlePicker.Pick(new Vector2(400f, 300f), Viewport, PerspectiveView, Perspective, Items(new Vector3(0f, 0f, 20f))));

    [Fact]
    public void AHandleOutsideTheViewport_IsNeverHit()
        // Its center is five pixels left of the viewport, the pointer on the edge.
        => Assert.Equal(-1, Pick2d(new Vector2(0f, 300f), new Vector3(-405f, 0f, 0f)));

    [Fact]
    public void Pick_AllocatesNothing()
    {
        var items = Items(Vector3.Zero, Vector3.One, new Vector3(100f, 0f, 0f));
        int picked = ViewportHandlePicker.Pick(Vector2.Zero, Viewport, PerspectiveView, Perspective, items);

        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            picked += ViewportHandlePicker.Pick(new Vector2(400f, 300f), Viewport, PerspectiveView, Perspective, items);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.NotEqual(int.MinValue, picked);
    }
}
