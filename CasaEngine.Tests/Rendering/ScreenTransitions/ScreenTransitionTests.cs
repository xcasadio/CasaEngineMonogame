using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.ScreenTransitions;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenTransitions;

/// <summary>The data, the state and the geometry of the screen transitions (ADR-0456), without a device.</summary>
public sealed class ScreenTransitionTests
{
    private const int Width = 320;
    private const int Height = 240;

    private static readonly BlockTransition Gather = new()
    {
        Seconds = 2f, Columns = 20, Rows = 15, Order = BlockOrder.CentreFirst, StartSpreadSeconds = 0.6f, StartJitterSeconds = 0.4f,
        Motion = new GatherMotion { MinSeconds = 0.4f, MaxSeconds = 0.8f, Scatter = 1f },
    };

    private static readonly BlockTransition Fall = new()
    {
        Seconds = 2f, Columns = 20, Rows = 15, Order = BlockOrder.EdgesFirst, StartSpreadSeconds = 0.6f,
        Motion = new FallMotion { Gravity = 2.6f, MinJumpSpeed = 0.2f, MaxJumpSpeed = 1f, MaxSideSpeed = 0.6f },
    };

    private static readonly LineShakeTransition Lines = new() { Seconds = 0.6f, Lines = 240, MaxShift = 0.05f, ShakesPerSecond = 50f };

    private static readonly BlockTransition Shrink = new()
    {
        Seconds = 3f, Columns = 20, Rows = 15, Order = BlockOrder.AlternatingColumns, StartDelaySeconds = 1f, StartSpreadSeconds = 0.56f, ColumnSpreadSeconds = 0.18f,
        Motion = new ShrinkMotion { Seconds = 0.4f },
    };

    private static readonly LineStretchTransition Stretch = new() { Seconds = 3f, Lines = 240, StretchSeconds = 2f };

    [Theory]
    [InlineData(320, 240)]
    [InlineData(1003, 701)]
    public void TheBlocksAtRest_CoverTheViewOnce(int width, int height)
    {
        var covered = new int[width * height];
        for (var block = 0; block < Gather.Columns * Gather.Rows; block++)
        {
            Assert.True(ScreenTransitionGeometry.TryGetBlockPiece(Gather, 7, block, 0f, width, height, out var source, out var destination));
            Assert.Equal(source, destination);
            for (var y = source.Top; y < source.Bottom; y++)
            {
                for (var x = source.Left; x < source.Right; x++)
                {
                    covered[(y * width) + x]++;
                }
            }
        }

        Assert.All(covered, count => Assert.Equal(1, count));
    }

    [Fact]
    public void CentreFirst_StartsAtTheCentre_AndEndsAtTheCorners()
    {
        var order = Gather with { StartJitterSeconds = 0f };
        var centre = ScreenTransitionGeometry.GetBlockStart(order, 0, (7 * 20) + 10);

        Assert.True(centre < 0.01f);
        Assert.Equal(0.6f, ScreenTransitionGeometry.GetBlockStart(order, 0, 0), 4);
        Assert.Equal(0.6f, ScreenTransitionGeometry.GetBlockStart(order, 0, 299), 4);
    }

    [Fact]
    public void EdgesFirst_StartsAtTheCorners_AndEndsAtTheCentre()
    {
        Assert.Equal(0f, ScreenTransitionGeometry.GetBlockStart(Fall, 0, 0), 4);
        Assert.True(ScreenTransitionGeometry.GetBlockStart(Fall, 0, (7 * 20) + 10) > 0.55f);
    }

