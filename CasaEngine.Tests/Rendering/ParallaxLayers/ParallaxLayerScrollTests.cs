using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering.ParallaxLayers;

/// <summary>The movement a parallax layer makes alone (ADR-0612 D6).</summary>
public sealed class ParallaxLayerScrollTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void TheDistance_DoesNotDependOnTheRate(int rate)
    {
        var layer = new ParallaxLayerComponent { ScrollSpeed = new Vector2(20f, -8f) };
        for (int index = 0; index < rate * 3; index++)
        {
            layer.Update(1f / rate);
        }

        AssertNear(new Vector2(60f, -24f), layer.Scroll, 1e-3f);
    }

    [Fact]
    public void ChangingTheSpeed_NeverMovesTheLayer()
    {
        var layer = new ParallaxLayerComponent { ScrollSpeed = new Vector2(20f, 0f) };
        layer.Update(1.5f);

        layer.ScrollSpeed = Vector2.Zero;
        Assert.Equal(new Vector2(30f, 0f), layer.Scroll);
        layer.Update(5f);
        Assert.Equal(new Vector2(30f, 0f), layer.Scroll);

        layer.StartScrollSpeed(new Vector2(0f, 4f), 0f);
        Assert.Equal(new Vector2(0f, 4f), layer.ScrollSpeed);
        Assert.Equal(new Vector2(30f, 0f), layer.Scroll);
        layer.Update(1f);
        Assert.Equal(new Vector2(30f, 4f), layer.Scroll);
    }

    [Fact]
    public void ATransition_GivesTheSamePlace_HoweverItsTimeIsCut()
    {
        ParallaxLayerComponent whole = Start();
        whole.Update(3f);

        // Along x, 2 s from 20 to 4, 24 in all, then 1 s at 4.
        AssertNear(new Vector2(28f, 10f), whole.Scroll, 1e-5f);
        Assert.Equal(new Vector2(4f, 5f), whole.ScrollSpeed);

        ParallaxLayerComponent cut = Start();
        foreach (float seconds in new[] { 0.01f, 0.7f, 0f, 0.24f, 1.03f, 0.5f, 0.52f })
        {
            cut.Update(seconds);
        }

        AssertNear(whole.Scroll, cut.Scroll, 1e-5f);
        Assert.Equal(whole.ScrollSpeed, cut.ScrollSpeed);

        static ParallaxLayerComponent Start()
        {
            var layer = new ParallaxLayerComponent { ScrollSpeed = new Vector2(20f, 0f) };
            layer.StartScrollSpeed(new Vector2(4f, 5f), 2f);
            return layer;
        }
    }

    [Fact]
    public void ANewTransition_StartsFromTheSpeedReached_AndASpeedReplacesIt()
    {
        var layer = new ParallaxLayerComponent();
        layer.StartScrollSpeed(new Vector2(10f, 0f), 2f);
        layer.Update(1f);
        Assert.Equal(new Vector2(5f, 0f), layer.ScrollSpeed);
        Assert.Equal(new Vector2(2.5f, 0f), layer.Scroll);

        layer.StartScrollSpeed(Vector2.Zero, 1f);
        layer.Update(1f);
        Assert.Equal(Vector2.Zero, layer.ScrollSpeed);
        Assert.Equal(new Vector2(5f, 0f), layer.Scroll);

        layer.StartScrollSpeed(new Vector2(10f, 0f), 2f);
        layer.ScrollSpeed = new Vector2(0f, 1f);
        layer.Update(2f);
        Assert.Equal(new Vector2(0f, 1f), layer.ScrollSpeed);
        Assert.Equal(new Vector2(5f, 2f), layer.Scroll);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void ADurationThatIsNotOne_IsRefused(float seconds)
    {
        var layer = new ParallaxLayerComponent { ScrollSpeed = Vector2.One };

        Assert.Throws<ArgumentOutOfRangeException>(() => layer.StartScrollSpeed(Vector2.Zero, seconds));

        Assert.Equal(Vector2.One, layer.ScrollSpeed);
    }

    [Fact]
    public void AfterTenHours_ARepeatedLayerIsWhereItShouldBe()
    {
        const float speed = 37.3f;
        const float step = 1f / 60f;
        const int count = 10 * 3600 * 60;
        var layer = new ParallaxLayerComponent { ScrollSpeed = new Vector2(speed, -speed), RepeatSize = new Vector2(64f, 0f) };
        for (int index = 0; index < count; index++)
        {
            layer.Update(step);
        }

        double distance = (double)speed * step * count;
        Assert.Equal(Math.IEEERemainder(distance, 64.0), layer.Scroll.X, 1e-3);
        Assert.Equal((float)-distance, layer.Scroll.Y);
    }

    [Fact]
    public void ResetScroll_PutsTheLayerBack_AndKeepsItsSpeed()
    {
        var layer = new ParallaxLayerComponent { ScrollSpeed = new Vector2(20f, 0f) };
        layer.Update(1f);

        layer.ResetScroll();

        Assert.Equal(Vector2.Zero, layer.Scroll);
        Assert.Equal(new Vector2(20f, 0f), layer.ScrollSpeed);
        Assert.Equal(Vector2.Zero, layer.Clone().Scroll);
    }

    [Fact]
    public void Advancing_AllocatesNothing()
    {
        var layer = new ParallaxLayerComponent { RepeatSize = new Vector2(64f) };
        layer.StartScrollSpeed(new Vector2(20f, 4f), 1f);
        layer.Update(0.01f);

        long before = AllocationWindow.Start();
        for (int index = 0; index < 1000; index++)
        {
            layer.Update(0.01f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void AssertNear(Vector2 expected, Vector2 actual, float tolerance)
    {
        Assert.Equal(expected.X, actual.X, tolerance);
        Assert.Equal(expected.Y, actual.Y, tolerance);
    }
}

/// <summary>The same movement in a world and in what a view draws.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ParallaxLayerScrollDrawGpuTests
{
    [GpuFact]
    public void InAWorld_TheLayerMovesWithItsTime_HiddenToo_AndNotWhenItIsDisabled()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            var layer = new ParallaxLayerComponent { ScrollSpeed = new Vector2(20f, 0f) };
            var entity = scene.Add("sky", scene.Sprite(scene.Texture(8, Color.White), new Vector3(3f, 0f, 0f)), layer);
            RenderFrame frame = LayerScene.Frame2D(0f, 0f, 320, 240);
            Assert.Equal(new Vector3(3f, 0f, 0f), Assert.Single(scene.Queue(in frame)));

            scene.World.Update(0.5f);
            Assert.Equal(new Vector3(13f, 0f, 0f), Assert.Single(scene.Queue(in frame)));
            Assert.Equal(new Vector3(3f, 0f, 0f), entity.RootComponent.Position);

            entity.IsVisible = false;
            scene.World.Update(0.5f);
            Assert.Empty(scene.Queue(in frame));
            entity.IsVisible = true;
            Assert.Equal(new Vector3(23f, 0f, 0f), Assert.Single(scene.Queue(in frame)));

            entity.IsEnabled = false;
            scene.World.Update(0.5f);
            entity.IsEnabled = true;
            Assert.Equal(new Vector3(23f, 0f, 0f), Assert.Single(scene.Queue(in frame)));
        });
    }

    [GpuFact]
    public void TwoLayersAtTheSamePlace_StayTogetherThroughAChangeOfSpeed()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            var layers = new ParallaxLayerComponent[2];
            for (int index = 0; index < layers.Length; index++)
            {
                layers[index] = new ParallaxLayerComponent { ScrollSpeed = new Vector2(20f, 3f), ViewShare = new Vector2(0.3f) };
                scene.Add("layer" + index, scene.Sprite(scene.Texture(8, Color.White), Vector3.Zero), layers[index]);
            }

            RenderFrame frame = LayerScene.Frame2D(12f, 5f, 320, 240);
            for (int index = 0; index < 40; index++)
            {
                if (index == 10)
                {
                    Array.ForEach(layers, layer => layer.StartScrollSpeed(new Vector2(-4f, 0f), 0.3f));
                }

                scene.World.Update(0.013f + index * 0.0007f);
                List<Vector3> places = scene.Queue(in frame);
                Assert.Equal(2, places.Count);
                Assert.Equal(places[0], places[1]);
            }
        });
    }
}
