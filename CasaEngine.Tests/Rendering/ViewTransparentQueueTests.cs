using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CasaEngine.Tests.Serialization;
using Xunit;

namespace CasaEngine.Tests.Rendering;

public class ViewTransparentQueueTests
{
    [Fact]
    public void DistantMeshesSortByViewDepthWithoutClamping_AndEqualDepthsKeepSubmissionOrder()
    {
        Assert.True(ViewTransparentQueue.CompareOrder(false, -1000.0f, 1, 0, 1, false, -900.0f, 0, 0, 0) < 0);
        Assert.True(ViewTransparentQueue.CompareOrder(false, -900.0f, 0, 2, 1, false, -900.0f, 1, 0, 0) < 0);
        Assert.True(ViewTransparentQueue.CompareOrder(false, -900.0f, 0, 2, 0, false, -900.0f, 0, 3, 0) < 0);
        Assert.True(ViewTransparentQueue.CompareOrder(true, -1000.0f, 0, 0, 0, false, -1.0f, 1, 0, 1) > 0);
    }

    [Fact]
    public void BackgroundGroupsSortBeforeCoverageDepthAndStableTies()
    {
        var blend = new BackgroundMeshPass.DrawKey(0, true, -5f, 10, 1);
        Assert.True((blend with { Priority = int.MinValue }).CompareTo(new(int.MaxValue, false, 0f, 0, 0)) < 0);
        Assert.True(new BackgroundMeshPass.DrawKey(0, false, 0f, 11, 0).CompareTo(blend) < 0);
        Assert.True((blend with { Depth = -8f, SubmissionOrder = 11 }).CompareTo(blend) < 0);
        Assert.True((blend with { SubmissionOrder = 9, PrimitiveIndex = 2 }).CompareTo(blend) < 0);
        Assert.True((blend with { PrimitiveIndex = 0 }).CompareTo(blend) < 0);
    }

    [Fact]
    public void AMeshWithANonFiniteDepthIsSkippedAndWarnedOnce()
    {
        using var warnings = WarningCapture.Start();
        var queue = new ViewTransparentQueue();
        var wrong = new StaticModelMesh { Name = "nan " + Guid.NewGuid().ToString("N") };
        var valid = new StaticModelMesh();

        for (int frame = 0; frame < 3; frame++)
        {
            queue.AddStatic(null!, new RenderItem { Mesh = valid }, -10f, false, 0, 0, 0);
            queue.AddStatic(null!, new RenderItem { Mesh = wrong }, float.NaN, false, 1, 0, 0);
            queue.AddStatic(null!, new RenderItem { Mesh = valid }, -20f, false, 2, 0, 0);

            Assert.Equal(2, queue.Count);
            queue.Clear();
        }

        Assert.Single(warnings.Containing(wrong.Name));
    }

    [Fact]
    public void OpposingViewsReverseTheOrderForTheSameWorldCenters()
    {
        Matrix forward = Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up);
        Matrix backward = Matrix.CreateLookAt(new Vector3(0, 0, -1500), Vector3.Zero, Vector3.Up);
        Matrix near = Matrix.CreateTranslation(0, 0, -500);
        Matrix far = Matrix.CreateTranslation(0, 0, -1000);

        float nearForward = ViewTransparentQueue.GetViewDepth(Vector3.Zero, near, forward);
        float farForward = ViewTransparentQueue.GetViewDepth(Vector3.Zero, far, forward);
        float nearBackward = ViewTransparentQueue.GetViewDepth(Vector3.Zero, near, backward);
        float farBackward = ViewTransparentQueue.GetViewDepth(Vector3.Zero, far, backward);

        Assert.True(ViewTransparentQueue.CompareOrder(false, farForward, 1, 0, 1, false, nearForward, 0, 0, 0) < 0);
        Assert.True(ViewTransparentQueue.CompareOrder(false, nearBackward, 0, 0, 0, false, farBackward, 1, 0, 1) < 0);
    }

    [Fact]
    public void StaticSubmeshCentersUseTheirIndexedRangesAndRefreshAfterChanges()
    {
        var mesh = new StaticModelMesh();
        mesh.SetData(Vertices(-10, -900), new uint[] { 0, 1, 2, 0, 1, 2 });
        var first = new SubMesh { IndexStart = 0, PrimitiveCount = 1 };
        var second = new SubMesh { IndexStart = 3, PrimitiveCount = 1, VertexOffset = 3 };

        Assert.Equal(-10.0f, mesh.GetDrawCenter(first).Z);
        Assert.Equal(-900.0f, mesh.GetDrawCenter(second).Z);

        second.VertexOffset = 0;
        Assert.Equal(-10.0f, mesh.GetDrawCenter(second).Z);
        second.VertexOffset = 3;
        mesh.SetData(Vertices(-20, -1100), new uint[] { 0, 1, 2, 0, 1, 2 });
        Assert.Equal(-1100.0f, mesh.GetDrawCenter(second).Z);
    }

    [Fact]
    public void InvalidSubmeshIndicesReportTheMesh()
    {
        var mesh = new StaticModelMesh { Name = "invalid-range" };
        mesh.SetData(Vertices(-10, -20), new uint[] { 0, 1, 2 });
        var subMesh = new SubMesh { IndexStart = 2, PrimitiveCount = 1 };

        var error = Assert.Throws<InvalidOperationException>(() => mesh.GetDrawCenter(subMesh));
        Assert.Contains("invalid-range", error.Message);
    }

    private static VertexPositionNormalTexture[] Vertices(float firstZ, float secondZ)
        => new[]
        {
            Vertex(-1, -1, firstZ), Vertex(1, -1, firstZ), Vertex(0, 1, firstZ),
            Vertex(-1, -1, secondZ), Vertex(1, -1, secondZ), Vertex(0, 1, secondZ),
        };

    private static VertexPositionNormalTexture Vertex(float x, float y, float z)
        => new(new Vector3(x, y, z), Vector3.UnitZ, Vector2.Zero);
}
