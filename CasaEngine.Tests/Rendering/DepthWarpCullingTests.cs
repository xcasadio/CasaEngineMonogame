using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The culling of <see cref="World.Draw(in RenderFrame)"/> with the render-only depth warp (ADR-0322): an entity that the warp
/// brings into view is drawn, and the culling without the warp is the frustum, as before. The camera is at the origin and
/// looks down -Z with a 90 degree field of view: at 50 units ahead the frustum holds the heights from -50 to 50. The warp has
/// its pivot at 0 and a strength of 0.01, so an entity 50 units ahead is drawn at half its height.
/// </summary>
public sealed class DepthWarpCullingTests
{
    private const float Near = 1f;
    private const float Far = 100f;

    private static readonly ResolvedEnvironmentSettings Warped = new()
    {
        DepthWarpEnabled = true,
        DepthWarpPivotHeight = 0f,
        DepthWarpStrength = 0.01f,
    };

    private sealed class CountingComponent : SceneComponent
    {
        public CountingComponent()
        {
        }

        private CountingComponent(CountingComponent other) : base(other)
        {
        }

        public int DrawCount { get; private set; }

        public override void Draw(float elapsedTime)
        {
            DrawCount++;
            base.Draw(elapsedTime);
        }

        public override CountingComponent Clone() => new(this);
    }

