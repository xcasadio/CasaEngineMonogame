using CasaEngine.Core.Math.Geometry;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class ParticleRuntimeBoundsTests
{
    [Fact]
    public void UpdateBounds_LocalSimulation_TransformsBoundsToWorld()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.Local, new Vector2(4.0f, 4.0f));
        var runtime = new ParticleEmitterRuntime(definition)
        {
            WorldMatrix = Matrix.CreateTranslation(10.0f, 0.0f, 0.0f),
        };
        runtime.Emit(1);

        runtime.UpdateBounds(runtime.WorldMatrix);

        Assert.True(runtime.HasBounds);
        Assert.Equal(new Vector3(-2.0f, -2.0f, -2.0f), runtime.LocalBounds.Min);
        Assert.Equal(new Vector3(2.0f, 2.0f, 2.0f), runtime.LocalBounds.Max);
        Assert.Equal(new Vector3(8.0f, -2.0f, -2.0f), runtime.WorldBounds.Min);
        Assert.Equal(new Vector3(12.0f, 2.0f, 2.0f), runtime.WorldBounds.Max);
    }

    [Fact]
    public void BillboardPivotBoundsIncludeTheDrawnQuadWithoutScalingItWithTheEmitter()
    {
        var definition = CreateDefinition(ParticleSimulationSpace.Local, new Vector2(4f, 2f));
        definition.FindModule<DrawModule>().BillboardPivot = new Vector2(0.25f, -0.5f);
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(definition);
        var instance = new ParticleRuntimeInstance(asset)
        {
            WorldMatrix = Matrix.CreateScale(0.1f, 2f, 0.5f) * Matrix.CreateTranslation(10f, 0f, 0f),
            CameraOffsetOverride = 1f,
        };
        var emitter = instance.Emitters[0];
        emitter.Emit(1);
        emitter.GetParticle(0).Rotation = MathHelper.PiOver2;
        var packets = new List<ParticleRenderPacket>(1);
        Span<VertexPositionColorTexture> vertices = stackalloc VertexPositionColorTexture[4];
        UpdateAndExtract();
        var packet = Assert.Single(packets);
        Assert.Equal(new Vector3(10f, 0f, 0f), Vector3.Transform(emitter.GetParticle(0).Position, instance.WorldMatrix));
        Assert.Equal(new Vector3(9f, 0f, 0f), packet.Position);
        Assert.Equal(100f, packet.DistanceToCameraSquared);
        Assert.Equal(new Vector3(-2f), emitter.LocalBounds.Min);
        ParticleRendererComponent.WriteBillboardVertices(in packet, Vector3.UnitY, Vector3.UnitZ, vertices);
        foreach (var vertex in vertices)
        {
            Assert.Equal(ContainmentType.Contains, instance.Bounds.Contains(vertex.Position));
        }
        Assert.InRange(instance.Bounds.Max.X, 14.60f, 14.61f);

        for (int i = 0; i < 64; i++)
        {
            UpdateAndExtract();
            ParticleRendererComponent.WriteBillboardVertices(in packet, Vector3.UnitY, Vector3.UnitZ, vertices);
        }
        long before = AllocationWindow.Start();
        for (int i = 0; i < 64; i++)
        {
            UpdateAndExtract();
            ParticleRendererComponent.WriteBillboardVertices(in packet, Vector3.UnitY, Vector3.UnitZ, vertices);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void UpdateAndExtract()
        {
            instance.UpdateBounds();
            ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);
        }
    }

    [Fact]
    public void BillboardPivotDoesNotAffectAuthoringBoundsBeforeParticlesAreAlive()
    {
        var asset = new ParticleEffectAsset();
        var definition = CreateDefinition(ParticleSimulationSpace.World, new Vector2(4f, 2f));
        asset.Emitters.Add(definition);
        var component = new ParticleSystemComponent();
        component.SetParticleEffectAsset(asset);
        BoundingBox legacy = component.GetBoundingBox();

        definition.FindModule<DrawModule>().BillboardPivot = new Vector2(2f, -1f);
        Assert.Equal(legacy, component.GetBoundingBox());
    }

    [Fact]
    public void Emit_WorldSimulation_TransformsParticleAtSpawnOnly()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.World, new Vector2(2.0f, 2.0f));
        var runtime = new ParticleEmitterRuntime(definition)
        {
            WorldMatrix = Matrix.CreateTranslation(10.0f, 0.0f, 0.0f),
        };

        runtime.Emit(1);
        Assert.Equal(new Vector3(10.0f, 0.0f, 0.0f), runtime.GetParticle(0).Position);

        runtime.UpdateBounds(Matrix.CreateTranslation(20.0f, 0.0f, 0.0f));

        Assert.True(runtime.HasBounds);
        Assert.Equal(new Vector3(9.0f, -1.0f, -1.0f), runtime.WorldBounds.Min);
        Assert.Equal(new Vector3(11.0f, 1.0f, 1.0f), runtime.WorldBounds.Max);
    }

    [Fact]
    public void RuntimeInstance_UpdateBounds_UnionsEmitterWorldBounds()
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(CreateDefinition(ParticleSimulationSpace.Local, Vector2.One * 2.0f));
        asset.Emitters.Add(CreateDefinition(ParticleSimulationSpace.Local, Vector2.One * 2.0f));
        var instance = new ParticleRuntimeInstance(asset);
        instance.Emitters[0].Emit(1);
        instance.Emitters[1].Emit(1);
        ref Particle particle = ref instance.Emitters[1].GetParticle(0);
        particle.Position = new Vector3(5.0f, 0.0f, 0.0f);

        instance.UpdateBounds();

        Assert.True(instance.HasBounds);
        Assert.Equal(new Vector3(-1.0f, -1.0f, -1.0f), instance.Bounds.Min);
        Assert.Equal(new Vector3(6.0f, 1.0f, 1.0f), instance.Bounds.Max);
    }

    // ADR-0378: the particles kept from the step before are measured again where the root carries them, without going back by its inverse.
    [Theory]
    [InlineData("billboard")]
    [InlineData("pivot")]
    [InlineData("stretched")]
    [InlineData("ribbon")]
    public void KeptParticles_MeasuredAtAMatrix_HaveTheBoxTheyHadAlive(string look)
    {
        // A single ribbon: its tail, which the time of the step cuts, is a side of the box.
        int count = look == "ribbon" ? 1 : 8;
        var asset = new ParticleEffectAsset();
        foreach (ParticleSimulationSpace space in new[] { ParticleSimulationSpace.Local, ParticleSimulationSpace.World })
        {
            ParticleEmitterDefinition definition = CreateDefinition(space, new Vector2(1f, 0.5f));
            definition.MaxParticles = count;
            definition.Duration = 100f;
            definition.GetOrAddModule<RateModule>().Rate = 0f;
            definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
            definition.GetOrAddModule<ShapeModule>().Radius = 3f;
            definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(50f);
            definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(6f);
            definition.FindModule<DrawModule>().CameraOffset = 0.25f;
            definition.FindModule<DrawModule>().BillboardPivot = look == "pivot" ? new Vector2(0.25f, -0.5f) : Vector2.Zero;
            definition.FindModule<DrawModule>().RenderMode = look == "stretched" ? ParticleRenderMode.StretchedBillboard : ParticleRenderMode.Billboard;
            if (look == "ribbon")
        {
            definition.Modules.Add(new RibbonModule { LifetimeSeconds = 0.5f, MaxPoints = 32, Width = 0.4f });
        }
            asset.Emitters.Add(definition);
        }

        Assert.Empty(asset.Validate());
        var instance = new ParticleRuntimeInstance(asset, 5u);
        foreach (ParticleEmitterRuntime emitter in instance.Emitters)
        {
            emitter.Emit(count);
        }

        for (int step = 0; step < 20; step++)
        {
            instance.Step(15);
        }

        var kept = new ParticleRenderSnapshot(instance);
        kept.Capture(instance);
        Matrix[] places = new[] { Vector3.One, Vector3.Zero, new Vector3(0f, 1f, 1f), new Vector3(-2f, 1f, 3f) }
            .Select(scale => Matrix.CreateScale(scale) * Matrix.CreateRotationZ(0.5f) * Matrix.CreateTranslation(100f, 20f, 3f)).ToArray();
        BoundingBox[] alive = places.Select(Living).ToArray();

        // The living ones go on, and the kept ones do not.
        instance.Step(15);
        for (int index = 0; index < places.Length; index++)
        {
            BoundingBox measured = BoundingBoxHelper.Create();
            kept.ExpandByLocalSpace(ref measured, instance, places[index]);
            Assert.Equal(alive[index], measured);
        }

        Assert.NotEqual(alive[0], Living(places[0]));

        // Only the emitter in local space follows the matrix.
        BoundingBox Living(Matrix place)
        {
            instance.WorldMatrix = place;
            instance.UpdateBounds();
            Assert.True(instance.Emitters[0].HasBounds && instance.Emitters[1].HasBounds);
            return instance.Emitters[0].WorldBounds;
        }
    }

    [Fact]
    public void Clear_InvalidatesRuntimeBounds()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.Local, Vector2.One * 2.0f);
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(1);
        runtime.UpdateBounds(Matrix.Identity);
        Assert.True(runtime.HasBounds);

        runtime.Clear();

        Assert.False(runtime.HasBounds);
        Assert.Equal(default, runtime.WorldBounds);
    }

    [Fact]
    public void OpeningWaitsForVisibleParticlesAndPausesTheCataloguedEffects()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "CasaEngine.MonoGame.sln")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        foreach (string relative in new[]
        {
            Path.Combine("SkinnedAnimationSample", "Particles", "PreviewSparks.particle"),
            Path.Combine("SampleProject", "Particles", "SparkBurst_Additive.particle"),
        })
        {
            var asset = new ParticleEffectAsset();
            asset.Load(JObject.Parse(File.ReadAllText(Path.Combine(root.FullName, "Projects", relative))));
            var instance = new ParticleRuntimeInstance(asset, asset.Seed);
            instance.Play();

            Assert.False(ParticlePreviewOpening.TryGetVisibleBounds(instance, out _));
            Assert.True(ParticlePreviewOpening.TryFindFirstFrame(instance, seconds => instance.Update(seconds), out int steps), relative);
            Assert.InRange(steps, 1, ParticlePreviewOpening.MaxSteps);
            Assert.Equal(ParticlePlaybackState.Paused, instance.PlaybackState);
            Assert.True(ParticlePreviewOpening.TryGetVisibleBounds(instance, out var bounds));

            instance.Update(1f / ParticlePreviewOpening.StepsPerSecond);
            Assert.True(ParticlePreviewOpening.TryGetVisibleBounds(instance, out var pausedBounds));
            Assert.Equal(bounds, pausedBounds);
        }
    }

    [Fact]
    public void OpeningBudgetsDelayedEmissionWithoutMistakingItForAnEmptyEffect()
    {
        var emitter = CreateDefinition(ParticleSimulationSpace.Local, Vector2.One);
        emitter.StartDelay = 4f;
        emitter.GetOrAddModule<RateModule>().Rate = 10f;
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(emitter);
        var instance = new ParticleRuntimeInstance(asset, asset.Seed);
        instance.Play();

        Assert.False(ParticlePreviewOpening.TryFindFirstFrame(instance, seconds => instance.Update(seconds), out int steps));
        Assert.Equal(ParticlePreviewOpening.MaxSteps, steps);
        Assert.Equal(ParticlePlaybackState.Playing, instance.PlaybackState);
        Assert.Equal(0, instance.Metrics.AliveCount);
        instance.Update(3f);
        Assert.True(ParticlePreviewOpening.TryGetVisibleBounds(instance, out _));
    }

    [Fact]
    public void AlwaysVisible_ReflectsRendererModuleFlag()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.Local, Vector2.One);
        definition.FindModule<DrawModule>().AlwaysVisible = true;

        var runtime = new ParticleEmitterRuntime(definition);

        Assert.True(runtime.AlwaysVisible);
    }

    private static ParticleEmitterDefinition CreateDefinition(ParticleSimulationSpace simulationSpace, Vector2 size)
    {
        var definition = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            MaxParticles = 4,
            Duration = 10.0f,
        };

        definition.GetOrAddModule<RateModule>().Rate = 0.0f;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(10.0f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(size);
        definition.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        definition.SimulationSpace = simulationSpace;
        definition.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.White);
        return definition;
    }
}