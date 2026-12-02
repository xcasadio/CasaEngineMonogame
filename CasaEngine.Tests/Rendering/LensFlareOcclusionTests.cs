using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0187, the logic of the occlusion of a lens flare without a device: the test square, the visibility a result gives, the
/// depth of the square, the fade, and the use of the two queries of <see cref="LensFlareOcclusionState"/> through the
/// internal query seam (<see cref="IVisibilityQuery"/>).
/// </summary>
public sealed class LensFlareOcclusionTests
{
    /// <summary>A query whose result the test releases; it refuses to be begun while its result is still to come.</summary>
    private sealed class FakeQuery : IVisibilityQuery
    {
        private bool _active;

        public int BeginCount { get; private set; }

        public bool Pending { get; private set; }

        public bool IsComplete { get; set; }

        public int PixelCount { get; set; }

        public bool Disposed { get; private set; }

        public void Begin()
        {
            Assert.False(Pending && !IsComplete, "a pending query was restarted");
            Assert.False(_active);
            _active = true;
            Pending = false;
            IsComplete = false;
            BeginCount++;
        }

        public void End()
        {
            Assert.True(_active);
            _active = false;
            Pending = true;
        }

        public void Complete(int pixelCount)
        {
            PixelCount = pixelCount;
            IsComplete = true;
        }

        public void Dispose() => Disposed = true;
    }

    private sealed class Rig
    {
        private readonly List<FakeQuery> _created = new();

        public LensFlareOcclusionState State { get; } = new();

        public IReadOnlyList<FakeQuery> Created => _created;

        public Func<IVisibilityQuery> Factory => () =>
        {
            var query = new FakeQuery();
            _created.Add(query);
            return query;
        };

        /// <summary>One frame: collect, then issue a query when one is free. Returns true when one was issued.</summary>
        public bool Frame(int area = 100)
        {
            State.CollectResults();

            if (!State.TryBegin(Factory, area))
            {
                return false;
            }

            State.End();
            return true;
        }
    }

    // ---- the test square ----

    [Theory]
    [InlineData(0.25f, 0.2f, 64, 3)]
    [InlineData(0.25f, 0.2f, 1280, 64)]
    [InlineData(0.25f, 1f, 64, 16)]
    [InlineData(0.25f, 0.001f, 64, 1)]
    [InlineData(0f, 0.2f, 64, 1)]
    public void TheSide_IsTheOcclusionSizeTimesTheReferenceSize_AtLeastOnePixel(float size, float occlusionSize, int width, int expected)
    {
        Assert.Equal(expected, LensFlareOcclusion.ComputeSide(size, occlusionSize, width));
    }

    [Fact]
    public void TheSquare_IsCentredOnTheSource()
    {
        Assert.Equal(new Rectangle(28, 28, 8, 8), LensFlareOcclusion.ComputeSquare(new Point(32, 32), 8, 64, 64));
        Assert.Equal(new Rectangle(27, 28, 7, 7), LensFlareOcclusion.ComputeSquare(new Point(30, 31), 7, 64, 64));
    }

    [Theory]
    [InlineData(2, 32, 0, 28, 6, 8)]
    [InlineData(32, 1, 28, 0, 8, 5)]
    [InlineData(62, 62, 58, 58, 6, 6)]
    [InlineData(0, 0, 0, 0, 4, 4)]
    public void TheSquare_IsClippedToTheView(int sourceX, int sourceY, int x, int y, int width, int height)
    {
        Assert.Equal(new Rectangle(x, y, width, height), LensFlareOcclusion.ComputeSquare(new Point(sourceX, sourceY), 8, 64, 64));
    }

    [Theory]
    [InlineData(-4, 32)]
    [InlineData(-10, 32)]
    [InlineData(68, 32)]
    [InlineData(32, -4)]
    [InlineData(32, 70)]
    public void ASquareEntirelyOutsideTheView_IsEmpty(int sourceX, int sourceY)
    {
        Assert.True(LensFlareOcclusion.ComputeSquare(new Point(sourceX, sourceY), 8, 64, 64).IsEmpty);
    }

    // ---- the visibility ----

