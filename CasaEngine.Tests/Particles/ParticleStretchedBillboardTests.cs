using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockBaselineTests;

namespace CasaEngine.Tests.Particles;

/// <summary>The quad stretched along the motion of its particle (ADR-0409).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParticleStretchedBillboardTests
{
    private static readonly Vector3 Eye = new(0f, 0f, 10f);

    private static ParticleEffectAsset Asset(ParticleSimulationSpace space = ParticleSimulationSpace.World, int capacity = 8)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Streaks", Duration = 100f, MaxParticles = capacity };
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(0.1f, 0.2f));
        emitter.SimulationSpace = space;
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.StretchedBillboard;
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static ParticleRuntimeInstance Born(ParticleEffectAsset asset, Matrix? world = null)
    {
        Assert.Empty(asset.Validate());
        var instance = new ParticleRuntimeInstance(asset) { WorldMatrix = world ?? Matrix.Identity };
        Assert.Equal(1, instance.Emit(1));
        return instance;
    }

    /// <summary>The quad a particle is drawn with: the middle of its front and back edges and its width vector.</summary>
    private readonly record struct Drawn(ParticleRenderPacket Packet, VertexPositionColorTexture[] Corners)
    {
        public Vector3 Front => (Corners[0].Position + Corners[1].Position) * 0.5f;
        public Vector3 Back => (Corners[2].Position + Corners[3].Position) * 0.5f;
        public Vector3 Center => (Front + Back) * 0.5f;
        public Vector3 Axis => Vector3.Normalize(Front - Back);
        public Vector3 Side => Corners[1].Position - Corners[0].Position;
        public float Length => Vector3.Distance(Front, Back);
    }

    private static Drawn Draw(ParticleRuntimeInstance instance, ParticleView? view = null, Color? tint = null)
    {
        var packets = new List<ParticleRenderPacket>();
        var quads = new ParticleExplicitQuadBuffer();
        quads.Add(3, out _);
        Assert.Equal(1, ParticleRenderPacketExtractor.Extract(instance, view ?? ParticleView.At(Eye), tint ?? Color.White, Vector3.One, packets, quads));
        Assert.Equal((3, 1), (packets[0].ExplicitQuadIndex, packets[0].QuadCount));
        Assert.Equal(4, quads.Count);
        return new Drawn(packets[0], quads.Get(3).ToArray());
    }

    private static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, got {actual}");

    private static ParticleView Camera(Vector3 eye, Vector3 target, bool orthographic)
    {
        Matrix projection = orthographic ? Matrix.CreateOrthographic(8f, 8f, 0.1f, 100f) : Matrix.CreatePerspectiveFieldOfView(1f, 1f, 0.1f, 100f);
        return new ParticleView(new RenderFrame(Matrix.CreateLookAt(eye, target, Vector3.Up), projection, eye, default));
    }

    [Theory]
    [InlineData(ParticleSimulationSpace.Local)]
    [InlineData(ParticleSimulationSpace.World)]
    public void TheLength_AddsTheMotionOfTheSpeedScale_AlongTheVelocity(ParticleSimulationSpace space)
    {
        ParticleEffectAsset asset = Asset(space);
        asset.Emitters[0].FindModule<DrawModule>().SpeedScale = 0.05f;
        asset.Emitters[0].GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(6f, 8f, 0f));
        ParticleRuntimeInstance instance = Born(asset, Matrix.CreateRotationZ(MathHelper.PiOver2));

        Drawn drawn = Draw(instance);

        Assert.Equal(0.1f, drawn.Side.Length(), 1e-5f);
        Assert.Equal(0.7f, drawn.Length, 1e-5f);
        Near(new Vector3(-0.8f, 0.6f, 0f), drawn.Axis);
        Near(Vector3.Zero, drawn.Center);
        Assert.Equal(drawn.Packet.Position, instance.Emitters[0].GetParticle(0).Position);
    }

    [Fact]
    public void AStoppedParticle_KeepsItsDirection_WithTheLengthOfItsSize()
    {
        ParticleEffectAsset asset = Asset();
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.FindModule<DrawModule>().LengthScale = 1.5f;
        emitter.FindModule<DrawModule>().SpeedScale = 0.1f;
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(-4f, 0f, 0f));
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = new FloatCurve();
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve.AddKey(0f, 1f);
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve.AddKey(0.5f, 0f);
        ParticleRuntimeInstance instance = Born(asset);
        Assert.Equal(0.3f + 0.4f, Draw(instance).Length, 1e-5f);
        for (int step = 0; step < 45; step++)
        {
            instance.Step(30);
        }

        Drawn drawn = Draw(instance);
        Near(-Vector3.UnitX, drawn.Axis);
        Assert.Equal(0.3f, drawn.Length, 1e-5f);
    }

    [Fact]
    public void AStillParticle_IsALineFromTheShapeOfItsEmitter()
    {
        ParticleEffectAsset asset = Asset();
        asset.Emitters[0].GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        asset.Emitters[0].GetOrAddModule<ShapeModule>().EmitFromShell = true;
        asset.Emitters[0].FindModule<DrawModule>().LengthScale = 5f;
        ParticleRuntimeInstance instance = Born(asset);

        Drawn drawn = Draw(instance);

        Near(Vector3.Normalize(instance.Emitters[0].GetParticle(0).Position), drawn.Axis);
        Assert.Equal(1f, drawn.Length, 1e-5f);
    }

    [Theory]
    [InlineData(ParticleSimulationSpace.Local)]
    [InlineData(ParticleSimulationSpace.World)]
    public void TheForces_CountFromTheBirth(ParticleSimulationSpace space)
    {
        ParticleEffectAsset asset = Asset(space);
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().EmitFromShell = true;
        emitter.FindModule<DrawModule>().SpeedScale = 0.5f;
        var center = new Vector3(3f, -1f, 2f);
        Matrix world = Matrix.CreateRotationX(0.7f) * Matrix.CreateTranslation(center);
        emitter.Modules.Add(new RadialModule { Strength = FloatRange.Constant(-2f) });
        Drawn converging = Draw(Born(asset, world));
        Near(Vector3.Normalize(center - converging.Center), converging.Axis, 1e-3f);
        Assert.Equal(0.2f + 1f, converging.Length, 1e-4f);

        emitter.Modules[emitter.Modules.FindIndex(module => module is ForceModule)] = new OrbitModule { Strength = FloatRange.Constant(90f) };
        Drawn ring = Draw(Born(asset, world));
        Vector3 axis = Vector3.TransformNormal(Vector3.Up, world);
        Vector3 radius = ring.Center - center;
        radius -= axis * Vector3.Dot(radius, axis);
        Near(Vector3.Normalize(Vector3.Cross(axis, radius)), ring.Axis, 1e-3f);
        Assert.Equal(0.2f + 0.5f * MathHelper.PiOver2 * radius.Length(), ring.Length, 1e-3f);
    }

    [Fact]
    public void ALocalEmitterThatMoves_DoesNotStretchItsParticles_ButItsScaleDoes()
    {
        ParticleEffectAsset asset = Asset(ParticleSimulationSpace.Local);
        asset.Emitters[0].FindModule<DrawModule>().SpeedScale = 0.1f;
        asset.Emitters[0].GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(0f, 2f, 0f));
        ParticleRuntimeInstance instance = Born(asset);
        instance.WorldMatrix = Matrix.CreateTranslation(50f, 0f, 0f);
        instance.Step(30);
        Drawn moved = Draw(instance);
        Assert.Equal(0.4f, moved.Length, 1e-5f);
        Near(Vector3.UnitY, moved.Axis);

        instance.WorldMatrix = Matrix.CreateScale(3f);
        Assert.Equal(0.2f + 0.6f, Draw(instance).Length, 1e-5f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheQuad_TurnsAroundItsAxisToFaceTheCamera(bool orthographic)
    {
        ParticleEffectAsset asset = Asset();
        asset.Emitters[0].FindModule<DrawModule>().SpeedScale = 1f;
        asset.Emitters[0].GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(1f, 2f, -3f));
        ParticleRuntimeInstance instance = Born(asset, Matrix.CreateTranslation(4f, 1f, 0f));
        foreach (Vector3 eye in new[] { new Vector3(0f, 0f, 10f), new Vector3(6f, 8f, -2f) })
        {
            ParticleView view = Camera(eye, Vector3.Zero, orthographic);
            Drawn drawn = Draw(instance, view);
            Vector3 sight = Vector3.Normalize(orthographic ? eye : eye - drawn.Center);
            Vector3 normal = Vector3.Normalize(Vector3.Cross(drawn.Side, drawn.Axis));
            Near(Vector3.Normalize(new Vector3(1f, 2f, -3f)), drawn.Axis);
            Assert.Equal(0f, Vector3.Dot(drawn.Side, drawn.Axis), 1e-5f);
            Assert.Equal(0f, Vector3.Dot(drawn.Side, sight), 1e-5f);
            // The image is not seen from its back.
            Assert.True(Vector3.Dot(normal, sight) > 0f);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeenEndOn_TheParticleIsAPlainBillboard(bool orthographic)
    {
        ParticleEffectAsset asset = Asset();
        asset.Emitters[0].FindModule<DrawModule>().SpeedScale = 1f;
        asset.Emitters[0].GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(0f, 0f, 5f));
        ParticleView view = Camera(Eye, Vector3.Zero, orthographic);

        Drawn drawn = Draw(Born(asset), view);

        Near(Vector3.UnitY, drawn.Axis);
        Near(new Vector3(0.1f, 0f, 0f), drawn.Side);
        Assert.Equal(0.2f, drawn.Length, 1e-5f);
        // A particle at the eye has no line of sight: it uses the one of the view.
        ParticleView inside = Camera(Vector3.Zero, new Vector3(0f, 0f, -1f), orthographic);
        Assert.All(Draw(Born(asset), inside).Corners, corner => Assert.True(float.IsFinite(corner.Position.LengthSquared())));
    }

    [Fact]
    public void ThePivot_TheFlipbookAndTheMirroring_AreThoseOfABillboard_AndTheRotationIsNotRead()
    {
        ParticleEffectAsset asset = Asset();
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(0f, 1f, 0f));
        emitter.FindModule<ParticleModule>().Rotation = FloatRange.Constant(37f);
        emitter.FindModule<DrawModule>().SpeedScale = 0.8f;
        emitter.FindModule<DrawModule>().BillboardPivot = new Vector2(0f, 0.5f);
        emitter.GetOrAddModule<FlipbookModule>().Columns = 2;
        emitter.GetOrAddModule<FlipbookModule>().FrameCount = 2;
        emitter.GetOrAddModule<FlipbookModule>().FrameOverLifetime = FloatCurve.Constant(1f);
        Drawn drawn = Draw(Born(asset));
        // The front of the quad is on the particle.
        Near(Vector3.Zero, drawn.Front);
        Near(new Vector3(0f, -1f, 0f), drawn.Back);
        Assert.Equal(new[] { new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f) }, drawn.Corners.Select(corner => corner.TextureCoordinate));

        emitter.GetOrAddModule<FlipModule>().XProbability = 1f;
        emitter.GetOrAddModule<FlipModule>().YProbability = 1f;
        drawn = Draw(Born(asset));
        // The anchored point of the image follows the mirroring: it is now at the back edge.
        Near(Vector3.Zero, drawn.Back);
        Assert.Equal(new Vector2(1f, 1f), drawn.Corners[0].TextureCoordinate);
    }

    [Fact]
    public void TheTwoColours_MultiplyThatOfTheParticle_AndTheIntensityStaysOnThePacket()
    {
        ParticleEffectAsset asset = Asset();
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.FindModule<ParticleModule>().StartColor = new ColorGradient();
        emitter.FindModule<ParticleModule>().StartColor.AddColorKey(0f, new Color(200, 100, 50, 255), 2f);
        emitter.FindModule<DrawModule>().StretchFrontColor = new Color(255, 255, 255, 128);
        emitter.FindModule<DrawModule>().StretchBackColor = new Color(0, 51, 255, 255);

        Drawn drawn = Draw(Born(asset), tint: new Color(255, 255, 255, 128));

        Assert.Equal(new Color(200, 100, 50, 64), drawn.Corners[0].Color);
        Assert.Equal(drawn.Corners[0].Color, drawn.Corners[1].Color);
        Assert.Equal(new Color(0, 20, 50, 128), drawn.Corners[2].Color);
        Assert.Equal(drawn.Corners[2].Color, drawn.Corners[3].Color);
        Assert.Equal(new Vector3(2f), drawn.Packet.ColorScale);
    }

    [Fact]
    public void AtTheStepOfABounce_TheQuadFollowsTheOutgoingVelocity()
    {
        ParticleEffectAsset asset = Asset();
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(3f, -3f, 0f));
        emitter.Modules.Add(new GroundModule { Restitution = 1f });
        ParticleRuntimeInstance instance = Born(asset, Matrix.CreateTranslation(0f, 0.05f, 0f));
        Near(Vector3.Normalize(new Vector3(1f, -1f, 0f)), Draw(instance).Axis);
        instance.Step(30);
        Near(Vector3.Normalize(new Vector3(1f, 1f, 0f)), Draw(instance).Axis);
    }

    [Fact]
    public void ASnapshot_DrawsTheQuadOfItsStep_PlacedByTheDrawnRoot()
    {
        ParticleEffectAsset asset = Asset(ParticleSimulationSpace.Local);
        asset.Emitters[0].FindModule<DrawModule>().SpeedScale = 0.1f;
        asset.Emitters[0].GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(0f, 2f, 0f));
        asset.Emitters[0].GetOrAddModule<DragModule>().Drag = 5f;
        ParticleRuntimeInstance instance = Born(asset);
        Drawn before = Draw(instance);
        var snapshot = new ParticleRenderSnapshot(instance);
        snapshot.Capture(instance);
        instance.Step(30);
        Assert.NotEqual(before.Length, Draw(instance).Length);

        var packets = new List<ParticleRenderPacket>();
        var quads = new ParticleExplicitQuadBuffer();
        ParticleRenderPacketExtractor.Extract(instance, snapshot, Matrix.CreateTranslation(1f, 0f, 0f), ParticleView.At(Eye + Vector3.UnitX), Color.White, Vector3.One, packets, quads);

        VertexPositionColorTexture[] corners = quads.Get(0).ToArray();
        for (int corner = 0; corner < 4; corner++)
        {
            Near(before.Corners[corner].Position + Vector3.UnitX, corners[corner].Position);
        }
    }

    [Theory]
    [InlineData(ParticleSimulationSpace.Local, 0f)]
    [InlineData(ParticleSimulationSpace.World, 0f)]
    [InlineData(ParticleSimulationSpace.Local, 0.5f)]
    [InlineData(ParticleSimulationSpace.World, -2f)]
    public void TheBounds_HoldTheQuad_FromAnyCamera(ParticleSimulationSpace space, float pivot)
    {
        ParticleEffectAsset asset = Asset(space);
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.FindModule<DrawModule>().SpeedScale = 0.5f;
        emitter.FindModule<DrawModule>().CameraOffset = 0.75f;
        emitter.FindModule<DrawModule>().BillboardPivot = new Vector2(pivot, pivot);
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(4f, 1f, 2f));
        ParticleRuntimeInstance instance = Born(asset, Matrix.CreateScale(2f) * Matrix.CreateRotationY(1f) * Matrix.CreateTranslation(5f, 6f, 7f));
        instance.Step(30);
        instance.UpdateBounds();
        BoundingBox bounds = instance.Emitters[0].WorldBounds;
        foreach (Vector3 eye in new[] { new Vector3(0f, 0f, 30f), new Vector3(30f, 2f, 1f), new Vector3(-3f, 30f, 4f) })
        {
            foreach (VertexPositionColorTexture corner in Draw(instance, Camera(eye, new Vector3(5f, 6f, 7f), false)).Corners)
            {
                Assert.Equal(ContainmentType.Contains, bounds.Contains(corner.Position));
            }
        }
    }

    [Fact]
    public void WithoutTheQuadsOfARenderer_TheExtractionSaysWhy()
    {
        ParticleRuntimeInstance instance = Born(Asset());
        Assert.Contains("its stretched billboards need the quads of a renderer",
            Assert.Throws<InvalidOperationException>(() => ParticleRenderPacketExtractor.Extract(instance, Eye, Color.White, [])).Message);
    }

    [Fact]
    public void AComponent_ReservesItsQuads_AndDrawsWithoutAllocation()
    {
        var fixture = new BaselineFixture();
        var renderer = new ParticleRendererComponent(fixture.Game);
        fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, Eye, new Rectangle(0, 0, 64, 64)));
        ParticleEffectAsset asset = Asset(capacity: 5000);
        asset.Emitters[0].GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        var component = new ParticleSystemComponent { PlayOnStart = true };
        var entity = new Entity { Name = "Streaks", RootComponent = component };
        component.SetParticleEffectAsset(asset);
        entity.Initialize();
        fixture.World.Entities.Add(entity);
        entity.InitializeWithWorld(fixture.World);
        Assert.Equal(2500, component.Emit(2500));
        Assert.True(renderer.ExplicitQuads.Capacity >= 5000);
        component.Draw(0f);
        Assert.Equal(2500, renderer.ExplicitQuads.Count);

        // A second view stays within the 5000 packets and quads the component reserved.
        long before = AllocationWindow.Start();
        component.Draw(0f);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0L, allocated);
        Assert.Equal(5000, renderer.ExplicitQuads.Count);
    }
}
