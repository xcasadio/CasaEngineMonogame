using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0317: the draw paths that read a transform without going through the world matrices of a scene component follow the
/// drawn state too, the cameras recompute their view inside and outside the render scope, and an entity that places itself
/// from the logic position is refused.
/// </summary>
public sealed class RenderInterpolationDrawPathTests
{
    private const double Step = 0.25d;

    private static void Drawn(RenderInterpolationClock clock, Action read)
    {
        clock.OpenRenderScope();
        try
        {
            read();
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    private static RenderInterpolationClock MoveBetweenTwoSteps(SceneComponent root, Vector3 from, Vector3 to)
    {
        var clock = new RenderInterpolationClock(Step);
        root.LocalPosition = from;
        root.AttachRenderInterpolation(clock);
        clock.Commit();
        clock.Advance(Step);
        root.LocalPosition = to;
        clock.Commit();
        clock.Advance(Step / 2d);
        return clock;
    }

    [Fact]
    public void ACamera_ViewsFromItsDrawnTransformInsideTheScope_AndFromItsLogicTransformOutside()
    {
        var camera = new PerspectiveCameraComponent();
        _ = new Entity { RootComponent = camera };
        var clock = MoveBetweenTwoSteps(camera, new Vector3(0f, 0f, 10f), new Vector3(8f, 0f, 10f));

        var logicView = camera.ViewMatrix;
        Assert.Equal(-8f, logicView.Translation.X, 4);

        Drawn(clock, () => Assert.Equal(-4f, camera.ViewMatrix.Translation.X, 4));

        Assert.Equal(-8f, camera.ViewMatrix.Translation.X, 4);
    }

    [Fact]
    public void A2dCamera_ViewsFromItsDrawnTransformInsideTheScope_AndFromItsLogicTransformOutside()
    {
        var camera = new Camera2dComponent();
        _ = new Entity { RootComponent = camera };
        var clock = MoveBetweenTwoSteps(camera, new Vector3(0f, 0f, 0f), new Vector3(8f, 0f, 0f));

        var logicView = camera.ViewMatrix;
        Matrix drawnView = default;
        Drawn(clock, () => drawnView = camera.ViewMatrix);
        var afterView = camera.ViewMatrix;

        Assert.Equal(logicView, afterView);
        Assert.NotEqual(logicView, drawnView);
        Assert.Equal(4f, (drawnView.Translation - logicView.Translation).Length(), 3);
    }

    [Fact]
    public void AScreenTexelGrid_UnderAnAttachedRoot_IsTheGridOfTheDrawnWorldMatrix()
    {
        var root = new TransformComponent();
        var sprite = new TransformComponent { LocalPosition = new Vector3(0.25f, 0f, 0f) };
        root.AddChildComponent(sprite);
        _ = new Entity { RootComponent = root };
        var clock = MoveBetweenTwoSteps(root, new Vector3(0f, 0f, 0f), new Vector3(16f, 8f, 0f));

        var quad = Matrix.CreateScale(16f, 16f, 1f);
        var view = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
        var projection = Matrix.CreateOrthographic(320f, 240f, 0.1f, 100f);

        Vector2 drawnOrigin = default;
        Vector2 expectedOrigin = default;
        Drawn(clock, () =>
        {
            Assert.True(ScreenTexelGrid.TryCompute(sprite, in quad, null, in view, in projection, 320, 240, 16, 16, out drawnOrigin, out _));
            var world = quad * sprite.WorldMatrixWithScale;
            var viewProjection = view * projection;
            Assert.True(ScreenTexelGrid.TryCompute(in world, in viewProjection, 320, 240, 16, 16, out expectedOrigin, out _));
        });

        Assert.Equal(expectedOrigin.X, drawnOrigin.X, 3);
        Assert.Equal(expectedOrigin.Y, drawnOrigin.Y, 3);

        Assert.True(ScreenTexelGrid.TryCompute(sprite, in quad, null, in view, in projection, 320, 240, 16, 16, out var logicOrigin, out _));
        Assert.Equal(8f, logicOrigin.X - drawnOrigin.X, 3);
    }

    private static World CreateWorld(IPhysicsWorld physicsWorld)
    {
        var world = new World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
        SetProperty(world, nameof(World.Game), game);
        SetProperty(world, nameof(World.PhysicsWorld), physicsWorld);
        return world;
    }

    private static void SetProperty(object target, string name, object value)
    {
        var property = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        property.SetValue(target, value);
    }

    private static (TransformComponent Root, RenderProjectionComponent Projection) CreateEntityWithProjection(IPhysicsWorld physicsWorld, bool snapToPixel)
    {
        var entity = new Entity { Name = "Mover" };
        if (physicsWorld != null)
        {
            SetProperty(entity, nameof(Entity.World), CreateWorld(physicsWorld));
        }

        var root = new TransformComponent();
        entity.RootComponent = root;
        var projection = new RenderProjectionComponent { SnapToPixel = snapToPixel };
        root.AddChildComponent(projection);
        return (root, projection);
    }

    public static TheoryData<SimulationSpacePolicy, bool> MovingAwayProjections => new()
    {
        { new TopDownElevationSimulationSpacePolicy(), false },
        { new TopDownElevationSimulationSpacePolicy(), true },
        { new Identity3dSimulationSpacePolicy(), true },
    };

    [Theory]
    [MemberData(nameof(MovingAwayProjections))]
    public void AnEntityWhoseRenderProjectionDerivesOrSnaps_IsRefused_NamingTheEntity(SimulationSpacePolicy policy, bool snapToPixel)
    {
        using var physicsWorld = new PhysicsWorld(true, policy);
        var (root, _) = CreateEntityWithProjection(physicsWorld, snapToPixel);
        var clock = new RenderInterpolationClock(Step);

        var error = Assert.Throws<InvalidOperationException>(() => root.AttachRenderInterpolation(clock));
        Assert.Contains("'Mover'", error.Message);
        Assert.Null(root.RenderInterpolationClock);
        Assert.Equal(0, clock.AttachedCount);
    }

    [Fact]
    public void ARenderProjectionOnAChildEntity_IsRefusedToo()
    {
        using var physicsWorld = new PhysicsWorld(true, new TopDownElevationSimulationSpacePolicy());
        var parent = new Entity { Name = "Parent" };
        SetProperty(parent, nameof(Entity.World), CreateWorld(physicsWorld));
        var root = new TransformComponent();
        parent.RootComponent = root;
        var child = new Entity { Name = "Child" };
        var childRoot = new TransformComponent();
        child.RootComponent = childRoot;
        childRoot.AddChildComponent(new RenderProjectionComponent());
        parent.AddChild(child);
        var clock = new RenderInterpolationClock(Step);

        var error = Assert.Throws<InvalidOperationException>(() => root.AttachRenderInterpolation(clock));
        Assert.Contains("'Parent'", error.Message);
        Assert.Equal(0, clock.AttachedCount);
    }

    [Fact]
    public void ReplacingTheTransform_DoesNotRunTheRefusalAgain()
    {
        // Attached without a projection, then given one under a policy that refuses it: the attachment, already validated,
        // survives a new transform instead of throwing half way and leaving the root detached.
        using var physicsWorld = new PhysicsWorld(true, new TopDownElevationSimulationSpacePolicy());
        var entity = new Entity { Name = "Mover" };
        SetProperty(entity, nameof(Entity.World), CreateWorld(physicsWorld));
        var root = new CasaEngine.Tests.Scene.RenderInterpolationWorldTests.ReplaceableTransformComponent();
        entity.RootComponent = root;
        var clock = new RenderInterpolationClock(Step);
        root.AttachRenderInterpolation(clock);
        root.AddChildComponent(new RenderProjectionComponent());

        CasaEngine.Tests.Scene.RenderInterpolationWorldTests.AssertReplacingKeepsTheAttachment(clock, root);
    }

    [Fact]
    public void AnEntityWithARenderProjectionOutsideAWorld_IsRefused()
    {
        var (root, _) = CreateEntityWithProjection(null, false);
        var clock = new RenderInterpolationClock(Step);

        Assert.Throws<InvalidOperationException>(() => root.AttachRenderInterpolation(clock));
        Assert.Equal(0, clock.AttachedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnderAnIdentityPolicy_TheRenderProjectionFollowsTheDrawnRoot(bool zUp)
    {
        using var physicsWorld = new PhysicsWorld(true, zUp ? new Identity3dZUpSimulationSpacePolicy() : new Identity3dSimulationSpacePolicy());
        var (root, projection) = CreateEntityWithProjection(physicsWorld, zUp);
        var clock = MoveBetweenTwoSteps(root, new Vector3(0f, 0f, 0f), new Vector3(10f, 36f, 16f));
        root.Update(0f);

        Drawn(clock, () => Assert.Equal(new Vector3(5f, 18f, 8f), projection.WorldMatrixNoScale.Translation));
        Assert.Equal(new Vector3(10f, 36f, 16f), projection.WorldMatrixNoScale.Translation);
    }
}
