using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering.Depth;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The parts of a sprite drawn in a plane of the world (ADR-0391): the corners, the flips and the order the renderer queues.
/// No GPU: the queue is read back.
/// </summary>
public class SpriteRendererComponentPlaneTests
{
    private static readonly Rectangle Source = new(8, 4, 20, 10);
    private static readonly Point Origin = new(5, 3);

    private static readonly Matrix Plane = Matrix.CreateScale(2f, 3f, 1f)
        * Matrix.CreateFromYawPitchRoll(0.6f, -0.3f, 0.25f)
        * Matrix.CreateTranslation(40f, -15f, 7f);

    private static readonly RenderSortKey2D Key = new(1, 2, 3, 0, 42, 0, 7);

    private static void AssertPoint(Vector3 expected, Vector3 actual)
    {
        Assert.True((expected - actual).Length() < 1e-3f, $"expected {expected}, got {actual}");
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.7f)]
    public void APart_IsPlacedInItsPlaneAsTheFlatOverloadPlacesIt_ThenTakenToTheWorld(float rotation)
    {
        var flat = new SpriteRendererQueueProbe();
        var turned = new SpriteRendererQueueProbe();
        Sprite sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);
        var position = new Vector2(12f, -9f);

        flat.Renderer.DrawSprite(sprite, position, rotation, Vector2.One, Color.White, 0f, false, SpriteEffects.None, Rectangle.Empty);
        turned.Renderer.DrawSprite(sprite, position, rotation, SpriteEffects.None, in Plane, Color.White, 5f, 0, Rectangle.Empty, false, false);

        var expected = flat[0].Vertices();
        var actual = turned[0].Vertices();
        for (int index = 0; index < expected.Length; index++)
        {
            AssertPoint(Vector3.Transform(expected[index].Position, Plane), actual[index].Position);
            Assert.Equal(expected[index].Texel, actual[index].Texel);
        }
    }

    [Theory]
    [InlineData(SpriteEffects.None, 8f, 4f)]
    [InlineData(SpriteEffects.FlipHorizontally, 28f, 4f)]
    [InlineData(SpriteEffects.FlipVertically, 8f, 14f)]
    [InlineData(SpriteEffects.FlipHorizontally | SpriteEffects.FlipVertically, 28f, 14f)]
    public void AFlip_ChangesTheTexelOfTheTopLeftCorner_NotTheCorner(SpriteEffects effects, float u, float v)
    {
        var probe = new SpriteRendererQueueProbe();
        Sprite sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);

        probe.Renderer.DrawSprite(sprite, Vector2.Zero, 0f, effects, in Plane, Color.White, 5f, 0, Rectangle.Empty, false, false);

        AssertPoint(Vector3.Transform(new Vector3(-Origin.X, Origin.Y, 0f), Plane), probe[0].CornerAt(new Vector2(u, v)));
    }

    [Fact]
    public void PartsOfOneSprite_AreOrderedByTheGivenZ_ThenTheDrawOrder_ThenTheCalls_WhateverTheirPlace()
    {
        var probe = new SpriteRendererQueueProbe();
        Sprite sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);
        //  In this plane the z of the world follows the x of the part: the place alone would order them otherwise.
        Matrix plane = Matrix.CreateRotationY(-MathHelper.PiOver2);

        void Queue(int id, float x, float sortZ, int drawOrder)
        {
            probe.Renderer.DrawSprite(sprite, new Vector2(x, 0f), 0f, SpriteEffects.None, in plane, new Color(id, 0, 0), sortZ, drawOrder, Rectangle.Empty, false, false);
        }

        Queue(3, 100f, 5f, 2);
        Queue(1, -300f, 5f, 1);
        probe.Renderer.DrawQuad(SpriteRendererQueueProbe.CreateTexture(64), Source, Vector2.Zero, new Vector3(0f, 1f, 900f), new Vector3(1f, 1f, 900f),
            new Vector3(0f, 0f, 900f), new Vector3(1f, 0f, 900f), new Color(2, 0, 0), 5f, 1, Rectangle.Empty);
        Queue(4, 0f, 5f, 2);
        Queue(5, 500f, 4f, 0);
        Queue(0, -500f, 6f, 9);

        probe.Renderer.FillVertices();

        for (int index = 0; index < 6; index++)
        {
            Assert.Equal(index, probe[index].Get<Color>("Color").R);
        }
    }

    [Fact]
    public void AQuad_KeepsItsFourCorners_AndItsWindowMovedByTheOffset_WithTheSpriteEffectAndNoCulling()
    {
        var probe = new SpriteRendererQueueProbe();
        Vector3 topLeft = new(1f, 20f, 3f), topRight = new(30f, 22f, -4f), bottomLeft = new(2f, 1f, 6f), bottomRight = new(33f, 0f, 8f);
        var scissor = new Rectangle(1, 2, 3, 4);

        probe.Renderer.DrawQuad(SpriteRendererQueueProbe.CreateTexture(64), Source, new Vector2(1f, 0.5f), topLeft, topRight, bottomLeft, bottomRight,
            Color.Coral, 5f, 4, scissor);

        SpriteRendererQueueProbe.Entry entry = probe[0];
        AssertPoint(topLeft, entry.CornerAt(new Vector2(9f, 4.5f)));
        AssertPoint(topRight, entry.CornerAt(new Vector2(29f, 4.5f)));
        AssertPoint(bottomLeft, entry.CornerAt(new Vector2(9f, 14.5f)));
        AssertPoint(bottomRight, entry.CornerAt(new Vector2(29f, 14.5f)));
        Assert.True(entry.Get<bool>("NoCull"));
        Assert.False(entry.Get<bool>("PsxQuad"));
        Assert.False(entry.Get<bool>("HasSortKey"));
        Assert.Equal(5f, entry.Get<float>("SortZ"));
        Assert.Equal(4, entry.Get<int>("DrawOrder"));
        Assert.Equal(Color.Coral, entry.Get<Color>("Color"));
        Assert.Equal(scissor, entry.Get<Rectangle>("ScissorRectangle"));
    }

    [Theory]
    [InlineData(SpritePsxSemiTransparency.Mode0, SpriteBlendMode.AlphaBlend)]
    [InlineData(SpritePsxSemiTransparency.Mode3, SpriteBlendMode.Additive)]
    public void WithASortKeyAndAMode_APartAndAQuad_QueueTwoEntriesOfTheSameKeyAndCorners(SpritePsxSemiTransparency mode, SpriteBlendMode blend)
    {
        var probe = new SpriteRendererQueueProbe();
        Sprite sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);

        probe.Renderer.DrawSprite(sprite, Vector2.Zero, 0f, SpriteEffects.None, in Plane, Color.White, in Key, mode, Rectangle.Empty, false, true);
        probe.Renderer.DrawQuad(sprite.Texture.Resource, Source, Vector2.Zero, Vector3.Up, Vector3.One, Vector3.Zero, Vector3.Right, Color.White,
            in Key, mode, Rectangle.Empty);

        Assert.Equal(4, probe.Queue.Count);
        Color stpColor = mode == SpritePsxSemiTransparency.Mode3 ? new Color(64, 64, 64, 255) : Color.White;
        for (int first = 0; first < 4; first += 2)
        {
            Assert.Equal(SpriteBlendMode.Opaque, probe[first].Get<SpriteBlendMode>("BlendMode"));
            Assert.Equal(blend, probe[first + 1].Get<SpriteBlendMode>("BlendMode"));
            Assert.Equal(probe[first].Get<float>("AlphaMin"), probe[first + 1].Get<float>("AlphaMax"));
            Assert.Equal(stpColor, probe[first + 1].Get<Color>("Color"));
            Assert.Equal(probe[first].Vertices(), probe[first + 1].Vertices());
            Assert.True(probe[first].Get<bool>("NoCull"));
            Assert.True(probe[first + 1].Get<bool>("NoCull"));
            Assert.True(probe[first].Get<bool>("HasSortKey"));
            Assert.Equal(Key, probe[first].Get<RenderSortKey2D>("SortKey"));
            Assert.Equal(Key, probe[first + 1].Get<RenderSortKey2D>("SortKey"));
        }
    }

    [Fact]
    public void AnEntryOfThePool_KeepsNothingOfItsPreviousUse()
    {
        var probe = new SpriteRendererQueueProbe();
        Sprite sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);
        probe.Renderer.DrawFacingSprite(sprite, in Plane, Color.Red, 2f, SpriteBlendMode.Additive, 77f, 9, true, new Rectangle(9, 9, 9, 9), false, this, twoSided: true, inViewSpace: true);
        probe.Renderer.DrawFacingSprite(sprite, in Plane, Color.Red, 2f, SpriteBlendMode.Additive, 77f, 9, true, new Rectangle(9, 9, 9, 9), false, this, twoSided: true, inViewSpace: true);
        probe.Clear();

        probe.Renderer.DrawQuad(sprite.Texture.Resource, Source, Vector2.Zero, Vector3.Up, Vector3.One, Vector3.Zero, Vector3.Right, Color.White, 5f, 0,
            Rectangle.Empty);
        probe.Renderer.DrawSprite(sprite, Vector2.Zero, 0f, Vector2.One, Color.White, 3f, false, SpriteEffects.None, Rectangle.Empty);

        for (int index = 0; index < 2; index++)
        {
            Assert.Equal(index == 0 ? 5f : 3f, probe[index].Get<float>("SortZ"));
            Assert.Equal(0, probe[index].Get<int>("DrawOrder"));
            Assert.Equal(1f, probe[index].Get<float>("ColorScale"));
            Assert.False(probe[index].Get<bool>("Translucent"));
            Assert.False(probe[index].Get<bool>("ScreenTexelFromWorldMatrix"));
            Assert.Null(probe[index].Get<object>("ScreenTexelOwner"));
            Assert.Equal(SpriteBlendMode.Opaque, probe[index].Get<SpriteBlendMode>("BlendMode"));
            Assert.Equal(index == 0, probe[index].Get<bool>("NoCull"));
            Assert.Equal(index == 0, probe[index].Get<bool>("InViewSpace"));
        }
    }

    [Fact]
    public void QueuingAPartAndAQuad_AllocatesNothing()
    {
        var probe = new SpriteRendererQueueProbe();
        Sprite sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);

        void Queue()
        {
            for (int index = 0; index < 100; index++)
            {
                probe.Renderer.DrawSprite(sprite, Vector2.Zero, 0f, SpriteEffects.None, in Plane, Color.White, 5f, 0, Rectangle.Empty, false, false);
                probe.Renderer.DrawQuad(sprite.Texture.Resource, Source, Vector2.Zero, Vector3.Up, Vector3.One, Vector3.Zero, Vector3.Right, Color.White,
                    in Key, SpritePsxSemiTransparency.Mode0, Rectangle.Empty);
            }
        }

        Queue();
        probe.Clear();
        long before = AllocationWindow.Start();
        Queue();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }
}