    [Fact]
    public void AlternatingColumns_GoFromTheSidesToTheCentre_OneUpwardsAndTheNextDownwards()
    {
        float Start(int column, int row) => ScreenTransitionGeometry.GetBlockStart(Shrink, 0, (row * 20) + column);

        // The delay, then the first column from its bottom and the second one from its top; the last column, an odd one, from its top.
        Assert.Equal(1f, Start(0, 14), 4);
        Assert.Equal(1.56f, Start(0, 0), 4);
        Assert.Equal(1.02f, Start(1, 0), 4);
        Assert.Equal(1.58f, Start(1, 14), 4);
        Assert.Equal(1f, Start(19, 0), 4);
        Assert.Equal(1.18f, Start(9, 0), 4);
        Assert.Equal(1.18f, Start(10, 14), 4);
        Assert.Equal(1.74f, Enumerable.Range(0, 300).Max(block => ScreenTransitionGeometry.GetBlockStart(Shrink, 0, block)), 4);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    public void AlternatingColumns_WorkWithFewBlocks(int columns, int rows)
    {
        var few = Shrink with { Columns = columns, Rows = rows };
        for (var block = 0; block < columns * rows; block++)
        {
            Assert.InRange(ScreenTransitionGeometry.GetBlockStart(few, 0, block), 1f, 1.7401f);
        }
    }

    [Theory]
    [InlineData(BlockOrder.CentreFirst)]
    [InlineData(BlockOrder.EdgesFirst)]
    public void TheStartDelay_ShiftsEveryBlockOfAnyOrder(BlockOrder order)
    {
        var plain = Gather with { Order = order };
        for (var block = 0; block < 300; block++)
        {
            Assert.Equal(ScreenTransitionGeometry.GetBlockStart(plain, 5, block) + 0.2f, ScreenTransitionGeometry.GetBlockStart(plain with { StartDelaySeconds = 0.2f }, 5, block), 0.0001f);
        }
    }

    [Fact]
    public void AShrinkingBlock_KeepsItsCentre_ThenIsGone()
    {
        const int first = 14 * 20;

        Assert.True(ScreenTransitionGeometry.TryGetBlockPiece(Shrink, 0, first, 1f, Width, Height, out _, out var whole));
        Assert.Equal(new Rectangle(0, 224, 16, 16), whole);
        Assert.True(ScreenTransitionGeometry.TryGetBlockPiece(Shrink, 0, first, 1.2f, Width, Height, out var source, out var destination));
        Assert.Equal(new Rectangle(4, 228, 8, 8), destination);
        Assert.Equal(source, destination);
        Assert.False(ScreenTransitionGeometry.TryGetBlockPiece(Shrink, 0, first, 1.41f, Width, Height, out _, out _));
        Assert.DoesNotContain(Enumerable.Range(0, 300), block => ScreenTransitionGeometry.TryGetBlockPiece(Shrink, 0, block, 2.15f, Width, Height, out _, out _));
    }

    [Theory]
    [InlineData(-1f, 240)]
    [InlineData(0f, 240)]
    [InlineData(1f, 121)]
    [InlineData(2f, 1)]
    [InlineData(2.9f, 1)]
    public void TheFrontOfAStretch_ClimbsAtASteadyPace_ThenStaysAtTheTop(float seconds, int bottom)
    {
        Assert.Equal(bottom, ScreenTransitionGeometry.GetStretchFront(Stretch, seconds, Height));
    }

    [Fact]
    public void TheFrontOfAStretch_TakesTheWholeTransition_WhenNoTimeIsGiven_AndAlwaysLeavesARowToRepeat()
    {
        Assert.Equal(121, ScreenTransitionGeometry.GetStretchFront(Stretch with { StretchSeconds = null }, 1.5f, Height));
        Assert.Equal(1, ScreenTransitionGeometry.GetStretchFront(Stretch, 2f, 100));
    }

    [Fact]
    public void AGatheredBlock_ShrinksOnItsWay_ToTheTarget_ThenIsGone()
    {
        var straight = Gather with { StartJitterSeconds = 0f, StartSpreadSeconds = 0f, Motion = new GatherMotion { MinSeconds = 1f, MaxSeconds = 1f } };

        Assert.True(ScreenTransitionGeometry.TryGetBlockPiece(straight, 0, 0, 0.5f, Width, Height, out var source, out var destination));
        Assert.Equal(new Rectangle(4, 4, 8, 8), source);
        Assert.Equal(new Rectangle(80, 60, 8, 8), destination);
        Assert.False(ScreenTransitionGeometry.TryGetBlockPiece(straight, 0, 0, 1f, Width, Height, out _, out _));
    }

    [Fact]
    public void AFallingBlock_RisesFirst_KeepsItsSize_ThenLeavesTheView()
    {
        var one = Fall with { StartSpreadSeconds = 0f, Motion = new FallMotion { Gravity = 2f, MinJumpSpeed = 0.5f, MaxJumpSpeed = 0.5f } };
        const int block = 7 * 20;

        Assert.True(ScreenTransitionGeometry.TryGetBlockPiece(one, 0, block, 0.25f, Width, Height, out var source, out var rising));
        Assert.Equal(source.Size, rising.Size);
        Assert.Equal(source.Y - 15, rising.Y);
        Assert.True(ScreenTransitionGeometry.TryGetBlockPiece(one, 0, block, 0.75f, Width, Height, out _, out var falling));
        Assert.Equal(source.Y + 45, falling.Y);
        Assert.False(ScreenTransitionGeometry.TryGetBlockPiece(one, 0, block, 2f, Width, Height, out _, out _));
    }

    [Fact]
    public void AllBlocksAreGone_WhenTheirTimesHavePassed()
    {
        for (var block = 0; block < 300; block++)
        {
            Assert.False(ScreenTransitionGeometry.TryGetBlockPiece(Gather, 3, block, 1.8f, Width, Height, out _, out _));
        }
    }

    [Fact]
    public void TheLinesShakeMoreAndMore_AndNeverBeyondTheWidestShift()
    {
        var early = Enumerable.Range(0, 240).Max(line => Math.Abs(ScreenTransitionGeometry.GetLineShift(Lines, 1, line, 0.1f, Width)));
        var late = Enumerable.Range(0, 240).Max(line => Math.Abs(ScreenTransitionGeometry.GetLineShift(Lines, 1, line, 0.6f, Width)));

        Assert.All(Enumerable.Range(0, 240), line => Assert.Equal(0, ScreenTransitionGeometry.GetLineShift(Lines, 1, line, 0f, Width)));
        Assert.InRange(early, 1, 3);
        Assert.InRange(late, 14, 16);
    }

    [Fact]
    public void ALineKeepsItsShift_UntilTheNextShake()
    {
        var steady = Lines with { ShakesPerSecond = 5f, MaxShift = 0.5f };
        var signs = Enumerable.Range(0, 240).Select(line => Math.Sign(ScreenTransitionGeometry.GetLineShift(steady, 1, line, 0.42f, Width))).ToArray();
        var sameShake = Enumerable.Range(0, 240).Select(line => Math.Sign(ScreenTransitionGeometry.GetLineShift(steady, 1, line, 0.55f, Width))).ToArray();
        var nextShake = Enumerable.Range(0, 240).Select(line => Math.Sign(ScreenTransitionGeometry.GetLineShift(steady, 1, line, 0.6f, Width))).ToArray();

        Assert.True(signs.Zip(sameShake).Count(pair => pair.First != pair.Second) <= 5);
        Assert.True(signs.Zip(nextShake).Count(pair => pair.First != pair.Second) > 60);
    }

    [Fact]
    public void TheWindow_OpensFromTheCentre_AndKeepsTheProportions()
    {
        var opening = new WindowTransition { Seconds = 0.4f, FromSize = 0f, ToSize = 1f };

        Assert.Equal(0, ScreenTransitionGeometry.GetWindow(opening, 0f, Width, Height).Width);
        Assert.Equal(new Rectangle(80, 60, 160, 120), ScreenTransitionGeometry.GetWindow(opening, 0.2f, Width, Height));
        Assert.Equal(new Rectangle(0, 0, Width, Height), ScreenTransitionGeometry.GetWindow(opening, 9f, Width, Height));
    }

    [Fact]
    public void TheSameSeedGivesTheSamePicture_AndAnotherSeedAnotherOne()
    {
        var first = Enumerable.Range(0, 300).Select(block => ScreenTransitionGeometry.GetBlockStart(Gather, 5, block)).ToArray();

        Assert.Equal(first, Enumerable.Range(0, 300).Select(block => ScreenTransitionGeometry.GetBlockStart(Gather, 5, block)));
        Assert.NotEqual(first, Enumerable.Range(0, 300).Select(block => ScreenTransitionGeometry.GetBlockStart(Gather, 6, block)));
    }

    [Fact]
    public void TheDraws_SpreadOverTheWholeRange()
    {
        var draws = Enumerable.Range(0, 1000).Select(piece => ScreenTransitionGeometry.Draw(0, piece, 0)).ToArray();

        Assert.All(draws, draw => Assert.InRange(draw, 0f, 0.99999994f));
        Assert.InRange(draws.Average(), 0.45f, 0.55f);
        Assert.InRange(draws.Count(draw => draw < 0.1f), 60, 140);
    }

    [Fact]
    public void TheBackdrop_GoesFromOneColourToTheOther_AndIsOpaque()
    {
        var transition = Gather with { BackdropFrom = new Color(0, 100, 200, 0), BackdropTo = new Color(200, 100, 0, 0) };

        Assert.Equal(new Color(0, 100, 200, 255), transition.GetBackdrop(-1f));
        Assert.Equal(new Color(100, 100, 100, 255), transition.GetBackdrop(1f));
        Assert.Equal(new Color(200, 100, 0, 255), transition.GetBackdrop(5f));
        Assert.Equal(new Color(200, 100, 0, 255), (transition with { BackdropSeconds = 0.5f }).GetBackdrop(0.5f));
    }

    [Fact]
    public void TheService_KeepsTheLastState_UntilItIsCleared()
    {
        var service = new ScreenTransitionService();
        Assert.False(service.HasEnded);

        service.Show(Lines, -1f, 4);
        Assert.Equal((Lines, 0f, 4, false), (service.Current, service.ElapsedSeconds, service.Seed, service.HasEnded));

        service.Show(Lines, 0.6f);
        Assert.True(service.HasEnded);

        service.Clear();
        Assert.Null(service.Current);
        Assert.False(service.HasEnded);
        Assert.Throws<ArgumentNullException>(() => service.Show(null, 0f));
    }

    [Fact]
    public void ATransitionWithoutLengthOrPieces_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Lines with { Seconds = 0f });
        Assert.Throws<ArgumentOutOfRangeException>(() => Lines with { Lines = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => Gather with { Columns = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => Gather with { Rows = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => Gather with { StartDelaySeconds = -0.1f });
        Assert.Throws<ArgumentOutOfRangeException>(() => Shrink with { ColumnSpreadSeconds = float.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShrinkMotion { Seconds = 0f });
        Assert.Throws<ArgumentOutOfRangeException>(() => Stretch with { Lines = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => Stretch with { StretchSeconds = -1f });
    }

    [Fact]
    public void ATransitionThatIsTooShortForItsParts_IsRefusedWhenItIsShown()
    {
        var service = new ScreenTransitionService();

        Assert.Throws<ArgumentException>(() => service.Show(Shrink with { Seconds = 2.1f }, 0f));
        Assert.Throws<ArgumentException>(() => service.Show(Gather with { StartDelaySeconds = 1.5f }, 0f));
        Assert.Throws<ArgumentException>(() => service.Show(Gather with { ColumnSpreadSeconds = 0.1f }, 0f));
        Assert.Throws<ArgumentException>(() => service.Show(Stretch with { Seconds = 1f }, 0f));
        Assert.Null(service.Current);

        // Exactly long enough, and a flight that is cut at the end as before.
        service.Show(Shrink with { Seconds = 2.14f }, 0f);
        service.Show(Stretch with { Seconds = 2f }, 0f);
        service.Show(Gather with { Seconds = 1f }, 0f);
    }

    /// <summary>The veil colours the pieces of the kept image, but not the frame around the live view.</summary>
    [Fact]
    public void TheComponent_DrawsUnderTheVeil_AndAboveItForAWindow()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
        var camera = new Camera2dComponent();
        camera.OnScreenResized(320, 240);
        var view = new RenderView(new CasaEngine.Framework.Scene.World.World(), camera, new StubRenderSurface());
        var veil = new Overlay();
        view.RegisterPostUIOverlay(veil);
        var component = new ScreenTransitionComponent(game);

        component.UpdateRegistration(view);
        Assert.Equal(new IPostUIOverlay[] { veil }, view.PostUIOverlays);

        component.Service.Show(Lines, 0f);
        component.UpdateRegistration(view);
        Assert.Equal(new IPostUIOverlay[] { component, veil }, view.PostUIOverlays);

        component.Service.Show(new WindowTransition { Seconds = 1f, FromSize = 0f, ToSize = 1f }, 0f);
        component.UpdateRegistration(view);
        Assert.Equal(new IPostUIOverlay[] { veil, component }, view.PostUIOverlays);

        component.Service.Clear();
        component.UpdateRegistration(view);
        Assert.Equal(new IPostUIOverlay[] { veil }, view.PostUIOverlays);
    }

    private sealed class Overlay : IPostUIOverlay
    {
        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
        {
        }
    }

    private sealed class StubRenderSurface : IRenderSurface
    {
        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => new(0, 0, 1, 1);

        public RenderTarget2D RenderTarget => null;

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }
    }
}
