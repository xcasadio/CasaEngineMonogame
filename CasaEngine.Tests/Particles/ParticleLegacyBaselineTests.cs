using CasaEngine.EditorServices.Particles;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Particles;

[Collection(GpuDeviceCollection.Name)]
public sealed class ParticleLegacyBaselineTests(ITestOutputHelper output)
{
    private const uint Seed = 12345;
    private const float GeometryTolerance = 1e-5f;

    private static readonly Birth[] FirstCycle =
    [
        new(0, 0, new(0.21831185f, -0.21238087f, -0.2760657f), new(0.71501875f, -0.69559354f, -0.9041752f), 4.517802f),
        new(1, 3, new(-0.41914234f, 0.21015829f, 0.15049799f), new(-0.7487984f, 0.37544808f, 0.26886487f), 5.587837f),
        new(2, 1, new(-0.25489363f, 0.07123983f, -0.16476583f), new(-1.205829f, 0.3370153f, -0.7794601f), 0.28843707f),
    ];

    private static readonly Birth[] SecondCycle =
    [
        new(1, 3, new(0.36175105f, 0.27119803f, -0.012333764f), new(0.40869465f, 0.30639076f, -0.013934287f), 4.990831f),
        new(2, 2, new(0.36405095f, 0.32756618f, 0.065629534f), new(0.76824635f, 0.69125354f, 0.13849613f), 3.624283f),
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BillboardVerticesKeepTheLegacyPositionAndUvBits(bool signedZero)
    {
        var packet = new ParticleRenderPacket
        {
            Position = new Vector3(8f, 16f, 32f),
            Size = new Vector2(4f, 2f),
            Rotation = MathHelper.PiOver2,
            FlipbookColumns = 4,
            FlipbookRows = 2,
            FlipbookFrameIndex = 5,
            FlipX = true,
            FlipY = true,
        };
        if (signedZero)
        {
            float negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
            packet.BillboardPivot = new Vector2(negativeZero, negativeZero);
        }
        Span<VertexPositionColorTexture> vertices = stackalloc VertexPositionColorTexture[4];
        ParticleRendererComponent.WriteBillboardVertices(in packet, Vector3.UnitX, Vector3.UnitY, vertices);

        AssertVertexBits(vertices[0], new Vector3(7f, 14f, 32f), new Vector2(0.5f, 1f));
        AssertVertexBits(vertices[1], new Vector3(7f, 18f, 32f), new Vector2(0.25f, 1f));
        AssertVertexBits(vertices[2], new Vector3(9f, 18f, 32f), new Vector2(0.25f, 0.5f));
        AssertVertexBits(vertices[3], new Vector3(9f, 14f, 32f), new Vector2(0.5f, 0.5f));
    }

    private static void AssertVertexBits(VertexPositionColorTexture actual, Vector3 position, Vector2 uv)
    {
        Assert.Equal(BitConverter.SingleToInt32Bits(position.X), BitConverter.SingleToInt32Bits(actual.Position.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(position.Y), BitConverter.SingleToInt32Bits(actual.Position.Y));
        Assert.Equal(BitConverter.SingleToInt32Bits(position.Z), BitConverter.SingleToInt32Bits(actual.Position.Z));
        Assert.Equal(BitConverter.SingleToInt32Bits(uv.X), BitConverter.SingleToInt32Bits(actual.TextureCoordinate.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(uv.Y), BitConverter.SingleToInt32Bits(actual.TextureCoordinate.Y));
    }

    [Theory]
    [InlineData(false, false, false, 4f, 2f, -1f, 1f)]
    [InlineData(true, false, false, 4f, 2f, -1f, -1f)]
    [InlineData(true, true, false, 4f, 2f, -1f, 1f)]
    [InlineData(false, false, true, 8f, 4f, -2f, -2f)]
    public void BillboardPivotAnchorsTheSameMirroredCellPoint(
        bool rotated, bool flipX, bool flipY, float width, float height, float centerX, float centerY)
    {
        var packet = new ParticleRenderPacket
        {
            BillboardPivot = new Vector2(0.25f, -0.5f),
            Rotation = rotated ? MathHelper.PiOver2 : 0f,
            FlipX = flipX,
            FlipY = flipY,
            Size = new Vector2(width, height),
            FlipbookColumns = 4,
            FlipbookRows = 2,
            FlipbookFrameIndex = 6,
        };
        Span<VertexPositionColorTexture> vertices = stackalloc VertexPositionColorTexture[4];
        ParticleRendererComponent.WriteBillboardVertices(in packet, Vector3.UnitX, Vector3.UnitY, vertices);

        Vector3 center = (vertices[0].Position + vertices[2].Position) * 0.5f;
        Assert.InRange(MathF.Abs(center.X - centerX), 0f, GeometryTolerance);
        Assert.InRange(MathF.Abs(center.Y - centerY), 0f, GeometryTolerance);
        Assert.Equal(new Vector2(flipX ? 0.75f : 0.5f, flipY ? 1f : 0.5f), vertices[0].TextureCoordinate);
        Assert.InRange(float.Abs(Vector3.Distance(vertices[0].Position, vertices[1].Position) - width), 0f, GeometryTolerance);
        Assert.InRange(float.Abs(Vector3.Distance(vertices[0].Position, vertices[3].Position) - height), 0f, GeometryTolerance);
    }

    [Theory]
    [InlineData(15, 3, 7, 2)]
    [InlineData(60, 14, 29, 8)]
    public void SeededBurstAtTheEndOfTwoCyclesKeepsItsPlaybackTrace(int cadence, int firstBurst, int secondBurst, int lifeSteps)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Duration = 0.25f, MaxParticles = 8 };
        emitter.GetOrAddModule<RateModule>().Rate = 0;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.24f, CountMin = 1, CountMax = 3 });
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.5f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.125f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(0.5f, 1.5f);
        emitter.GetOrAddModule<FlipbookModule>().Columns = 4;
        emitter.GetOrAddModule<FlipbookModule>().FrameCount = 4;
        emitter.GetOrAddModule<FlipbookModule>().RandomStartFrame = true;
        var runtime = new ParticleEmitterRuntime(emitter, Seed);
        runtime.Play();

