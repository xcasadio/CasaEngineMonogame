using System.Reflection;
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

/// <summary>The packets and the corners the ribbon of a particle is drawn with (ADR-0409).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParticleRibbonDrawTests
{
    private static readonly Vector3 Eye = new(0f, 0f, 10f);
    private static readonly Guid RibbonTexture = Guid.Parse("6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b0002");

    /// <summary>An emitter whose particles go along +Y at 4 m/s, with a ribbon of half a second.</summary>
    private static ParticleEffectAsset Asset(ParticleSimulationSpace space = ParticleSimulationSpace.World, int capacity = 1)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Comet", Duration = 100f, MaxParticles = capacity };
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(50f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(4f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(0.1f));
        emitter.SimulationSpace = space;
        emitter.Modules.Add(new RibbonModule { LifetimeSeconds = 0.5f, MaxPoints = 32, Width = 0.4f });
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static ParticleRuntimeInstance Played(ParticleEffectAsset asset, int steps = 60, Matrix? world = null)
    {
        Assert.Empty(asset.Validate());
        var instance = new ParticleRuntimeInstance(asset, 5u) { WorldMatrix = world ?? Matrix.Identity };
        instance.Emit(asset.Emitters[0].MaxParticles);
        for (int step = 0; step < steps; step++)
        {
            instance.Step(60);
        }

        return instance;
    }

    /// <summary>The corners of a ribbon: 0 and 3 of each quad at the newer point, 1 and 2 at the older one.</summary>
    private readonly record struct Drawn(ParticleRenderPacket Packet, VertexPositionColorTexture[] Corners)
    {
        public int Quads => Corners.Length / 4;
        public VertexPositionColorTexture Head => Corners[0];
        public VertexPositionColorTexture Tail => Corners[^3];
        public Vector3 HeadSide => Corners[3].Position - Corners[0].Position;
        public Vector3 TailSide => Corners[^2].Position - Corners[^3].Position;
        public Vector3 HeadPosition => (Corners[3].Position + Corners[0].Position) * 0.5f;
        public Vector3 TailPosition => (Corners[^2].Position + Corners[^3].Position) * 0.5f;
    }

    private static List<ParticleRenderPacket> Extract(ParticleRuntimeInstance instance, ParticleExplicitQuadBuffer quads, ParticleView? view = null, Color? tint = null, Vector3? scale = null)
    {
        var packets = new List<ParticleRenderPacket>();
        ParticleRenderPacketExtractor.Extract(instance, view ?? ParticleView.At(Eye), tint ?? Color.White, scale ?? Vector3.One, packets, quads);
        return packets;
    }

    private static Drawn Ribbon(ParticleRenderPacket packet, ParticleExplicitQuadBuffer quads)
    {
        var corners = new List<VertexPositionColorTexture>();
        for (int quad = 0; quad < packet.QuadCount; quad++)
        {
            corners.AddRange(quads.Get(packet.ExplicitQuadIndex + quad));
        }

        return new Drawn(packet, corners.ToArray());
    }

    private static Drawn Draw(ParticleRuntimeInstance instance, ParticleView? view = null, Color? tint = null, Vector3? scale = null)
    {
        var quads = new ParticleExplicitQuadBuffer();
        return Ribbon(Extract(instance, quads, view, tint, scale)[0], quads);
    }

    private static ParticleView Camera(Vector3 eye, Vector3 target)
        => new(new RenderFrame(Matrix.CreateLookAt(eye, target, Vector3.Up), Matrix.CreatePerspectiveFieldOfView(1f, 1f, 0.1f, 100f), eye, default));

    private static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, got {actual}");

    private static FloatCurve ToZero()
    {
        var curve = new FloatCurve();
        curve.AddKey(0f, 1f);
        curve.AddKey(1f, 0f);
        return curve;
    }

    [Fact]
    public void ATaperedRibbon_FacesTheCamera_AndItsSegmentsShareTheirCorners()
    {
        ParticleEffectAsset asset = Asset();
        asset.Emitters[0].FindModule<RibbonModule>().WidthOverTrail = ToZero();
        ParticleRuntimeInstance instance = Played(asset);

        Drawn drawn = Draw(instance);

        Near(instance.Emitters[0].Particles[0].Position, drawn.HeadPosition);
        Near(drawn.HeadPosition - new Vector3(0f, 2f, 0f), drawn.TailPosition);
        Assert.Equal(0.4f, drawn.HeadSide.Length(), 1e-4f);
        Assert.Equal(0f, drawn.TailSide.Length(), 1e-4f);
        for (int quad = 0; quad < drawn.Quads; quad++)
        {
            Vector3 middle = (drawn.Corners[quad * 4].Position + drawn.Corners[quad * 4 + 3].Position) * 0.5f;
            Vector3 side = drawn.Corners[quad * 4 + 3].Position - drawn.Corners[quad * 4].Position;
            Assert.Equal(0.4f * (1f - Vector3.Distance(middle, drawn.HeadPosition) / 2f), side.Length(), 1e-3f);
            Assert.Equal(0f, Vector3.Dot(side, Eye - middle), 1e-3f);
            Assert.Equal(0f, side.Y, 1e-4f);
            if (quad > 0)
            {
                Assert.Equal(drawn.Corners[quad * 4 - 3], drawn.Corners[quad * 4]);
                Assert.Equal(drawn.Corners[quad * 4 - 2], drawn.Corners[quad * 4 + 3]);
            }
        }
    }

    [Theory]
    [InlineData(ParticleSimulationSpace.World)]
    [InlineData(ParticleSimulationSpace.Local)]
    public void AVerticalRibbonInOrbit_StaysVertical_FromAnyCamera_WithoutTheScaleOfItsEmitter(ParticleSimulationSpace space)
    {
        ParticleEffectAsset asset = Asset(space);
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().Radius = 2f;
        emitter.GetOrAddModule<ShapeModule>().EmitFromShell = true;
        emitter.Modules.Add(new OrbitModule { Axis = Vector3.UnitZ, Strength = FloatRange.Constant(180f) });
        emitter.FindModule<RibbonModule>().Alignment = RibbonAlignment.Axis;
        emitter.FindModule<RibbonModule>().WidthAxis = new Vector3(0f, 0f, 3f);
        // The circle of the shape turns around Z; the emitter lays it on the ground, three times as large.
        Matrix world = Matrix.CreateScale(3f) * Matrix.CreateRotationX(-MathHelper.PiOver2);
        ParticleRuntimeInstance instance = Played(asset, world: world);

        foreach (Vector3 eye in new[] { new Vector3(0f, 0f, 30f), new Vector3(9f, 20f, 3f) })
        {
            Drawn drawn = Draw(instance, Camera(eye, Vector3.Zero));
            Assert.True(drawn.Quads > 5);
            for (int quad = 0; quad < drawn.Quads; quad++)
            {
                Near(new Vector3(0f, 0.4f, 0f), drawn.Corners[quad * 4 + 3].Position - drawn.Corners[quad * 4].Position);
            }
        }
    }

    [Fact]
    public void TheColour_IsThatOfTheGradientOfTheParticleAndOfTheTint_WithTheirIntensities()
    {
        ParticleEffectAsset asset = Asset();
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.FindModule<ParticleModule>().StartColor = new ColorGradient();
        emitter.FindModule<ParticleModule>().StartColor.AddColorKey(0f, new Color(255, 51, 255), 2f);
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(0.4f);
        emitter.FindModule<RibbonModule>().ColorOverTrail = new ColorGradient();
        emitter.FindModule<RibbonModule>().ColorOverTrail.AddColorKey(0f, new Color(255, 255, 102), 4f);
        emitter.FindModule<RibbonModule>().ColorOverTrail.AddColorKey(1f, new Color(255, 255, 102), 1f);
        emitter.FindModule<RibbonModule>().ColorOverTrail.AddAlphaKey(0f, 1f);
        emitter.FindModule<RibbonModule>().ColorOverTrail.AddAlphaKey(1f, 0f);

        Drawn drawn = Draw(Played(asset), tint: new Color(255, 255, 255, 128), scale: new Vector3(1f, 0.5f, 1f));

        // The strongest intensity of the ribbon is on the packet, the rest in the corners.
        Assert.Equal(new Vector3(8f, 4f, 8f), drawn.Packet.ColorScale);
        Assert.Equal(new Color(255, 51, 102, 51), drawn.Head.Color);
        AssertNear(new Color(64, 13, 26, 0), drawn.Tail.Color);

        emitter.FindModule<RibbonModule>().InheritParticleColor = false;
        drawn = Draw(Played(asset));
        Assert.Equal(new Vector3(4f), drawn.Packet.ColorScale);
        Assert.Equal(new Color(255, 255, 102, 255), drawn.Head.Color);

        static void AssertNear(Color expected, Color actual)
            => Assert.True(Math.Abs(expected.R - actual.R) <= 1 && Math.Abs(expected.G - actual.G) <= 1 && Math.Abs(expected.B - actual.B) <= 1
                && Math.Abs(expected.A - actual.A) <= 1, $"expected {expected}, got {actual}");
    }

    [Fact]
    public void TheTexture_RunsOnceOverTheRibbon_OrOncePerSegment_AndTheCutTailKeepsItsPart()
    {
        ParticleEffectAsset asset = Asset();
        asset.Emitters[0].FindModule<RibbonModule>().MinVertexDistance = 0.3f;
        ParticleRuntimeInstance instance = Played(asset, 62);
        Drawn stretched = Draw(instance);
        Assert.Equal(new Vector2(0f, 0f), stretched.Head.TextureCoordinate);
        Assert.Equal(new Vector2(0f, 1f), stretched.Corners[3].TextureCoordinate);
        Assert.Equal(new Vector2(1f, 0f), stretched.Tail.TextureCoordinate);

        asset.Emitters[0].FindModule<RibbonModule>().TextureMode = RibbonTextureMode.RepeatPerSegment;
        Drawn repeated = Draw(instance);
        for (int quad = 0; quad < repeated.Quads - 1; quad++)
        {
            Assert.Equal(0f, repeated.Corners[quad * 4].TextureCoordinate.X);
            Assert.Equal(1f, repeated.Corners[quad * 4 + 1].TextureCoordinate.X);
        }

        // The segments are 1/3 m long: the texture of the last one stops where it is cut.
        int last = repeated.Quads - 1;
        float length = Vector3.Distance(repeated.Corners[last * 4].Position, repeated.Corners[last * 4 + 1].Position);
        Assert.True(length < 0.33f);
        Assert.Equal(length * 3f, repeated.Tail.TextureCoordinate.X, 1e-3f);
    }

    [Fact]
    public void EachRibbonIsOnePacket_BehindItsParticles_WithTheStateOfTheEmitter()
    {
        ParticleEffectAsset asset = Asset(capacity: 3);
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Subtractive;
        emitter.FindModule<DrawModule>().SortMode = ParticleSortMode.None;
        emitter.FindModule<DrawModule>().DepthTest = false;
        emitter.FindModule<DrawModule>().RenderQueue = 7;
        emitter.FindModule<DrawModule>().Layer = 3;
        emitter.FindModule<RibbonModule>().TextureAssetId = RibbonTexture;
        ParticleRuntimeInstance instance = Played(asset);

        List<ParticleRenderPacket> packets = Extract(instance, new ParticleExplicitQuadBuffer());

        Assert.Equal(6, packets.Count);
        Assert.All(packets[..3], packet =>
        {
            Assert.True(packet.QuadCount > 5);
            Assert.Equal(RibbonTexture, packet.TextureAssetId);
            Assert.False(packet.KeepsFallbackTexture);
        });
        Assert.All(packets[3..], packet => Assert.Equal((-1, Guid.Empty), (packet.ExplicitQuadIndex, packet.TextureAssetId)));
        Assert.All(packets, packet => Assert.Equal((ParticleBlendMode.Subtractive, ParticleSortMode.None, false, false, 7, 3),
            (packet.BlendMode, packet.SortMode, packet.DepthTest, packet.DepthWrite, packet.RenderQueue, packet.Layer)));

        emitter.FindModule<RibbonModule>().DrawParticle = false;
        Assert.Equal(3, Extract(instance, new ParticleExplicitQuadBuffer()).Count);
    }

    [Fact]
    public void ARibbon_IsSortedByItsMiddle()
    {
        ParticleRuntimeInstance instance = Played(Asset());
        Vector3 head = instance.Emitters[0].Particles[0].Position;
        // From the head, its middle is 1 m away and its particle at the eye.
        List<ParticleRenderPacket> packets = Extract(instance, new ParticleExplicitQuadBuffer(), ParticleView.At(head));

        Assert.Equal(1f, MathF.Sqrt(packets[0].DistanceToCameraSquared), 0.1f);
        Assert.Equal(0f, packets[1].DistanceToCameraSquared);
        ParticleRenderPacketSorter.Sort(packets);
        Assert.True(packets[0].QuadCount > 1);
    }

    [Fact]
    public void TheCameraOffset_MovesTheWholeRibbonTowardTheEye()
    {
        ParticleEffectAsset asset = Asset();
        ParticleRuntimeInstance instance = Played(asset, 6);
        Drawn there = Draw(instance);
        instance.CameraOffsetOverride = 2f;
        Drawn closer = Draw(instance);

        Near(there.HeadPosition + Vector3.Normalize(Eye - there.HeadPosition) * 2f, closer.HeadPosition);
        Near(there.TailPosition + Vector3.Normalize(Eye - there.TailPosition) * 2f, closer.TailPosition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASnapshot_DrawsTheRibbonOfItsStep_PlacedByTheDrawnRoot_AfterTheNextStep(bool smoothed)
    {
        foreach (ParticleSimulationSpace space in new[] { ParticleSimulationSpace.Local, ParticleSimulationSpace.World })
        {
            ParticleEffectAsset asset = Asset(space);
            asset.Emitters[0].FindModule<RibbonModule>().MaxPoints = 6;
            asset.Emitters[0].FindModule<RibbonModule>().Smoothing = smoothed ? new RibbonSmoothing { MaxSegmentLength = 0.02f } : null;
            asset.Emitters[0].FindModule<RibbonModule>().Jitter = 0.1f;
            asset.Emitters[0].FindModule<RibbonModule>().JitterIntervalSeconds = 1f / 60f;
            ParticleRuntimeInstance instance = Played(asset);
            var snapshot = new ParticleRenderSnapshot(instance);
            Vector3 root = space == ParticleSimulationSpace.Local ? new Vector3(0f, 0f, 3f) : Vector3.Zero;
            for (int step = 0; step < 20; step++)
            {
                Drawn before = Draw(instance);
                snapshot.Capture(instance);
                instance.Step(60);
                Assert.NotEqual(before.HeadPosition, Draw(instance).HeadPosition);

                var packets = new List<ParticleRenderPacket>();
                var quads = new ParticleExplicitQuadBuffer();
                ParticleRenderPacketExtractor.Extract(instance, snapshot, Matrix.CreateTranslation(root), ParticleView.At(Eye + root), Color.White, Vector3.One, packets, quads);
                Drawn drawn = Ribbon(packets[0], quads);
                Assert.Equal(before.Corners.Length, drawn.Corners.Length);
                for (int corner = 0; corner < drawn.Corners.Length; corner++)
                {
                    Near(before.Corners[corner].Position + root, drawn.Corners[corner].Position);
                }
            }
        }
    }

    [Theory]
    [InlineData(ParticleSimulationSpace.Local, false)]
    [InlineData(ParticleSimulationSpace.World, false)]
    [InlineData(ParticleSimulationSpace.Local, true)]
    [InlineData(ParticleSimulationSpace.World, true)]
    public void TheBounds_HoldTheRibbon_FromAnyCamera(ParticleSimulationSpace space, bool smoothed)
    {
        ParticleEffectAsset asset = Asset(space);
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        emitter.FindModule<RibbonModule>().Smoothing = smoothed ? new RibbonSmoothing() : null;
        emitter.FindModule<DrawModule>().CameraOffset = 0.75f;
        emitter.FindModule<RibbonModule>().Jitter = 0.5f;
        emitter.FindModule<RibbonModule>().WidthOverTrail = FloatCurve.Constant(2f);
        var center = new Vector3(5f, 6f, 7f);
        ParticleRuntimeInstance instance = Played(asset, world: Matrix.CreateScale(2f) * Matrix.CreateRotationY(1f) * Matrix.CreateTranslation(center));
        instance.UpdateBounds();
        foreach (Vector3 eye in new[] { new Vector3(0f, 0f, 30f), new Vector3(30f, 2f, 1f), new Vector3(-3f, 30f, 4f) })
        {
            foreach (VertexPositionColorTexture corner in Draw(instance, Camera(eye, center)).Corners)
            {
                Assert.Equal(ContainmentType.Contains, instance.Bounds.Contains(corner.Position));
            }
        }
    }

    [Fact]
    public void ASmoothedRibbonInOrbit_IsRound_KeepsItsLengthInTime_AndPassesThroughItsSamples()
    {
        Drawn straight = Orbit(null);
        Drawn smoothed = Orbit(new RibbonSmoothing { MaxSegmentLength = 0.01f, MaxSubdivisions = 8 });

        // A quarter of a turn, with one sample every 15 degrees.
        Assert.Equal(6, straight.Quads);
        Assert.Equal(48, smoothed.Quads);
        Assert.True(Farthest(straight, 0) > 0.015f);
        // The stretch at the head has no sample past it to give its direction.
        Assert.True(Farthest(smoothed, 0) < 0.0125f);
        Assert.True(Farthest(smoothed, 8) < 0.001f);
        Near(straight.HeadPosition, smoothed.HeadPosition);
        Near(straight.TailPosition, smoothed.TailPosition, 1e-3f);
        for (int quad = 0; quad < straight.Quads; quad++)
        {
            Near(Middle(straight, quad), Middle(smoothed, quad * 8));
        }
        Assert.Equal(1f, smoothed.Tail.TextureCoordinate.X, 1e-4f);

        static Drawn Orbit(RibbonSmoothing smoothing)
        {
            ParticleEffectAsset asset = Asset();
            ParticleEmitterDefinition emitter = asset.Emitters[0];
            emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
            emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
            emitter.GetOrAddModule<ShapeModule>().Radius = 2f;
            emitter.GetOrAddModule<ShapeModule>().EmitFromShell = true;
            emitter.Modules.Add(new OrbitModule { Axis = Vector3.UnitZ, Strength = FloatRange.Constant(180f) });
            emitter.FindModule<RibbonModule>().MinVertexDistance = 0.5f;
            emitter.FindModule<RibbonModule>().Smoothing = smoothing;
            return Draw(Played(asset));
        }

        static Vector3 Middle(Drawn drawn, int quad) => (drawn.Corners[quad * 4].Position + drawn.Corners[quad * 4 + 3].Position) * 0.5f;

        // The farthest a line between two drawn points goes from the circle of the orbit.
        static float Farthest(Drawn drawn, int first) => Enumerable.Range(first, drawn.Quads - first).Max(quad =>
            MathF.Abs(2f - ((Middle(drawn, quad) + (drawn.Corners[quad * 4 + 1].Position + drawn.Corners[quad * 4 + 2].Position) * 0.5f) * 0.5f).Length()));
    }

    [Fact]
    public void WithoutTheQuadsOfARenderer_TheExtractionSaysWhy()
    {
        ParticleRuntimeInstance instance = Played(Asset(), 1);
        Assert.Contains("its ribbons need the quads of a renderer",
            Assert.Throws<InvalidOperationException>(() => ParticleRenderPacketExtractor.Extract(instance, Eye, Color.White, [])).Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AComponent_ReservesItsRibbons_DrawsThemWithoutAllocation_AndMovesThemWithItsEntity(bool smoothed)
    {
        var fixture = new BaselineFixture();
        var renderer = new ParticleRendererComponent(fixture.Game);
        var submitted = (List<ParticleRenderPacket>)typeof(ParticleRendererComponent).GetField("_packets", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;
        fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, Eye, new Rectangle(0, 0, 64, 64)));
        ParticleEffectAsset asset = Asset(capacity: 100);
        asset.Emitters[0].GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        asset.Emitters[0].FindModule<RibbonModule>().DieWithParticle = false;
        asset.Emitters[0].FindModule<RibbonModule>().Smoothing = smoothed ? new RibbonSmoothing { MaxSegmentLength = 0.02f, MaxSubdivisions = 4 } : null;
        var component = new ParticleSystemComponent { PlayOnStart = true, OwnerDriven = true };
        var entity = new Entity { Name = "Comets", RootComponent = component };
        component.SetParticleEffectAsset(asset);
        entity.Initialize();
        fixture.World.Entities.Add(entity);
        entity.InitializeWithWorld(fixture.World);
        Assert.Equal(100, component.Emit(100));
        Assert.True(renderer.ExplicitQuads.Capacity >= 200 * 31 * (smoothed ? 4 : 1));
        for (int step = 0; step < 40; step++)
        {
            component.RuntimeInstance!.Step(60);
            Clear();
            component.Draw(0f);
        }
        Assert.True(renderer.ExplicitQuads.Count > 100 * 20);

        long before = AllocationWindow.Start();
        for (int step = 0; step < 5; step++)
        {
            component.RuntimeInstance!.Step(60);
            Clear();
            component.Draw(0f);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);

        Vector3[] places = Middles();
        var offset = new Vector3(64f, 0f, -32f);
        fixture.World.ShiftEntities([entity], offset);
        Vector3[] shifted = Middles();
        for (int index = 0; index < places.Length; index++)
        {
            Near(places[index] + offset, shifted[index], 1e-3f);
        }

        // What a flush leaves: a renderer that never draws would keep the packets of every step.
        void Clear()
        {
            submitted.Clear();
            renderer.ExplicitQuads.Clear();
        }

        // The middle of the first edge of each quad does not depend on where the camera is.
        Vector3[] Middles()
        {
            Clear();
            component.Draw(0f);
            return Enumerable.Range(0, renderer.ExplicitQuads.Count).Select(quad =>
                (renderer.ExplicitQuads.Get(quad)[0].Position + renderer.ExplicitQuads.Get(quad)[3].Position) * 0.5f).ToArray();
        }
    }

    // T-3: the same for the ribbon of a particle that rests, or hardly moves.
    [Theory]
    [InlineData(0f)]
    [InlineData(1e-4f)]
    public void ASmoothedJitteredRibbon_OfAParticleThatAlmostRests_ShowsNoPieceOfRibbonToTheSide(float speedLeft)
    {
        ParticleEffectAsset asset = Asset();
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        // 4 m/s for a quarter of a second, then almost nothing.
        var velocity = new FloatCurve();
        velocity.AddKey(0f, 1f);
        velocity.AddKey(0.005f, 1f);
        velocity.AddKey(0.0051f, speedLeft);
        velocity.AddKey(1f, speedLeft);
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = velocity;
        emitter.FindModule<RibbonModule>().LifetimeSeconds = 2f;
        emitter.FindModule<RibbonModule>().Jitter = 2f;

        // The straight form is flat up to the point dated when the particle slowed down, which the jitter moves.
        Drawn straight = Draw(Played(asset, 30));
        emitter.FindModule<RibbonModule>().Smoothing = new RibbonSmoothing { MaxSegmentLength = 100f };
        Drawn smoothed = Draw(Played(asset, 30));

        Vector3 older = (straight.Corners[1].Position + straight.Corners[2].Position) * 0.5f;
        Assert.True(Vector3.Distance(straight.HeadPosition, older) > 0.01f);
        // The head is on the particle (ADR-0409), and the stretch behind it is no longer than the way made since.
        Near(straight.HeadPosition, smoothed.HeadPosition);
        Near(smoothed.HeadPosition, (smoothed.Corners[1].Position + smoothed.Corners[2].Position) * 0.5f, 1e-3f);
    }
}
