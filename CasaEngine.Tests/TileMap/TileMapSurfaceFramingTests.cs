using System.Reflection;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.TileMap;

/// <summary>The offscreen surface of a turned tile map frames the box of its corners.</summary>
public class TileMapSurfaceFramingTests
{
    private const float Side = 32f;

    [Theory]
    // Degrees about Z, X and Y.
    [InlineData(30f, 0f, 0f)]
    [InlineData(90f, 0f, 0f)]
    [InlineData(-135f, 0f, 0f)]
    [InlineData(0f, -60f, 0f)]
    [InlineData(0f, 0f, 150f)]
    [InlineData(20f, 30f, 40f)]
    public void ATurnedMap_FillsTheFrameWithoutLeavingIt(float aboutZ, float aboutX, float aboutY)
    {
        var (component, _) = TileMapMirroredHalfTurnTests.CreateMap();
        component.LocalPosition = new Vector3(3f, -2f, 5f);
        component.LocalScale = new Vector3(2f, 2f, 1f);
        component.LocalOrientation = Quaternion.CreateFromYawPitchRoll(
            MathHelper.ToRadians(aboutY), MathHelper.ToRadians(aboutX), MathHelper.ToRadians(aboutZ));

        Assert.True(TileMapSurfaceComponent.TryGetSurfaceSize(component, 1, out var width, out var height));
        var frame = Frame(component, width, height);

        var (min, max) = Project(component.WorldMatrixWithScale, frame);
        Assert.Equal(-1f, min.X, 3);
        Assert.Equal(-1f, min.Y, 3);
        Assert.Equal(1f, max.X, 3);
        Assert.Equal(1f, max.Y, 3);
        Assert.InRange(min.Z, 0f, 1f);
        Assert.InRange(max.Z, 0f, 1f);
    }

    [Theory]
    // Degrees about Y and the Z scale: a half turn, a mirror of the depth axis, a turn past a quarter.
    [InlineData(180f, 1f)]
    [InlineData(0f, -1f)]
    [InlineData(150f, 1f)]
    [InlineData(0f, 1f)]
    public void TheUpperLayers_StayInFrontInTheSurface(float aboutY, float scaleZ)
    {
        var (component, _) = TileMapMirroredHalfTurnTests.CreateMap();
        component.LocalScale = new Vector3(1f, 1f, scaleZ);
        component.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(aboutY));
        Assert.True(TileMapSurfaceComponent.TryGetSurfaceSize(component, 1, out var width, out var height));
        var frame = Frame(component, width, height);
        var world = component.WorldMatrixWithScale;

        float Depth(float layerZ)
            => Vector3.Transform(Vector3.Transform(new Vector3(16f, -16f, layerZ), world), frame.ViewProjection).Z;

        Assert.True(Depth(1f) < Depth(0f), $"The upper layer is at {Depth(1f)}, the lower one at {Depth(0f)}.");
    }

    [Fact]
    public void TheTargetOfATurnedMap_HasTheSizeOfItsBoxInMapPixels()
    {
        var (component, _) = TileMapMirroredHalfTurnTests.CreateMap();
        component.LocalScale = new Vector3(0.05f, 0.05f, 1f);
        component.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver4);

        Assert.True(TileMapSurfaceComponent.TryGetSurfaceSize(component, 2, out var width, out var height));

        // 32 * (cos 45 + sin 45) = 45.25 map pixels on each side.
        Assert.Equal(92, width);
        Assert.Equal(92, height);
    }

    [Theory]
    // Degrees about X and the depth offset of the layer.
    [InlineData(60f, 1.8f)]
    [InlineData(60f, -2f)]
    [InlineData(-45f, 5f)]
    public void AnOffsetLayerOfATiltedMap_StaysInTheFrame(float aboutX, float zOffset)
    {
        var (component, _) = TileMapMirroredHalfTurnTests.CreateMap();
        component.TileMapData.Layers[0].zOffset = zOffset;
        component.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.ToRadians(aboutX));
        Assert.True(TileMapSurfaceComponent.TryGetSurfaceSize(component, 1, out var width, out var height));
        var frame = Frame(component, width, height);
        var world = component.WorldMatrixWithScale;

        for (var corner = 0; corner < 4; corner++)
        {
            var local = new Vector3(Side * (corner % 2), -Side * (corner / 2), zOffset);
            var point = Vector3.Transform(Vector3.Transform(local, world), frame.ViewProjection);
            Assert.InRange(point.X, -1.001f, 1.001f);
            Assert.InRange(point.Y, -1.001f, 1.001f);
            Assert.InRange(point.Z, 0f, 1f);
        }
    }

    [Theory]
    // A quarter turn about Z shows the Y axis of the map across the surface: each side keeps one texel per map pixel.
    [InlineData(4f, 1f, 32, 32)]
    [InlineData(1f, 4f, 32, 32)]
    [InlineData(0.25f, 3f, 32, 32)]
    public void TheTargetOfAQuarterTurnedMap_KeepsTheResolutionOfItsPixels(float scaleX, float scaleY, int expectedWidth,
        int expectedHeight)
    {
        var (component, _) = TileMapMirroredHalfTurnTests.CreateMap();
        component.LocalScale = new Vector3(scaleX, scaleY, 1f);
        component.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);

        Assert.True(TileMapSurfaceComponent.TryGetSurfaceSize(component, 1, out var width, out var height));

        Assert.Equal((expectedWidth, expectedHeight), (width, height));
    }

    [Fact]
    public void AMapWithoutRotation_KeepsTheTargetOfItsPixels()
    {
        var (component, _) = TileMapMirroredHalfTurnTests.CreateMap();
        component.LocalScale = new Vector3(3f, 0.5f, 1f);

        Assert.True(TileMapSurfaceComponent.TryGetSurfaceSize(component, 1, out var width, out var height));

        Assert.Equal((int)Side, width);
        Assert.Equal((int)Side, height);
    }

    private static RenderFrame Frame(TileMapComponent component, int width, int height)
        => (RenderFrame)typeof(TileMapSurfaceComponent)
            .GetMethod("BuildRenderFrame", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, new object[] { component, width, height })!;

    private static (Vector3 Min, Vector3 Max) Project(Matrix world, RenderFrame frame)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var corner = 0; corner < 4; corner++)
        {
            var local = new Vector3(Side * (corner % 2), -Side * (corner / 2), 0f);
            var point = Vector3.Transform(Vector3.Transform(local, world), frame.ViewProjection);
            min = Vector3.Min(min, point);
            max = Vector3.Max(max, point);
        }

        return (min, max);
    }
}
