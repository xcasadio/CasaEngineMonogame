using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The grid of a sprite drawn with the screen texel snap (ADR-0301): layers at different depths that project to the same
/// rectangle get the same values, and a sprite that does not project to an axis-aligned rectangle has none.
/// </summary>
public sealed class ScreenTexelGridTests
{
    // A picture of 240 design lines, seen through a camera whose projection distance is ProjectionDistance units: a layer at
    // depth d scaled by d / ProjectionDistance covers the same rectangle whatever d.
    private const float ProjectionDistance = 300f;
    private const int SourceWidth = 512;
    private const int SourceHeight = 512;
    private const int HotspotX = 200;
    private const int HotspotY = 150;

    private static readonly float FieldOfView = 2f * MathF.Atan(120f / ProjectionDistance);

    [Theory]
    [InlineData(1440, 1080, 4.5f)]
    [InlineData(1092, 819, 3.4125f)]
    public void LayersAtDifferentDepths_GetTheSameGrid(int width, int height, float texelPixels)
    {
        var viewProjection = ViewProjection(width, height);

        Assert.True(ScreenTexelGrid.TryCompute(LayerWorld(3.7f), in viewProjection, width, height, SourceWidth, SourceHeight,
            out var nearOrigin, out var nearSize));
        Assert.True(ScreenTexelGrid.TryCompute(LayerWorld(41.3f), in viewProjection, width, height, SourceWidth, SourceHeight,
            out var farOrigin, out var farSize));

        Assert.Equal(nearOrigin, farOrigin);
        Assert.Equal(nearSize, farSize);
        // Rounded to 1/1024 of a pixel.
        Assert.Equal(texelPixels, nearSize.X, 1.0f / 1024f);
        Assert.Equal(texelPixels, nearSize.Y, 1.0f / 1024f);

        // The hotspot is on the camera axis, at the centre of the viewport; the origin is rounded to a quarter of a pixel.
        Assert.Equal(width / 2f - HotspotX * texelPixels, nearOrigin.X, (float)ScreenTexelGrid.OriginStep / 2f);
        Assert.Equal(height / 2f - HotspotY * texelPixels, nearOrigin.Y, (float)ScreenTexelGrid.OriginStep / 2f);
    }

    [Fact]
    public void TheValues_AreOnTheirFixedGrids()
    {
        var viewProjection = ViewProjection(1093, 820);

        Assert.True(ScreenTexelGrid.TryCompute(LayerWorld(7.1f), in viewProjection, 1093, 820, SourceWidth, SourceHeight,
            out var origin, out var size));

        Assert.Equal(0.0, Remainder(origin.X, ScreenTexelGrid.OriginStep), 6);
        Assert.Equal(0.0, Remainder(origin.Y, ScreenTexelGrid.OriginStep), 6);
        Assert.Equal(0.0, Remainder(size.X, ScreenTexelGrid.TexelSizeStep), 6);
        Assert.Equal(0.0, Remainder(size.Y, ScreenTexelGrid.TexelSizeStep), 6);
    }

    [Fact]
    public void ASpriteRotatedAboutTheViewAxis_HasNoGrid()
    {
        var viewProjection = ViewProjection(1440, 1080);
        var world = LayerWorld(5f, Matrix.CreateRotationZ(0.1f));

        Assert.False(ScreenTexelGrid.TryCompute(in world, in viewProjection, 1440, 1080, SourceWidth, SourceHeight, out _, out _));
    }

    [Fact]
    public void ATiltedSprite_HasNoGrid()
    {
        var viewProjection = ViewProjection(1440, 1080);
        var world = LayerWorld(5f, Matrix.CreateRotationY(0.3f));

        Assert.False(ScreenTexelGrid.TryCompute(in world, in viewProjection, 1440, 1080, SourceWidth, SourceHeight, out _, out _));
    }

    [Fact]
    public void ASpriteBehindTheCamera_HasNoGrid()
    {
        var viewProjection = ViewProjection(1440, 1080);
        var world = LayerWorld(-5f);

        Assert.False(ScreenTexelGrid.TryCompute(in world, in viewProjection, 1440, 1080, SourceWidth, SourceHeight, out _, out _));
    }

    [Fact]
    public void AnEmptyViewportOrSource_HasNoGrid()
    {
        var viewProjection = ViewProjection(1440, 1080);
        var world = LayerWorld(5f);

        Assert.False(ScreenTexelGrid.TryCompute(in world, in viewProjection, 0, 1080, SourceWidth, SourceHeight, out _, out _));
        Assert.False(ScreenTexelGrid.TryCompute(in world, in viewProjection, 1440, 1080, 0, SourceHeight, out _, out _));
    }

    private static Matrix ViewProjection(int width, int height)
    {
        var view = Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up);
        var projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView, (float)width / height, 0.1f, 1000f);
        return view * projection;
    }

    // The world matrix the sprite renderer gives an entry: the unit quad scaled to the source rectangle and moved by the
    // hotspot (SpriteRendererComponent.DrawSprite), then the transform of the component, a layer at depth d scaled by
    // d / ProjectionDistance.
    private static Matrix LayerWorld(float depth, Matrix? rotation = null)
    {
        var quad = Matrix.CreateScale(SourceWidth, SourceHeight, 1f)
                   * Matrix.CreateTranslation(-HotspotX + SourceWidth / 2f, HotspotY - SourceHeight / 2f, 0f);
        var scale = depth / ProjectionDistance;
        var component = Matrix.CreateScale(scale, scale, 1f) * (rotation ?? Matrix.Identity) * Matrix.CreateTranslation(0f, 0f, -depth);
        return quad * component;
    }

    private static double Remainder(float value, double step)
    {
        var steps = value / step;
        return Math.Abs(steps - Math.Round(steps));
    }
}