        for (int step = 0; step <= secondBurst + lifeSteps; step++)
        {
            int born = runtime.Step(cadence);
            Assert.Equal(step, runtime.StepIndex);
            Assert.Equal(step == firstBurst ? 3 : step == secondBurst ? 2 : 0, born);
            Assert.Equal(step == firstBurst + lifeSteps ? 3 : step == secondBurst + lifeSteps ? 2 : 0, runtime.LastKilledCount);
            int age = step < secondBurst ? step - firstBurst : step - secondBurst;
            Birth[] births = step < secondBurst ? FirstCycle : SecondCycle;
            Assert.Equal(age >= 0 && age < lifeSteps ? births.Length : 0, runtime.AliveCount);
            if (born > 0 || runtime.LastKilledCount > 0)
            {
                output.WriteLine($"cadence={cadence} step={step} born={born} died={runtime.LastKilledCount} alive={runtime.AliveCount}");
            }

            for (int index = 0; index < runtime.AliveCount; index++)
            {
                int slot = runtime.AliveParticleIndices[index];
                Particle particle = runtime.Particles[slot];
                Assert.Equal(age, particle.AgeSteps);
                if (age == 0)
                {
                    Birth expected = births[index];
                    Assert.Equal(expected.Slot, slot);
                    Assert.Equal(expected.Frame, particle.FlipbookFrame);
                    AssertVector(expected.Position, particle.Position);
                    AssertVector(expected.Velocity, particle.Velocity);
                    Assert.InRange(MathF.Abs(expected.Rotation - particle.Rotation), 0, GeometryTolerance);
                }
                else if (age == 1 && index == 0)
                {
                    Vector3 position = (cadence, step < secondBurst) switch
                    {
                        (15, true) => new(0.26597977f, -0.25875378f, -0.33634406f),
                        (15, false) => new(0.38899738f, 0.2916241f, -0.013262716f),
                        (60, true) => new(0.23022883f, -0.2239741f, -0.29113528f),
                        _ => new(0.36856264f, 0.27630454f, -0.012566002f),
                    };
                    AssertVector(position, particle.Position);
                }

                if (age <= 1)
                {
                    output.WriteLine(FormattableString.Invariant(
                        $"cadence={cadence} step={step} slot={slot} age={age} frame={particle.FlipbookFrame} pos={Trace(particle.Position)} vel={Trace(particle.Velocity)} rot={particle.Rotation:R}"));
                }
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void HistoricalParticleVersionsReadAndSaveAsVersionTwo(int version)
    {
        var asset = new ParticleEffectAsset();
        asset.Load(JObject.Parse($$"""
            {
              "id": "9362ae40-4662-4088-b112-b986ad9fa1c8", "name": "Legacy sparks",
              "version": {{version}}, "schema_version": {{version}},
              "emitters": [{
                "max_particles": 8,
                "emission": { "rate_over_time": 0, "bursts": [{ "time": 0.24, "count_min": 1, "count_max": 3 }] },
                "simulation": { "simulation_space": "World", "gravity": { "x": 0, "y": -4, "z": 0 }, "gravity_scale": 0.5 },
                "renderer": { "render_mode": "Sprite", "blend_mode": "Additive", "flipbook": { "columns": 4, "frame_count": 4 } }
              }]
            }
            """));
        AssertHistoricalEmitter(asset);

        var saved = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, saved);
        Assert.Equal(2, (int)saved["version"]!);
        Assert.Equal(2, (int)saved["schema_version"]!);
        var reloaded = new ParticleEffectAsset();
        reloaded.Load(saved);
        AssertHistoricalEmitter(reloaded);
    }

    [Fact]
    public void MixedSpritesKeepTheirWorldPlacementSortAndAtlas()
    {
        ParticleRuntimeInstance runtime = CreateMixedRuntime(2);
        runtime.WorldMatrix = Matrix.CreateTranslation(1, 2, -3);
        Assert.Equal(4, runtime.Step(60));

        ParticleEmitterRuntime local = runtime.Emitters[0];
        ParticleEmitterRuntime world = runtime.Emitters[1];
        local.GetParticle(local.AliveParticleIndices[0]).Position = Vector3.Zero;
        local.GetParticle(local.AliveParticleIndices[1]).Position = new Vector3(0, 0, -2);
        world.GetParticle(world.AliveParticleIndices[0]).Position = new Vector3(0, 0, -9);
        world.GetParticle(world.AliveParticleIndices[1]).Position = new Vector3(0, 0, -3);
        ref Particle sprite = ref world.GetParticle(world.AliveParticleIndices[0]);
        sprite.FlipbookFrame = 2;
        sprite.FlipX = true;
        sprite.Alpha = 0.5f;

        var packets = new List<ParticleRenderPacket>(4);
        Assert.Equal(4, ParticleRenderPacketExtractor.Extract(runtime, Vector3.Zero, new Color(128, 255, 255, 255), packets));
        ParticleRenderPacketSorter.Sort(packets);

        Assert.Collection(packets,
            p => AssertPacket(p, 0, new Vector3(1, 2, -5), 30, ParticleRenderMode.Billboard, ParticleBlendMode.Alpha),
            p => AssertPacket(p, 0, new Vector3(1, 2, -3), 14, ParticleRenderMode.Billboard, ParticleBlendMode.Alpha),
            p => AssertPacket(p, 1, new Vector3(0, 0, -9), 81, ParticleRenderMode.Sprite, ParticleBlendMode.Additive),
            p => AssertPacket(p, 1, new Vector3(0, 0, -3), 9, ParticleRenderMode.Sprite, ParticleBlendMode.Additive));
        Assert.Equal(new Color(128, 255, 255, 127), packets[2].Color);
        ParticleRendererComponent.GetFlipbookTextureCoordinates(packets[2], out Vector2 topLeft, out Vector2 topRight, out Vector2 bottomRight, out Vector2 bottomLeft);
        Assert.Equal(new Vector2(0.75f, 0), topLeft);
        Assert.Equal(new Vector2(0.50f, 0), topRight);
        Assert.Equal(new Vector2(0.50f, 1), bottomRight);
        Assert.Equal(new Vector2(0.75f, 1), bottomLeft);
        output.WriteLine($"Mixed packets: {string.Join("; ", packets.Select(p => $"{p.EmitterIndex}:{p.DistanceToCameraSquared}:{p.RenderMode}:{p.BlendMode}"))}");
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SaturatedParticlesReportTheLegacyOrContactRenderBudget(bool contacts)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            const int capacity = 1024;
            const int cadence = 60;
            const int warmupSteps = 600;
            const int measuredSteps = 300;
            var host = GpuDeviceHost.Instance;
            var device = host.GraphicsDevice;
            using var renderer = new ParticleRendererComponent(host.Game);
            renderer.Initialize();
            using var target = new RenderTarget2D(device, 64, 64, false, SurfaceFormat.Color, DepthFormat.Depth24);
            var previousTargets = device.GetRenderTargets();
            var frame = new RenderFrame(Matrix.CreateLookAt(new Vector3(0, 0, 3), Vector3.Zero, Vector3.Up),
                Matrix.CreateOrthographic(2, 2, 0.1f, 10), new Vector3(0, 0, 3), new Rectangle(0, 0, 64, 64));
            using var model = contacts ? StaticModel.CreateFromPrimitive(new BoxPrimitive(1, 1, 1)) : null;
            var assets = new AssetContentManager();
            assets.Initialize(device);
            Guid modelId = Guid.NewGuid();
            using var modelHold = model == null ? null : assets.Register(modelId, model);
            if (model != null)
            {
                model.Meshes[0].Material = new LitDiffuseMaterial();
            }
            var runtime = contacts ? CreateContactRuntime(capacity / 2, modelId) : CreateMixedRuntime(capacity / 2);
            using var meshResources = contacts ? new ParticleMeshResources(runtime.Emitters[0].Definition, assets) : null;
            runtime.Emitters[0].MeshResources = meshResources;
            var packets = new List<ParticleRenderPacket>(capacity);
            var gameTime = new GameTime();
            var update = new Measurement();
            var extraction = new Measurement();
            var draw = new Measurement();
            int totalBorn = 0, totalDied = 0, totalDrawCalls = 0, totalTextureBinds = 0, visibleContactBirths = 0;
            int minAlive = capacity, maxAlive = 0, minDrawn = capacity, maxDrawn = 0;
            try
            {
                device.SetRenderTarget(target);
                _ = AllocationWindow.Start();
                RenderStep(measure: true);
                output.WriteLine($"Cold first step (resources already initialized): {update.Describe(1)} | {extraction.Describe(1)} | {draw.Describe(1)}");
                for (int step = 1; step < warmupSteps; step++)
                {
                    RenderStep(measure: false);
                }

                Assert.Equal(capacity, runtime.AliveCount);
                long rejectedBefore = runtime.RejectedSubEmitterBirthCount;
                update = extraction = draw = default;
                _ = AllocationWindow.Start();
                for (int step = 0; step < measuredSteps; step++)
                {
                    int born = RenderStep(measure: true);
                    totalBorn += born;
                    totalDied += runtime.Metrics.LastKilledCount;
                    totalDrawCalls += renderer.FrameDrawCallCount;
                    totalTextureBinds += renderer.FrameTextureBindCount;
                    minAlive = Math.Min(minAlive, runtime.AliveCount);
                    maxAlive = Math.Max(maxAlive, runtime.AliveCount);
                    minDrawn = Math.Min(minDrawn, renderer.FrameFlushedParticleCount);
                    maxDrawn = Math.Max(maxDrawn, renderer.FrameFlushedParticleCount);
                    if (contacts)
                    {
                        var children = runtime.Emitters[1];
                        foreach (int i in children.AliveParticleIndices)
                        {
                            ref Particle child = ref children.GetParticle(i);
                            if (child.AgeSteps == 0 && child.Position.Y == 0)
                            {
                                visibleContactBirths++;
                            }
                        }
                    }
                }

                output.WriteLine($"Stable {measuredSteps} steps at {cadence} Hz: update {update.Describe(measuredSteps)}; extract {extraction.Describe(measuredSteps)}; submit+flush {draw.Describe(measuredSteps)}");
                output.WriteLine($"Capacity={runtime.Metrics.Capacity}; alive={minAlive}..{maxAlive}; flushed={minDrawn}..{maxDrawn}; births={totalBorn}; deaths={totalDied}; draws={totalDrawCalls}; texture binds={totalTextureBinds}");
                output.WriteLine($"Element sizes (bytes): particle={Unsafe.SizeOf<Particle>()}; packet={Unsafe.SizeOf<ParticleRenderPacket>()}; vertex={Unsafe.SizeOf<VertexPositionColorTexture>()}; index={sizeof(int)}");
                Assert.Equal(capacity, runtime.Metrics.Capacity);
                Assert.Equal(capacity, maxAlive);
                Assert.Equal(minAlive, minDrawn);
                Assert.Equal(maxAlive, maxDrawn);
                if (contacts)
                {
                    output.WriteLine($"Contact children={visibleContactBirths}; rejected after warmup={runtime.RejectedSubEmitterBirthCount - rejectedBefore}; " +
                                     $"event buffer={3 * (capacity / 2)} x {Unsafe.SizeOf<ParticleEvent>()} bytes");
                    Assert.True(visibleContactBirths > 0);
                    Assert.True(runtime.RejectedSubEmitterBirthCount > rejectedBefore);
                }
                else
                {
                    Assert.Equal(capacity, minAlive);
                    Assert.Equal(5 * capacity, totalBorn);
                    Assert.Equal(totalBorn, totalDied);
                    Assert.Equal(2 * measuredSteps, totalDrawCalls);
                    Assert.Equal(2 * measuredSteps, totalTextureBinds);
                }
                Assert.Equal(0L, update.Bytes);
                Assert.Equal(0L, extraction.Bytes);
                Assert.Equal(0L, draw.Bytes);

                device.SetRenderTargets(previousTargets);
                var pixels = new Color[64 * 64];
                target.GetData(pixels);
                Assert.Contains(pixels, pixel => pixel.R != 0 || pixel.G != 0 || pixel.B != 0);
            }
            finally
            {
                device.SetRenderTargets(previousTargets);
                if (model != null)
                {
                    model.Meshes[0].VertexBuffer.Dispose();
                    model.Meshes[0].IndexBuffer.Dispose();
                }
            }

            int RenderStep(bool measure)
            {
                device.Clear(Color.Black);
                renderer.Update(gameTime);

                var before = measure ? Measurement.Read() : default;
                int born = runtime.Step(cadence);
                if (measure) update.Add(before);

                before = measure ? Measurement.Read() : default;
                ParticleRenderPacketExtractor.Extract(runtime, frame.CameraPosition, Color.White, packets);
                if (measure) extraction.Add(before);

                before = measure ? Measurement.Read() : default;
                renderer.Submit(packets);
                renderer.Flush(in frame);
                if (measure) draw.Add(before);
                return born;
            }
        });
    }

    [Fact]
    public void ReportDistanceSortCostForOrderedAndReversedQueues()
    {
        const int passes = 120;
        foreach (int count in new[] { 512, 1024, 2048 })
        {
            var packets = new List<ParticleRenderPacket>(count);
            var keys = new ParticleRenderPacketSorter.SortKey[count];
            foreach (bool reversed in new[] { false, true })
            {
                var elapsed = new Measurement();
                for (int pass = -20; pass < passes; pass++)
                {
                    packets.Clear();
                    for (int i = 0; i < count; i++)
                    {
                        packets.Add(new ParticleRenderPacket
                        {
                            SortMode = ParticleSortMode.Distance,
                            DistanceToCameraSquared = reversed ? i : count - i - 1,
                        });
                    }
                    var before = Measurement.Read();
                    ParticleRenderPacketSorter.Sort(packets, keys);
                    if (pass >= 0)
                    {
                        elapsed.Add(before);
                    }
                }

                Assert.Equal(count - 1, packets[0].DistanceToCameraSquared);
                Assert.Equal(0, packets[^1].DistanceToCameraSquared);
                Assert.Equal(0, elapsed.Bytes);
                output.WriteLine($"Sort {count} {(reversed ? "reversed" : "ordered")} keys: {elapsed.Describe(passes)}");
            }
        }
    }

    private static ParticleRuntimeInstance CreateContactRuntime(int capacity, Guid modelId)
    {
        Guid target = Guid.NewGuid();
        var source = new ParticleEmitterDefinition
        {
            EmitterId = Guid.NewGuid(), MaxParticles = capacity, Duration = 1,
            Modules = { new RateModule(), new GroundModule { Restitution = 0.65f, ContactLimit = 2 } },
        };
        source.GetOrAddModule<RateModule>().Rate = 6000;
        source.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        source.GetOrAddModule<ShapeModule>().Radius = 0.12f;
        source.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(1);
        source.FindModule<ParticleModule>().Speed = new FloatRange(0.1f, 0.3f);
        source.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(0.04f));
        source.SimulationSpace = ParticleSimulationSpace.World;
        source.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, -9.8f, 0) * 1;
        source.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        source.FindModule<DrawModule>().ModelAssetId = modelId;
        source.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
        source.SubEmitters.Add(new ParticleSubEmitterRule(ParticleEventKind.Birth, target, 8));
        source.SubEmitters.Add(new ParticleSubEmitterRule(ParticleEventKind.Contact, target, 8));
        var children = new ParticleEmitterDefinition { Modules = { new RateModule() }, EmitterId = target, MaxParticles = capacity, Duration = 1 };
        children.SimulationSpace = ParticleSimulationSpace.World;
        children.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
        children.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
        children.FindModule<DrawModule>().Layer = 1;
        children.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(0.03f));
        children.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.12f);
        var asset = new ParticleEffectAsset { Seed = Seed, Emitters = { source, children } };
        var runtime = new ParticleRuntimeInstance(asset) { WorldMatrix = Matrix.CreateTranslation(0, 0.35f, 0) };
        runtime.Play();
        return runtime;
    }

    private static void AssertHistoricalEmitter(ParticleEffectAsset asset)
    {
        ParticleEmitterDefinition emitter = Assert.Single(asset.Emitters);
        Assert.Equal(8, emitter.MaxParticles);
        ParticleBurst burst = Assert.Single(emitter.GetOrAddModule<BurstsModule>().Bursts);
        Assert.Equal(0.24f, burst.Time);
        Assert.Equal(1, burst.CountMin);
        Assert.Equal(3, burst.CountMax);
        Assert.Equal(ParticleSimulationSpace.World, emitter.SimulationSpace);
        Assert.Equal(new Vector3(0, -4, 0), new ParticleEmitterSettings(emitter).Gravity);
        Assert.Equal(0.5f, new ParticleEmitterSettings(emitter).GravityScale);
        Assert.Equal(ParticleRenderMode.Sprite, emitter.FindModule<DrawModule>().RenderMode);
        Assert.Equal(ParticleBlendMode.Additive, emitter.FindModule<DrawModule>().BlendMode);
        Assert.Equal(4, emitter.GetOrAddModule<FlipbookModule>().FrameCount);
    }

    private static void AssertPacket(ParticleRenderPacket packet, int emitter, Vector3 position, float distance,
        ParticleRenderMode mode, ParticleBlendMode blend)
    {
        Assert.Equal(emitter, packet.EmitterIndex);
        AssertVector(position, packet.Position);
        Assert.Equal(distance, packet.DistanceToCameraSquared);
        Assert.Equal(mode, packet.RenderMode);
        Assert.Equal(blend, packet.BlendMode);
    }

    private static void AssertVector(Vector3 expected, Vector3 actual)
        => Assert.InRange(Vector3.Distance(expected, actual), 0, GeometryTolerance);

    private static string Trace(Vector3 vector)
        => FormattableString.Invariant($"({vector.X:R},{vector.Y:R},{vector.Z:R})");

    private readonly record struct Birth(int Slot, int Frame, Vector3 Position, Vector3 Velocity, float Rotation);

    private static ParticleRuntimeInstance CreateMixedRuntime(int perEmitter)
    {
        var asset = new ParticleEffectAsset { Seed = Seed };
        for (int index = 0; index < 2; index++)
        {
            var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, MaxParticles = perEmitter, Duration = 1 };
            emitter.GetOrAddModule<RateModule>().Rate = 0;
            emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0, CountMin = perEmitter, CountMax = perEmitter });
            emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
            emitter.GetOrAddModule<ShapeModule>().Radius = 0.5f;
            emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(1);
            emitter.FindModule<ParticleModule>().Speed = new FloatRange(0.1f, 0.2f);
            emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.03f), new Vector2(0.06f));
            emitter.SimulationSpace = index == 0 ? ParticleSimulationSpace.Local : ParticleSimulationSpace.World;
            emitter.FindModule<DrawModule>().RenderMode = index == 0 ? ParticleRenderMode.Billboard : ParticleRenderMode.Sprite;
            emitter.FindModule<DrawModule>().BlendMode = index == 0 ? ParticleBlendMode.Alpha : ParticleBlendMode.Additive;
            emitter.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
            emitter.FindModule<DrawModule>().Layer = index;
            if (index == 1)
            {
                emitter.GetOrAddModule<FlipbookModule>().Columns = 4;
                emitter.GetOrAddModule<FlipbookModule>().FrameCount = 4;
                emitter.GetOrAddModule<FlipbookModule>().FramesPerSecond = 8;
                emitter.GetOrAddModule<FlipbookModule>().RandomStartFrame = true;
            }

            asset.Emitters.Add(emitter);
        }

        var runtime = new ParticleRuntimeInstance(asset, Seed);
        runtime.Play();
        return runtime;
    }

    private struct Measurement
    {
        public long Bytes;
        private long _ticks;

        public static (long Ticks, long Bytes) Read() => (Stopwatch.GetTimestamp(), GC.GetAllocatedBytesForCurrentThread());

        public void Add((long Ticks, long Bytes) before)
        {
            long after = Stopwatch.GetTimestamp();
            Bytes += GC.GetAllocatedBytesForCurrentThread() - before.Bytes;
            _ticks += after - before.Ticks;
        }

        public readonly string Describe(int steps)
            => FormattableString.Invariant($"{Bytes} B, {_ticks * 1000.0 / Stopwatch.Frequency / steps:F4} ms/step");
    }
}