    [Theory]
    [InlineData(0, 100, 0f)]
    [InlineData(100, 100, 1f)]
    [InlineData(50, 100, 0.5f)]
    [InlineData(250, 100, 1f)]
    [InlineData(-3, 100, 0f)]
    [InlineData(10, 0, 0f)]
    public void TheVisibility_IsThePixelsThatPassedOverTheArea_WithinZeroAndOne(int pixels, int area, float expected)
    {
        Assert.Equal(expected, LensFlareOcclusion.ComputeVisibility(pixels, area));
    }

    // ---- the depth of the square ----

    private static Matrix ViewProjection(float near = 1f, float far = 1000f)
        => Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up) * Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, 1f, near, far);

    [Fact]
    public void TheDepth_IsTheNormalizedDepthOfTheSource()
    {
        Matrix viewProjection = ViewProjection();
        float depth = LensFlareOcclusion.ComputeDepth(new Vector3(0f, 0f, -10f), viewProjection);

        // Perspective depth: (far / (far - near)) * (1 - near / distance).
        Assert.Equal(1000f / 999f * (1f - 1f / 10f), depth, 4);
        Assert.InRange(depth, 0f, 1f);
    }

    [Theory]
    [InlineData(-1000.5f)]
    [InlineData(-5000f)]
    [InlineData(-1e7f)]
    public void ASourceBeyondTheFarPlane_GivesExactlyOne(float z)
    {
        Assert.Equal(1f, LensFlareOcclusion.ComputeDepth(new Vector3(0f, 0f, z), ViewProjection()));
    }

    [Fact]
    public void ASourceBeforeTheNearPlane_IsClampedToZero()
    {
        Assert.Equal(0f, LensFlareOcclusion.ComputeDepth(new Vector3(0f, 0f, -0.5f), ViewProjection()));
    }

    // ---- the fade ----

    [Fact]
    public void ARateOfZero_FollowsTheTargetAtOnce()
    {
        Assert.Equal(0.25f, LensFlareOcclusion.Advance(1f, 0.25f, 0f, 1f / 60f));
        Assert.Equal(0.25f, LensFlareOcclusion.Advance(1f, 0.25f, 0f, 0f));
    }

    [Fact]
    public void TheFade_CoversTheShareOneMinusExpOfRateTimesTime()
    {
        float dt = 1f / 60f;
        float expected = 1f + (0f - 1f) * (1f - MathF.Exp(-6.3f * dt));

        Assert.Equal(expected, LensFlareOcclusion.Advance(1f, 0f, 6.3f, dt));
        Assert.InRange(expected, 0.89f, 0.91f);
    }

    [Fact]
    public void TheFade_DoesNotDependOnTheCadence()
    {
        // One step of a second, or sixty of a sixtieth: the same value.
        float oneStep = LensFlareOcclusion.Advance(1f, 0f, 6.3f, 1f);
        float current = 1f;
        for (int i = 0; i < 60; i++)
        {
            current = LensFlareOcclusion.Advance(current, 0f, 6.3f, 1f / 60f);
        }

        Assert.Equal(oneStep, current, 4);
    }

    [Fact]
    public void WithoutTime_TheFadeStaysWhereItIs()
    {
        Assert.Equal(1f, LensFlareOcclusion.Advance(1f, 0f, 6.3f, 0f));
    }

    // ---- the state: first result, fade ----

    [Fact]
    public void BeforeTheFirstResult_NothingIsMeasured_AndTheFadeDoesNothing()
    {
        var rig = new Rig();

        Assert.False(rig.State.HasResult);
        rig.State.Advance(1f, 6.3f);
        Assert.False(rig.State.HasResult);

        Assert.True(rig.Frame());
        Assert.False(rig.State.HasResult);
    }

    [Fact]
    public void TheFirstResult_IsTakenWithoutFade_ThenTheVisibilityApproachesTheMeasure()
    {
        var rig = new Rig();
        rig.Frame(area: 100);
        rig.Created[0].Complete(40);

        rig.State.CollectResults();

        Assert.True(rig.State.HasResult);
        Assert.Equal(0.4f, rig.State.Measured);
        Assert.Equal(0.4f, rig.State.Visibility);

        // A later measure of 1 is approached, not taken at once.
        rig.Frame(area: 100);
        rig.Created[1].Complete(100);
        rig.State.CollectResults();

        Assert.Equal(1f, rig.State.Measured);
        Assert.Equal(0.4f, rig.State.Visibility);

        rig.State.Advance(1f / 60f, 6.3f);
        float expected = 0.4f + 0.6f * (1f - MathF.Exp(-6.3f / 60f));
        Assert.Equal(expected, rig.State.Visibility, 5);

        rig.State.Advance(0f, 0f);
        Assert.Equal(1f, rig.State.Visibility);
    }

    [Fact]
    public void TheMeasureUsesTheAreaOfTheSquareOfTheQuery()
    {
        var rig = new Rig();
        rig.Frame(area: 20);
        rig.Created[0].Complete(5);

        rig.State.CollectResults();

        Assert.Equal(0.25f, rig.State.Measured);
    }

    // ---- the state: reuse of the queries ----

    [Fact]
    public void TheQueriesAreUsedInTurn()
    {
        var rig = new Rig();

        Assert.True(rig.Frame());
        Assert.True(rig.Frame());

        Assert.Equal(2, rig.Created.Count);
        Assert.Equal(1, rig.Created[0].BeginCount);
        Assert.Equal(1, rig.Created[1].BeginCount);
        Assert.Equal(2, rig.State.PendingCount);
    }

    [Fact]
    public void AResultThatArrivesThreeFramesLate_IsTakenWithoutWaiting_AndNoPendingQueryIsRestarted()
    {
        var rig = new Rig();
        var issued = new List<bool>();

        // Frames 1 and 2 issue the two queries; the GPU gives nothing for frames 3 and 4 (the fake asserts that no pending
        // query is begun, and a frame with both pending issues nothing).
        for (int frame = 1; frame <= 4; frame++)
        {
            issued.Add(rig.Frame());
        }

        Assert.Equal(new[] { true, true, false, false }, issued);
        Assert.False(rig.State.HasResult);

        // The result of the first query arrives, three frames after its frame: it is read, and the query is used again.
        rig.Created[0].Complete(75);
        issued.Add(rig.Frame());

        Assert.True(issued[4]);
        Assert.True(rig.State.HasResult);
        Assert.Equal(0.75f, rig.State.Visibility);
        Assert.Equal(2, rig.Created[0].BeginCount);
        Assert.Equal(1, rig.Created[1].BeginCount);
        Assert.Equal(2, rig.Created.Count);
    }

    [Fact]
    public void WhileBothQueriesArePending_TheLastVisibilityIsKept()
    {
        var rig = new Rig();
        rig.Frame(area: 100);
        rig.Created[0].Complete(30);
        rig.Frame(area: 100);
        rig.Frame(area: 100);
        Assert.Equal(0.3f, rig.State.Visibility);

        // The first query was begun again by the third frame, the second is pending since the second: both pending.
        Assert.Equal(2, rig.State.PendingCount);
        Assert.False(rig.Frame());
        Assert.False(rig.Frame());
        Assert.Equal(0.3f, rig.State.Visibility);
        Assert.Equal(0.3f, rig.State.Measured);
    }

    [Fact]
    public void AnOlderResultThatArrivesAfterANewerOne_IsDropped()
    {
        var rig = new Rig();
        rig.Frame(area: 100);
        rig.Frame(area: 100);

        // The newer query completes first, then the older one.
        rig.Created[1].Complete(10);
        rig.State.CollectResults();
        Assert.Equal(0.1f, rig.State.Measured);

        rig.Created[0].Complete(90);
        rig.State.CollectResults();
        Assert.Equal(0.1f, rig.State.Measured);
        Assert.Equal(0, rig.State.PendingCount);
    }

    [Fact]
    public void WhenBothResultsAreComplete_TheNewerOneWins()
    {
        var rig = new Rig();
        rig.Frame(area: 100);
        rig.Frame(area: 100);
        rig.Created[0].Complete(90);
        rig.Created[1].Complete(20);

        rig.State.CollectResults();

        Assert.Equal(0.2f, rig.State.Measured);

        // The first result read (the older query) is taken without fade; the newer one is then approached.
        Assert.Equal(0.9f, rig.State.Visibility);
    }

    [Fact]
    public void Dispose_DisposesTheQueriesCreated()
    {
        var rig = new Rig();
        rig.Frame();
        rig.Frame();

        rig.State.Dispose();

        Assert.All(rig.Created, query => Assert.True(query.Disposed));
    }
}