    private static RenderFrame CreateFrame(in ResolvedEnvironmentSettings environment, float far = Far)
    {
        return new RenderFrame(
            Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, 1f, Near, far),
            Vector3.Zero,
            new Rectangle(0, 0, 64, 64),
            in environment,
            null);
    }

    private static CountingComponent Add(World world, Vector3 position)
    {
        var root = new CountingComponent { LocalPosition = position };
        EditorWorldEditingService.AddEntity(world, new Entity { Name = "entity", RootComponent = root });
        return root;
    }

    private static void Draw(World world, in ResolvedEnvironmentSettings environment, float far = Far)
    {
        RenderFrame frame = CreateFrame(in environment, far);
        world.Draw(in frame);
    }

    // ---- World.Draw ----

    [Fact]
    public void ChoosingTheVisibleEntities_AllocatesNothingAfterTheFirstPass_AndKeepsTheChoice()
    {
        var world = new WorldVideoHarness(null).World;
        var ahead = Add(world, new Vector3(0f, 0f, -50f));
        var above = Add(world, new Vector3(0f, 90f, -50f));
        RenderFrame frame = CreateFrame(default);
        world.Draw(in frame);
        world.Draw(in frame);

        long before = AllocationWindow.Start();
        for (int index = 0; index < 20; index++)
        {
            world.Draw(in frame);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Equal(22, ahead.DrawCount);
        Assert.Equal(0, above.DrawCount);
    }

    [Fact]
    public void AnEntityAboveTheFrustum_IsNotDrawnWithoutTheWarp()
    {
        var world = new WorldVideoHarness(null).World;
        var above = Add(world, new Vector3(0f, 90f, -50f));

        Draw(world, default);

        Assert.Equal(0, above.DrawCount);
    }

    [Fact]
    public void AnEntityAboveTheFrustum_ThatTheWarpBringsIntoView_IsDrawn()
    {
        var world = new WorldVideoHarness(null).World;
        // 50 units ahead, depth 50: the scale is 0.5, the entity is drawn at a height of 45, inside the frustum.
        var above = Add(world, new Vector3(0f, 90f, -50f));

        Draw(world, in Warped);

        Assert.Equal(1, above.DrawCount);
    }

    [Fact]
    public void AnEntityBelowTheFrustum_ThatTheWarpBringsIntoView_IsDrawn()
    {
        var world = new WorldVideoHarness(null).World;
        var pivotAtTen = Warped with { DepthWarpPivotHeight = 10f };
        // Depth 50, scale 0.5: the height -80 is drawn at 10 + (-80 - 10) * 0.5 = -35, inside the frustum.
        var below = Add(world, new Vector3(0f, -80f, -50f));

        Draw(world, in pivotAtTen);
        Assert.Equal(1, below.DrawCount);

        Draw(world, default);
        Assert.Equal(1, below.DrawCount);
    }

    [Fact]
    public void WithTheWarp_AnEntityOutsideTheHorizontalExtentOfTheFrustum_IsStillCulled()
    {
        var world = new WorldVideoHarness(null).World;
        var aside = Add(world, new Vector3(500f, 0f, -50f));
        var behind = Add(world, new Vector3(0f, 0f, 50f));
        var beyond = Add(world, new Vector3(0f, 0f, -500f));
        var inside = Add(world, new Vector3(0f, 0f, -50f));

        Draw(world, in Warped);

        Assert.Equal(0, aside.DrawCount);
        Assert.Equal(0, behind.DrawCount);
        Assert.Equal(0, beyond.DrawCount);
        Assert.Equal(1, inside.DrawCount);
    }

    [Fact]
    public void WithoutTheWarp_TheCullingIsTheFrustum()
    {
        var world = new WorldVideoHarness(null).World;
        var inside = Add(world, new Vector3(0f, 40f, -50f));
        var above = Add(world, new Vector3(0f, 60f, -50f));
        var aside = Add(world, new Vector3(60f, 0f, -50f));
        var behind = Add(world, new Vector3(0f, 0f, 50f));

        // A warp that is configured but disabled is the neutral view, and so is a warp of strength zero.
        Draw(world, Warped with { DepthWarpEnabled = false });
        Draw(world, Warped with { DepthWarpStrength = 0f });
        Draw(world, default);

        Assert.Equal(3, inside.DrawCount);
        Assert.Equal(0, above.DrawCount);
        Assert.Equal(0, aside.DrawCount);
        Assert.Equal(0, behind.DrawCount);
    }

    [Fact]
    public void WithTheWarpAndAnInfiniteFarPlane_AnEntityAboveTheFrustum_IsDrawn()
    {
        var world = new WorldVideoHarness(null).World;
        var above = Add(world, new Vector3(0f, 90f, -50f));

        Draw(world, in Warped, float.PositiveInfinity);

        Assert.Equal(1, above.DrawCount);
    }

    // ---- DepthWarp.GetCullingBounds ----

    [Fact]
    public void CullingBounds_AreTheHorizontalExtentOfTheFrustum_WithAnUnboundedHeight()
    {
        var frustum = new BoundingFrustum(CreateFrame(default).ViewProjection);

        BoundingBox bounds = DepthWarp.GetCullingBounds(frustum, new Vector3[BoundingFrustum.CornerCount]);

        // The far plane is at 100 units: half-width 100.
        Assert.Equal(-100f, bounds.Min.X, 2);
        Assert.Equal(100f, bounds.Max.X, 2);
        Assert.Equal(-100f, bounds.Min.Z, 2);
        Assert.Equal(-Near, bounds.Max.Z, 2);
        Assert.True(bounds.Min.Y < -1e12f);
        Assert.True(bounds.Max.Y > 1e12f);
    }

    [Fact]
    public void CullingBounds_OfAFrustumWithoutFiniteCorners_AreUnboundedOnEveryAxis()
    {
        var frustum = new BoundingFrustum(CreateFrame(default, float.PositiveInfinity).ViewProjection);

        BoundingBox bounds = DepthWarp.GetCullingBounds(frustum, new Vector3[BoundingFrustum.CornerCount]);

        Assert.True(bounds.Min.X < -1e12f && bounds.Min.Z < -1e12f);
        Assert.True(bounds.Max.X > 1e12f && bounds.Max.Z > 1e12f);
    }

    [Theory]
    [InlineData(0.0f, 0.01f)]
    [InlineData(-0.5f, 0.02f)]
    [InlineData(0.4f, 0.005f)]
    [InlineData(-0.4f, 0.04f)]
    public void CullingBounds_HoldEveryPointWhoseWarpedPositionIsInTheFrustum(float pitch, float strength)
    {
        // A pitched camera, a pivot above the ground and a strength that collapses the far part of the frustum.
        var eye = new Vector3(30f, 20f, 10f);
        Vector3 forward = Vector3.Normalize(new Vector3(0.3f, pitch, -1f));
        Matrix view = Matrix.CreateLookAt(eye, eye + forward, Vector3.Up);
        var frame = new RenderFrame(
            view,
            Matrix.CreatePerspectiveFieldOfView(1.2f, 1.5f, 1f, 200f),
            eye,
            new Rectangle(0, 0, 96, 64),
            new ResolvedEnvironmentSettings { DepthWarpEnabled = true, DepthWarpPivotHeight = 5f, DepthWarpStrength = strength },
            null);
        var frustum = new BoundingFrustum(frame.ViewProjection);
        DepthWarpView warp = DepthWarpView.Create(in frame);
        BoundingBox bounds = DepthWarp.GetCullingBounds(frustum, new Vector3[BoundingFrustum.CornerCount]);

        var random = new Random(12345);
        int inFrustum = 0;
        for (int i = 0; i < 20000; i++)
        {
            var point = eye + new Vector3(
                (random.NextSingle() - 0.5f) * 500f,
                (random.NextSingle() - 0.5f) * 800f,
                (random.NextSingle() - 0.5f) * 500f);

            if (frustum.Contains(DepthWarp.Apply(point, in warp)) != ContainmentType.Disjoint)
            {
                inFrustum++;
                Assert.True(bounds.Contains(point) != ContainmentType.Disjoint, $"{point} is drawn in the frustum but outside the culling bounds");
            }
        }

        Assert.True(inFrustum > 200, $"only {inFrustum} points fall in the frustum once warped: the property is not exercised");
    }
}
