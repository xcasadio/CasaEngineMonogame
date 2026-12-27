using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Application;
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

    // A backdrop as a consumer project poses it: a root posed like the camera, 421 units from the origin of the world, and
    // layers of 512 x 512 texels centred on the camera axis at depth d, scaled by d / 386, the nearest 0.125 unit away.
    private static readonly Vector3 BackdropPosition = new(57.075665f, 6.2659917f, -421.63568f);
    private static readonly Quaternion BackdropRotation = new(-0.05284238f, -0.060380246f, -0.0032480457f, 0.99677044f);
    private static readonly (float Depth, float Scale)[] BackdropLayers =
    {
        (41.84375f, 0.1084035f), (40.28125f, 0.10435557f), (38.71875f, 0.10030764f), (34.0625f, 0.08824482f),
        (18.4375f, 0.047765546f), (9.5625f, 0.024773316f), (0.125f, 0.0003238342f),
    };

    [Theory]
    [InlineData(1440, 1080, 4.5f, true)]
    [InlineData(960, 720, 3f, false)]
    public void LayersOfABackdropFarFromTheOrigin_GetTheSameGrid_AlongTheirChain(int width, int height, float texelPixels,
        bool singleViewDisagrees)
    {
        // The camera holds the rotation normalized, as measured in that project (w = 0.99677056); the root keeps the written one.
        var camera = new PerspectiveCameraComponent { Position = BackdropPosition, Orientation = Quaternion.Normalize(BackdropRotation) };
        // The view as the camera builds it: its world matrix without scale, inverted in single precision.
        var view = Matrix.Invert(camera.WorldMatrixNoScale);
        var projection = Matrix.CreatePerspectiveFieldOfView(0.60281813f, (float)width / height, 0.015625f, 43.40625f);
        var root = new TransformComponent { Position = BackdropPosition, Orientation = BackdropRotation };
        var quad = Matrix.CreateScale(512f, 512f, 1f);

        var singleViewGrids = new HashSet<(Vector2, Vector2)>();
        foreach (var (depth, scale) in BackdropLayers)
        {
            var layer = new TransformComponent { Position = new Vector3(0f, 0f, -depth), Scale = new Vector3(scale, scale, 1f), Parent = root };

            Assert.True(ScreenTexelGrid.TryCompute(layer, in quad, camera, in view, in projection, width, height, 512, 512,
                out var origin, out var size));
            Assert.Equal(new Vector2(width / 2f - 256f * texelPixels, height / 2f - 256f * texelPixels), origin);
            Assert.Equal(new Vector2(texelPixels, texelPixels), size);

            // The same layer with the camera's single-precision view, as before the view was rebuilt in double precision.
            if (ScreenTexelGrid.TryCompute(layer, in quad, null, in view, in projection, width, height, 512, 512,
                    out var singleViewOrigin, out var singleViewSize))
            {
                singleViewGrids.Add((singleViewOrigin, singleViewSize));
            }
        }

        // With the single-precision view the nearest layer does not agree with the others at 4.5 pixels per texel (measured in a
        // consumer project: a texel of 4.5009766 pixels and an origin a quarter of a pixel away); at 3 the gap stays within the
        // rounding. That is what the view in double precision repairs.
        if (singleViewDisagrees)
        {
            Assert.True(singleViewGrids.Count > 1, $"grids with the single-precision view: {string.Join(", ", singleViewGrids)}");
        }
    }

    // A layer under the root of a child entity gets the root of the parent entity once, like the matrix that draws it.
    [Fact]
    public void ALayerInAChildEntity_GetsTheGridOfTheMatrixThatAppliesTheParentEntityOnce()
    {
        var parentRoot = new TransformComponent { LocalPosition = new Vector3(3f, 0f, 0f) };
        var childRoot = new TransformComponent();
        var layer = new TransformComponent { LocalPosition = new Vector3(0f, 0f, -10f), LocalScale = new Vector3(0.05f, 0.05f, 1f) };
        var parent = new Entity { RootComponent = parentRoot };
        var child = new Entity { RootComponent = childRoot };
        parent.AddChild(child);
        childRoot.AddChildComponent(layer);
        var view = Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up);
        var projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView, 4f / 3f, 0.1f, 1000f);
        var viewProjection = view * projection;
        var quad = Matrix.CreateScale(SourceWidth, SourceHeight, 1f);
        var once = quad * layer.LocalTransform.LocalMatrixWithScale * Matrix.CreateTranslation(3f, 0f, 0f);

        Assert.True(ScreenTexelGrid.TryCompute(layer, in quad, null, in view, in projection, 1440, 1080, SourceWidth,
            SourceHeight, out var origin, out var size));
        Assert.True(ScreenTexelGrid.TryCompute(in once, in viewProjection, 1440, 1080, SourceWidth, SourceHeight,
            out var expectedOrigin, out var expectedSize));

        Assert.Equal(expectedOrigin, origin);
        Assert.Equal(expectedSize, size);
    }

    // A layer held by a bone gets the grid of the matrix that draws it (ADR-0547), whatever the attachment follows. It is turned
    // back towards the camera, so that it has a grid.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ALayerHeldByABone_GetsTheGridOfItsMatrix(bool absoluteRotation, bool absoluteScale)
    {
        var (attachment, layer) = LayerHeldByABone(new BoneAttachmentComponent
        {
            AbsoluteRotation = absoluteRotation, AbsoluteScale = absoluteScale,
        });
        layer.LocalOrientation = Quaternion.Inverse(attachment.Orientation);

        AssertGridOfItsMatrix(layer, Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up));
    }

    // The bone also enters the chain of a camera it holds. Far from the origin of the world, the view of the frame is given a
    // small error, less than the agreement asked of the rebuilt one: the grid is the exact one only if the view is rebuilt from
    // the chain. Nothing scales the chain, whose translation without scale would differ, so the layer is placed in the camera by
    // its local matrix.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALayerSeenByACameraHeldByABone_GetsTheGridOfItsMatrix(bool absoluteRotation)
    {
        var (attachment, layer) = LayerHeldByABone(new BoneAttachmentComponent { AbsoluteRotation = absoluteRotation },
            new Vector3(1000f, 1100f, -1200f), scaled: false);
        var camera = new PerspectiveCameraComponent { Parent = attachment };
        layer.LocalOrientation = Quaternion.Identity;
        layer.LocalPosition = new Vector3(0f, 0f, -10f);

        var view = Matrix.Invert(camera.WorldMatrixNoScale);
        view.Translation *= 1.00005f;
        var projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView, 4f / 3f, 0.1f, 1000f);
        var quad = Matrix.CreateScale(SourceWidth, SourceHeight, 1f);
        var inCamera = quad * layer.LocalTransform.LocalMatrixWithScale;

        Assert.True(ScreenTexelGrid.TryCompute(in inCamera, in projection, 1440, 1080, SourceWidth, SourceHeight,
            out var expectedOrigin, out var expectedSize));
        Assert.True(ScreenTexelGrid.TryCompute(layer, in quad, camera, in view, in projection, 1440, 1080, SourceWidth, SourceHeight,
            out var origin, out var size));
        Assert.Equal(expectedOrigin, origin);
        Assert.Equal(expectedSize, size);

        ScreenTexelGrid.TryCompute(layer, in quad, null, in view, in projection, 1440, 1080, SourceWidth, SourceHeight,
            out var givenViewOrigin, out _);
        Assert.NotEqual(expectedOrigin, givenViewOrigin);
    }

    private static (BoneAttachmentComponent Attachment, TransformComponent Layer) LayerHeldByABone(BoneAttachmentComponent attachment,
        Vector3? meshPosition = null, bool scaled = true)
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var mesh = new SkinnedMeshComponent
        {
            SkinnedMesh = BoneAttachmentTestRig.CreateSkinnedMesh(scaled ? new Vector3(2f) : null),
            LocalPosition = meshPosition ?? new Vector3(-3f, 0.5f, -10f),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.6f),
            LocalScale = new Vector3(scaled ? 0.5f : 1f),
        };
        attachment.Name = "Grip";
        attachment.BoneName = BoneAttachmentTestRig.HandBone;
        mesh.AddChildComponent(attachment);
        var actor = new Entity { Name = "Actor", RootComponent = mesh };
        var layer = new TransformComponent { LocalPosition = new Vector3(0f, 0.25f, 0f), LocalScale = new Vector3(0.05f, 0.05f, 1f) };
        actor.AddChild(new Entity { Name = "Held", RootComponent = layer, ParentAttachmentName = "Grip" });
        world.AddEntity(actor);
        world.Update(0f);
        Assert.True(mesh.PlayAnimation(BoneAttachmentTestRig.ClipName, false));
        world.Update(1f);
        _ = attachment.WorldMatrixWithScale;
        Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
        return (attachment, layer);
    }

    private static void AssertGridOfItsMatrix(SceneComponent layer, Matrix view)
    {
        var projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView, 4f / 3f, 0.1f, 1000f);
        var viewProjection = view * projection;
        var quad = Matrix.CreateScale(SourceWidth, SourceHeight, 1f);
        var drawn = quad * layer.WorldMatrixWithScale;

        Assert.True(ScreenTexelGrid.TryCompute(in drawn, in viewProjection, 1440, 1080, SourceWidth, SourceHeight,
            out var expectedOrigin, out var expectedSize));
        Assert.True(ScreenTexelGrid.TryCompute(layer, in quad, null, in view, in projection, 1440, 1080, SourceWidth, SourceHeight,
            out var origin, out var size));

        // One step of the grids: the expected values are computed in single precision.
        Assert.Equal(expectedOrigin.X, origin.X, (float)ScreenTexelGrid.OriginStep);
        Assert.Equal(expectedOrigin.Y, origin.Y, (float)ScreenTexelGrid.OriginStep);
        Assert.Equal(expectedSize.X, size.X, (float)ScreenTexelGrid.TexelSizeStep);
        Assert.Equal(expectedSize.Y, size.Y, (float)ScreenTexelGrid.TexelSizeStep);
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