/// <summary>
/// ADR-0187: <see cref="DefaultViewPipeline.FlushRenderers"/> calls the hook of an <see cref="ISceneDepthQueryRenderer"/>, in
/// place of the flush it skips, in the scene phase of the linear pipeline, once per view; the legacy order is unchanged.
/// </summary>
public sealed class SceneDepthQueryHookTests
{
    private sealed class QueryingRenderer : IPostTonemapRenderer, ISceneDepthQueryRenderer
    {
        private readonly List<string> _events;
        private readonly string _name;

        public QueryingRenderer(List<string> events, string name)
        {
            _events = events;
            _name = name;
        }

        public List<RenderView> QueriedViews { get; } = new();

        public void Flush(in RenderFrame frame, RenderStats stats = null) => _events.Add(_name + ".flush");

        public void FlushPostTonemap(in RenderFrame frame, RenderStats stats = null) => _events.Add(_name + ".flushPostTonemap");

        public void QuerySceneDepth(RenderView view, in RenderFrame frame)
        {
            QueriedViews.Add(view);
            _events.Add(_name + ".query");
        }
    }

    private sealed class PlainRenderer : IViewFlushableRenderer
    {
        private readonly List<string> _events;

        public PlainRenderer(List<string> events) => _events = events;

        public void Flush(in RenderFrame frame, RenderStats stats = null) => _events.Add("plain.flush");
    }

    private sealed class PostTonemapOnlyRenderer : IPostTonemapRenderer
    {
        private readonly List<string> _events;

        public PostTonemapOnlyRenderer(List<string> events) => _events = events;

        public void Flush(in RenderFrame frame, RenderStats stats = null) => _events.Add("screen.flush");

        public void FlushPostTonemap(in RenderFrame frame, RenderStats stats = null) => _events.Add("screen.flushPostTonemap");
    }

    private static RenderFrame EmptyFrame() => new(Matrix.Identity, Matrix.Identity, Vector3.Zero, new Rectangle(0, 0, 64, 64));

    [Fact]
    public void TheLensFlareRenderer_IsASceneDepthQueryRenderer_AndAPostTonemapRenderer()
    {
        Assert.True(typeof(ISceneDepthQueryRenderer).IsAssignableFrom(typeof(CasaEngine.Framework.Application.Components.LensFlareRendererComponent)));
        Assert.True(typeof(IPostTonemapRenderer).IsAssignableFrom(typeof(CasaEngine.Framework.Application.Components.LensFlareRendererComponent)));
        Assert.False(typeof(ISceneDepthQueryRenderer).IsAssignableFrom(typeof(CasaEngine.Framework.Application.Components.Renderer2DComponent)));
    }

    [Fact]
    public void InTheLinearScenePhase_TheHookIsCalledInPlaceOfTheFlush_AtTheSlotOfTheRenderer_OncePerView()
    {
        var events = new List<string>();
        var flare = new QueryingRenderer(events, "flare");
        var renderers = new IViewFlushableRenderer[] { new PlainRenderer(events), flare, new PostTonemapOnlyRenderer(events) };
        var first = new RenderView(new CasaEngine.Framework.Scene.World.World(), null, null);
        var second = new RenderView(new CasaEngine.Framework.Scene.World.World(), null, null);
        var frame = EmptyFrame();

        DefaultViewPipeline.FlushRenderers(null, first, in frame, renderers, skipPostTonemapRenderers: true);
        DefaultViewPipeline.FlushRenderers(null, second, in frame, renderers, skipPostTonemapRenderers: true);

        // The plain renderer is flushed, the post-tone-curve ones are not; the hook comes at the slot of the flare.
        Assert.Equal(new[] { "plain.flush", "flare.query", "plain.flush", "flare.query" }, events);
        Assert.Equal(new[] { first, second }, flare.QueriedViews);
    }

    [Fact]
    public void InTheLegacyOrder_TheRenderersAreFlushed_AndTheHookIsNotCalled()
    {
        var events = new List<string>();
        var flare = new QueryingRenderer(events, "flare");
        var renderers = new IViewFlushableRenderer[] { new PlainRenderer(events), flare, new PostTonemapOnlyRenderer(events) };
        var view = new RenderView(new CasaEngine.Framework.Scene.World.World(), null, null);
        var frame = EmptyFrame();

        DefaultViewPipeline.FlushRenderers(null, view, in frame, renderers);

        Assert.Equal(new[] { "plain.flush", "flare.flush", "screen.flush" }, events);
        Assert.Empty(flare.QueriedViews);
    }
}
