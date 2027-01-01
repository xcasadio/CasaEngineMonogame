using CasaEngine.EditorServices.Particles;
using System.Reflection;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

public sealed class ParticleMeshTests
{
    private static readonly Guid ModelId = Guid.Parse("9362ae40-4662-4088-b112-b986ad9fa1d0");

    [Fact]
    public void MeshAloneRequiresVersionThreeAndLegacyModeCanBeWrittenAsVersionTwo()
    {
        var source = new JObject();
        ParticleEffectAsset asset = CreateParticleAsset();
        ParticleEffectAssetJsonWriter.Save(asset, source);
        Assert.Equal(3, (int)source["version"]!);
        Assert.Equal(3, (int)source["schema_version"]!);
        var loaded = new ParticleEffectAsset();
        loaded.Load(source);
        Assert.Equal(ModelId, loaded.Emitters[0].FindModule<DrawModule>().ModelAssetId);
        Assert.Equal(ParticleRenderMode.Mesh, loaded.Emitters[0].FindModule<DrawModule>().RenderMode);
        Assert.Null(loaded.Emitters[0].GetOrAddModule<MeshRotationModule>().YawDegrees);

        source["version"] = 2;
        Assert.Contains("emitters[0].renderer", Assert.Throws<JsonSerializationException>(() => loaded.Load(source)).Message);
        loaded.Emitters.Clear();
        loaded.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        var legacy = new JObject();
        ParticleEffectAssetJsonWriter.Save(loaded, legacy);
        Assert.Equal(2, (int)legacy["version"]!);
        Assert.Equal(2, (int)legacy["schema_version"]!);
        Assert.Null(legacy["emitters"]![0]!["renderer"]!["model_asset_id"]);
    }

    [Theory]
    [InlineData("flipbook")]
    [InlineData("mirroring")]
    [InlineData("multiply")]
    [InlineData("depth write")]
    [InlineData("quad texture")]
    [InlineData("model_asset_id")]
    public void IncompatibleQuadOptionsAreRefusedOnRead(string option)
    {
        var asset = CreateParticleAsset();
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        switch (option)
        {
            case "flipbook": emitter.GetOrAddModule<FlipbookModule>().Columns = 2; break;
            case "mirroring": emitter.GetOrAddModule<FlipModule>().XProbability = 0.5f; break;
            case "multiply": emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Multiply; break;
            case "depth write": emitter.FindModule<DrawModule>().DepthWrite = true; break;
            case "quad texture": emitter.FindModule<DrawModule>().TextureAssetId = ModelId; break;
            case "model_asset_id": emitter.FindModule<DrawModule>().ModelAssetId = Guid.Empty; break;
        }
        Assert.Contains(option switch
        {
            "multiply" => "Alpha, Additive or Subtractive",
            "depth write" => "read-only depth",
            "model_asset_id" => "requires a static model asset",
            _ => option,
        },
            Assert.Single(asset.Validate()), StringComparison.OrdinalIgnoreCase);
        var document = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, document);
        Assert.Contains("emitters[0].renderer", Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(document)).Message);
    }

    [GpuFact]
    public void TwoEffectElementsUseTheCataloguedModelAndDetachWithReproducibleYaw()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = new WorldVideoHarness(null, GpuDeviceHost.Instance.GraphicsDevice);
            using var texture = CreateTexture(GpuDeviceHost.Instance.GraphicsDevice);
            StaticModel model = CreateModel(texture);
            var loader = new ModelLoader(model);
            ConfigureCatalog(harness.Manager, loader);
            var particles = CreateParticleAsset();
            particles.Emitters[0].GetOrAddModule<MeshRotationModule>().YawDegrees = new DiscreteFloatRange(-90f, 30f, 7);
            particles.Emitters[0].FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
            Guid particleId = Guid.NewGuid();
            using var particleHandle = harness.Manager.Register(particleId, particles);
            var effect = new VisualEffectAsset { DurationSeconds = 3, Seed = 12345 };
            foreach (float x in new[] { -1f, 1f })
            {
                effect.Elements.Add(new VisualEffectParticlesElement
                {
                    ParticleAssetId = particleId,
                    Anchor = new EffectAnchorData { Position = new Vector3(x, 0f, 0f) },
                });
            }
            var document = new JObject();
            VisualEffectAssetJsonWriter.Save(effect, document);
            var loaded = new VisualEffectAsset();
            loaded.Load(document);

            var director = harness.World.RuntimeSystems.CreateCutsceneDirector(60);
            var first = PlayOnce();
            Assert.NotEqual(first[0].MeshOrientation, first[1].MeshOrientation);
            Assert.Equal(first, PlayOnce());
            Assert.Equal(1, loader.Loads);
            DisposeGeometry(model);

            ParticleRenderPacket[] PlayOnce()
            {
                int id = director.PlayEffect(loaded);
                Assert.True(id > 0, director.LastEffectFailure);
                try
                {
                    director.Step();
                    var result = new List<ParticleRenderPacket>();
                    foreach (var entity in harness.World.Entities)
                    {
                        if (entity.ToBeRemoved || entity.RootComponent is not ParticleSystemComponent component)
                        {
                            continue;
                        }
                        var runtime = component.RuntimeInstance;
                        var scratch = new List<ParticleRenderPacket>();
                        Assert.Equal(1, ParticleRenderPacketExtractor.Extract(runtime, Vector3.Up, Color.White, scratch));
                        ParticleRenderPacket before = scratch[0];
                        runtime.WorldMatrix = Matrix.CreateRotationX(1f) * Matrix.CreateTranslation(9f, 9f, 9f);
                        runtime.Step(60);
                        Assert.Equal(1, ParticleRenderPacketExtractor.Extract(runtime, Vector3.Right, Color.White, scratch));
                        Assert.Equal(before.Position, scratch[0].Position);
                        Assert.Equal(before.MeshOrientation, scratch[0].MeshOrientation);
                        Assert.Equal(Vector3.Up, Vector3.Transform(Vector3.Up, before.MeshOrientation));
                        Assert.Same(model.Meshes[0].VertexBuffer, before.MeshResources.Parts[0].Mesh.VertexBuffer);
                        before.MeshResources = null;
                        result.Add(before);
                    }
                    Assert.Equal(2, result.Count);
                    Assert.Equal(new[] { -1f, 1f }, result.Select(packet => packet.Position.X));
                    return result.ToArray();
                }
                finally
                {
                    director.StopEffect(id);
                }
            }
        });
    }

    [GpuFact]
    public void LocalMeshFollowsTheEmitterAndItsOrientedBoundsUseTheUniformScale()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var assets = new AssetContentManager();
            assets.Initialize(device);
            var model = CreateModel(null);
            ConfigureCatalog(assets, new ModelLoader(model));
            var asset = CreateParticleAsset();
            var definition = asset.Emitters[0];
            definition.SimulationSpace = ParticleSimulationSpace.Local;
            definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(2f, 10f));
            var runtime = new ParticleRuntimeInstance(asset);
            using var resources = new ParticleMeshResources(definition, assets);
            runtime.Emitters[0].MeshResources = resources;
            Assert.Equal(1, runtime.Emit(1));
            var packets = new List<ParticleRenderPacket>();
            ParticleRenderPacketExtractor.Extract(runtime, Vector3.Up, Color.White, packets);
            ParticleRenderPacket first = packets[0];
            runtime.WorldMatrix = Matrix.CreateScale(3f, 2f, 4f) * Matrix.CreateRotationZ(MathHelper.PiOver2)
                * Matrix.CreateTranslation(3f, 2f, 1f);
            runtime.UpdateBounds();
            ParticleRenderPacketExtractor.Extract(runtime, Vector3.Up, Color.White, packets);
            ParticleRenderPacket second = packets[0];
            Assert.NotEqual(first.MeshOrientation, second.MeshOrientation);
            AssertVector(Vector3.Left, Vector3.Transform(Vector3.Up, second.MeshOrientation));
            Assert.Equal(new Vector3(3f, 2f, 1f), second.Position);
            AssertVector(new Vector3(0f, 2f, 2f), runtime.Bounds.Max - runtime.Bounds.Min);
            runtime.CameraOffsetOverride = -1f;
            runtime.UpdateBounds();
            AssertVector(new Vector3(2f, 4f, 4f), runtime.Bounds.Max - runtime.Bounds.Min);
            AssertKeptBoundsAreTheLivingOnes(runtime);

            definition.FindModule<DrawModule>().ModelAssetId = Guid.NewGuid();
            var error = Assert.Single(ParticlePreviewResources.Check(asset, assets));
            Assert.Contains(definition.Name, error);
            Assert.Contains(definition.FindModule<DrawModule>().ModelAssetId.ToString(), error);
            runtime.Emitters[0].MeshResources = null;
            Assert.Contains(definition.Name,
                Assert.Throws<InvalidOperationException>(() => ParticleRenderPacketExtractor.Extract(runtime, Vector3.Up, Color.White, packets)).Message);
            DisposeGeometry(model);
        });
    }

    [GpuTheory]
    [InlineData(ParticleSimulationSpace.Local)]
    [InlineData(ParticleSimulationSpace.World)]
    public void AModelThatTurns_IsExtractedWithItsRotation_AndItsBoundsHoldEveryOrientation(ParticleSimulationSpace space)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = new AssetContentManager();
            assets.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
            var model = CreateModel(null);
            ConfigureCatalog(assets, new ModelLoader(model));
            var asset = CreateParticleAsset();
            var definition = asset.Emitters[0];
            definition.SimulationSpace = space;
            definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(4f));
            definition.GetOrAddModule<MeshRotationModule>().AngularVelocity = Vector3Range.Constant(new Vector3(0f, 0f, 90f));
            var runtime = new ParticleRuntimeInstance(asset) { WorldMatrix = Matrix.CreateTranslation(3f, 2f, 1f) };
            using var resources = new ParticleMeshResources(definition, assets);
            runtime.Emitters[0].MeshResources = resources;
            Assert.Equal(1, runtime.Emit(1));
            for (int step = 0; step < 30; step++)
            {
                runtime.Emitters[0].Step(30);
            }
            var packets = new List<ParticleRenderPacket>();
            ParticleRenderPacketExtractor.Extract(runtime, Vector3.Up, Color.White, packets);
            AssertVector(Vector3.Left, Vector3.Transform(Vector3.Up, packets[0].MeshOrientation));

            // The corner (0.5, 0, 0.5) of the model, 4 times larger, in any direction.
            runtime.UpdateBounds();
            var extent = new Vector3(MathF.Sqrt(0.5f) * 4f);
            AssertVector(new Vector3(3f, 2f, 1f) - extent, runtime.Bounds.Min);
            AssertVector(new Vector3(3f, 2f, 1f) + extent, runtime.Bounds.Max);
            if (space == ParticleSimulationSpace.Local)
            {
                AssertKeptBoundsAreTheLivingOnes(runtime);
            }

            DisposeGeometry(model);
        });
    }

    // ADR-0460: the size a model is born with is that of its curve, in the packet and in the box.
    [GpuFact]
    public void AModelIsBornWithTheSizeOfItsCurve()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = new AssetContentManager();
            assets.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
            var model = CreateModel(null);
            ConfigureCatalog(assets, new ModelLoader(model));
            var asset = CreateParticleAsset();
            var definition = asset.Emitters[0];
            definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(4f));
            definition.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(0.5f);
            var runtime = new ParticleRuntimeInstance(asset);
            using var resources = new ParticleMeshResources(definition, assets);
            runtime.Emitters[0].MeshResources = resources;
            Assert.Equal(1, runtime.Emit(1));
            var packets = new List<ParticleRenderPacket>();
            ParticleRenderPacketExtractor.Extract(runtime, Vector3.Up, Color.White, packets);
            Assert.Equal(2f, Assert.Single(packets).Size.X);
            AssertVector((resources.ModelBounds.Max - resources.ModelBounds.Min) * 2f, runtime.Bounds.Max - runtime.Bounds.Min);
            DisposeGeometry(model);
        });
    }

    // ADR-0378: the models kept from a step are measured where the root carries them, even without a volume.
    private static void AssertKeptBoundsAreTheLivingOnes(ParticleRuntimeInstance runtime)
    {
        var kept = new ParticleRenderSnapshot(runtime);
        kept.Capture(runtime);
        foreach (Vector3 scale in new[] { Vector3.One, Vector3.Zero, new Vector3(0f, 1f, 1f), new Vector3(-2f, 1f, 3f) })
        {
            runtime.WorldMatrix = Matrix.CreateScale(scale) * Matrix.CreateRotationZ(0.5f) * Matrix.CreateTranslation(100f, 20f, 3f);
            runtime.UpdateBounds();
            BoundingBox measured = BoundingBoxHelper.Create();
            kept.ExpandByLocalSpace(ref measured, runtime, runtime.WorldMatrix);
            Assert.True(runtime.HasBounds && !measured.ContainsNaN());
            Assert.Equal(runtime.Bounds, measured);
        }
    }

    // Objects drawn in turn, with other vertices, indices and states bound in between, as among the meshes and sprites of a view.
    [GpuFact]
    public void ObjectsOfQuadsAndMeshesDrawnInTurn_GiveTheImageOfOneFlush()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            var device = host.GraphicsDevice;
            var assets = new AssetContentManager();
            assets.Initialize(device);
            using var texture = CreateTexture(device);
            using var renderer = new ParticleRendererComponent(host.Game);
            renderer.Initialize();
            var model = CreateModel(texture);
            ConfigureCatalog(assets, new ModelLoader(model));
            using var resources = new ParticleMeshResources(CreateParticleAsset().Emitters[0], assets);
            using var target = new RenderTarget2D(device, 32, 32, false, SurfaceFormat.Color, DepthFormat.Depth24,
                0, RenderTargetUsage.PreserveContents);
            using var indexSentinel = new IndexBuffer(device, IndexElementSize.SixteenBits, 3, BufferUsage.WriteOnly);
            using var vertexSentinel = new VertexBuffer(device, VertexPosition.VertexDeclaration, 3, BufferUsage.WriteOnly);
            var frame = new RenderFrame(Matrix.CreateLookAt(new Vector3(0f, 3f, 0f), Vector3.Zero, Vector3.Forward),
                Matrix.CreateOrthographic(2f, 2f, 0.1f, 10), new Vector3(0f, 3f, 0f), new Rectangle(0, 0, 32, 32));
            var previousTargets = device.GetRenderTargets();
            try
            {
                Color[] flushed = Draw(inTurn: false);
                Assert.True(flushed.Distinct().Count() > 4, "the objects are seen");
                Assert.Equal(flushed, Draw(inTurn: true));
            }
            finally
            {
                device.SetRenderTargets(previousTargets);
                device.SetVertexBuffer(null);
                device.Indices = null;
                DisposeGeometry(model);
            }

            Color[] Draw(bool inTurn)
            {
                device.SetRenderTarget(target);
                device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(10, 20, 30), 1f, 0);
                Submit(-0.4f, At(Quad(new Color(0, 0, 127, 127), 0), 0.3f), Mesh(-0.3f), At(Quad(new Color(60, 0, 0, 60), 2), 0.1f));
                Submit(-0.2f, Mesh(0.2f));
                Submit(0f, At(Quad(new Color(0, 90, 0, 90), 0), -0.5f), At(Quad(new Color(90, 90, 0, 90), 0), 0.6f));
                if (inTurn)
                {
                    int count = renderer.PrepareGroups(in frame, null);
                    Assert.Equal(3, count);
                    for (int end = 1; end < count; end++)
                    {
                        renderer.DrawGroups(in frame, null, end);
                        device.SetVertexBuffer(vertexSentinel);
                        device.Indices = indexSentinel;
                        device.BlendState = BlendState.Opaque;
                        device.DepthStencilState = DepthStencilState.Default;
                        device.RasterizerState = RasterizerState.CullClockwise;
                        device.SamplerStates[0] = SamplerState.PointWrap;
                    }
                }

                renderer.Flush(in frame);
                device.SetRenderTarget(null);
                var pixels = new Color[32 * 32];
                target.GetData(pixels);
                return pixels;
            }

            void Submit(float height, params ParticleRenderPacket[] packets)
            {
                using (renderer.OpenGroup(0))
                {
                    foreach (ParticleRenderPacket packet in packets)
                    {
                        ParticleRenderPacket placed = packet;
                        placed.Position.Y = height;
                        renderer.Submit(in placed);
                    }
                }
            }

            ParticleRenderPacket Mesh(float x) => new()
            {
                RenderMode = ParticleRenderMode.Mesh, MeshResources = resources, MeshOrientation = Quaternion.Identity, Layer = 1,
                Position = new Vector3(x, 0f, 0f), Color = Color.White, Alpha = 1f, Size = Vector2.One, DepthTest = true,
            };

            static ParticleRenderPacket At(ParticleRenderPacket packet, float x)
            {
                packet.Position = new Vector3(x, 0f, 0f);
                packet.Size = new Vector2(0.7f);
                return packet;
            }
        });
    }

    [GpuFact]
    public void MixedQueueDrawsInOrderWithColorTextureDepthAndNoSteadyAllocations()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            var device = host.GraphicsDevice;
            var assets = new AssetContentManager();
            assets.Initialize(device);
            using var texture = CreateTexture(device);
            using var renderer = new ParticleRendererComponent(host.Game);
            renderer.Initialize();
            var model = CreateModel(texture);
            ConfigureCatalog(assets, new ModelLoader(model));
            var definition = CreateParticleAsset().Emitters[0];
            using var resources = new ParticleMeshResources(definition, assets);
            using var target = new RenderTarget2D(device, 32, 32, false, SurfaceFormat.Color, DepthFormat.Depth24,
                0, RenderTargetUsage.PreserveContents);
            using var indexSentinel = new IndexBuffer(device, IndexElementSize.SixteenBits, 3, BufferUsage.WriteOnly);
            var view = Matrix.CreateLookAt(new Vector3(0f, 3f, 0f), Vector3.Zero, Vector3.Forward);
            var frame = new RenderFrame(view, Matrix.CreateOrthographic(2f, 2f, 0.1f, 10),
                new Vector3(0f, 3f, 0f), new Rectangle(0, 0, 32, 32));
            var packets = new[]
            {
                Quad(new Color(0, 0, 127, 127), 2),
                new ParticleRenderPacket
                {
                    RenderMode = ParticleRenderMode.Mesh, MeshResources = resources, MeshOrientation = Quaternion.Identity,
                    Layer = 1, Color = Color.White, Alpha = 1f, Size = Vector2.One, DepthTest = true,
                },
                Quad(Color.Red, 0),
            };
            ParticleRenderPacket occluder = Quad(Color.Black, 0);
            occluder.Position = Vector3.Up;
            occluder.DepthTest = true;
            occluder.DepthWrite = true;
            var occluders = new[] { occluder };
            var previousTargets = device.GetRenderTargets();
            var previousBlend = device.BlendState;
            var previousDepth = device.DepthStencilState;
            var previousRasterizer = device.RasterizerState;
            var previousSampler = device.SamplerStates[0];
            var previousTexture = device.Textures[0];
            var previousIndexBuffer = device.Indices;
            var gameTime = new GameTime();
            try
            {
                device.SetRenderTarget(target);
                Draw();
                Assert.Equal(3, renderer.FrameDrawCallCount);
                Assert.Equal(3, renderer.FrameTextureBindCount);
                Color covered = ReadCenter();
                Assert.InRange(covered.G, 62, 66);
                Assert.Equal(0, covered.R);
                Assert.InRange(covered.B, 126, 128);

                device.SetRenderTarget(target);
                AssertNoSteadyAllocations();
                Draw(occluded: true);
                Color hidden = ReadCenter();
                Assert.Equal(0, hidden.G);
                Assert.InRange(hidden.R, 127, 129);

                device.SetRenderTarget(target);
                ((LitDiffuseMaterial)model.Meshes[0].Material).BasColor = null;
                Draw();
                Assert.Equal(2, renderer.FrameTextureBindCount);
                Color untextured = ReadCenter();
                Assert.True(untextured.G is >= 127 and <= 129, $"Untextured center: {untextured}");

                device.SetRenderTarget(target);
                AssertNoSteadyAllocations();
            }
            finally
            {
                device.SetRenderTargets(previousTargets);
                device.BlendState = previousBlend;
                device.DepthStencilState = previousDepth;
                device.RasterizerState = previousRasterizer;
                device.SamplerStates[0] = previousSampler;
                device.Textures[0] = previousTexture;
                device.Indices = previousIndexBuffer;
                DisposeGeometry(model);
            }

            void AssertNoSteadyAllocations()
            {
                for (int i = 0; i < 30; i++) Draw();
                long before = AllocationWindow.Start();
                for (int i = 0; i < 60; i++) Draw();
                Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
            }

            void Draw(bool occluded = false)
            {
                device.Clear(Color.Black);
                device.BlendState = BlendState.NonPremultiplied;
                device.DepthStencilState = DepthStencilState.None;
                device.RasterizerState = RasterizerState.CullClockwise;
                device.SamplerStates[0] = SamplerState.PointWrap;
                device.Textures[0] = texture;
                device.Indices = indexSentinel;
                if (occluded)
                {
                    renderer.Update(gameTime);
                    renderer.Submit(occluders);
                    renderer.Flush(in frame);
                }
                renderer.Update(gameTime);
                renderer.Submit(packets);
                renderer.Flush(in frame);
            }

            Color ReadCenter()
            {
                Assert.Same(BlendState.NonPremultiplied, device.BlendState);
                Assert.Same(DepthStencilState.None, device.DepthStencilState);
                Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
                Assert.Same(SamplerState.PointWrap, device.SamplerStates[0]);
                Assert.Same(texture, device.Textures[0]);
                Assert.Same(indexSentinel, device.Indices);
                device.SetRenderTarget(null);
                var pixels = new Color[32 * 32];
                target.GetData(pixels);
                return pixels[16 * 32 + 16];
            }
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeshEndsWithEmptyBindingsAndInterruptsMatchingQuadBatches(bool betweenMatchingQuads)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            var device = host.GraphicsDevice;
            var assets = new AssetContentManager();
            assets.Initialize(device);
            using var renderer = new ParticleRendererComponent(host.Game);
            renderer.Initialize();
            var model = CreateModel(null);
            ConfigureCatalog(assets, new ModelLoader(model));
            using var resources = new ParticleMeshResources(CreateParticleAsset().Emitters[0], assets);
            using var target = new RenderTarget2D(device, 32, 32, false, SurfaceFormat.Color, DepthFormat.Depth24);
            var eye = new Vector3(0f, 3f, 0f);
            var frame = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Forward),
                Matrix.CreateOrthographic(2f, 2f, 0.1f, 10f), eye, new Rectangle(0, 0, 32, 32));
            var mesh = new ParticleRenderPacket
            {
                RenderMode = ParticleRenderMode.Mesh, MeshResources = resources, MeshOrientation = Quaternion.Identity,
                Color = Color.White, Alpha = 1f, Size = Vector2.One, DepthTest = true,
            };
            var before = Quad(Color.Red, 0);
            var after = Quad(new Color(0, 0, 127, 127), 0);
            before.DepthTest = betweenMatchingQuads;
            after.DepthTest = true;
            var previousTargets = device.GetRenderTargets();
            try
            {
                device.SetRenderTarget(target);
                device.Clear(Color.Black);
                renderer.Submit(before);
                renderer.Submit(mesh);
                if (betweenMatchingQuads)
                {
                    renderer.Submit(after);
                }

                renderer.Flush(in frame);

                Assert.Equal(betweenMatchingQuads ? 3 : 2, renderer.FrameDrawCallCount);
                Assert.Null(GpuDeviceHost.BoundVertexBuffer(device));
                device.SetRenderTargets(previousTargets);
                var pixels = new Color[32 * 32];
                target.GetData(pixels);
                Color center = pixels[16 * 32 + 16];
                Assert.Equal(0, center.R);
                Assert.InRange(center.G, betweenMatchingQuads ? 127 : 254, betweenMatchingQuads ? 129 : 255);
                Assert.Equal(betweenMatchingQuads ? 127 : 0, center.B);
            }
            finally
            {
                device.SetVertexBuffer(null);
                device.SetRenderTargets(previousTargets);
                DisposeGeometry(model);
            }
        });
    }

    [GpuFact]
    public void AMeshWhoseIndicesLeaveItsBuffersIsRefused()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = new AssetContentManager();
            assets.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
            var model = CreateModel(null);
            // What StaticModelMesh.Load records for a file whose indices or ranges leave its buffers.
            typeof(StaticModelMesh).GetProperty("HasValidRanges", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(model.Meshes[0], false);
            ConfigureCatalog(assets, new ModelLoader(model));
            var emitter = CreateParticleAsset().Emitters[0];
            try
            {
                var error = Assert.Throws<InvalidOperationException>(() => new ParticleMeshResources(emitter, assets));
                Assert.Contains("leaves its buffers", error.Message);
            }
            finally
            {
                DisposeGeometry(model);
            }
        });
    }

    private static ParticleRenderPacket Quad(Color color, int layer) => new()
    {
        Size = new Vector2(1.5f), Color = color, Layer = layer, FlipbookColumns = 1, FlipbookRows = 1,
    };

    private static ParticleEffectAsset CreateParticleAsset()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Trail Strip", MaxParticles = 1, Looping = false };
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0f);
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { CountMin = 1, CountMax = 1 });
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        emitter.FindModule<DrawModule>().ModelAssetId = ModelId;
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static StaticModel CreateModel(Texture2D texture)
    {
        var mesh = new StaticModelMesh
        {
            Material = new LitDiffuseMaterial { BasColor = texture, RasterizerState = RasterizerState.CullNone, DiffuseColor = Color.White },
        };
        mesh.SetData(
        [
            new VertexPositionNormalTexture(new Vector3(-0.5f, 0f, -0.5f), Vector3.Up, Vector2.Zero),
            new VertexPositionNormalTexture(new Vector3(0.5f, 0f, -0.5f), Vector3.Up, Vector2.UnitX),
            new VertexPositionNormalTexture(new Vector3(0.4f, 0f, 0.5f), Vector3.Up, Vector2.One),
            new VertexPositionNormalTexture(new Vector3(-0.5f, 0f, 0.3f), Vector3.Up, Vector2.UnitY),
        ], [0, 1, 2, 0, 2, 3]);
        mesh.SetColors([Color.Lime, Color.Lime, Color.Lime, Color.Lime]);
        var model = new StaticModel { RootNode = new StaticModelNode() };
        model.RootNode.Children.Add(new StaticModelNode { MeshIndex = 0 });
        model.Meshes.Add(mesh);
        return model;
    }

    private static void ConfigureCatalog(AssetContentManager assets, ModelLoader loader)
    {
        var info = new AssetInfo(ModelId) { Name = "Trail strip", FileName = "strip.staticModel" };
        assets.RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => id == ModelId ? info : null);
        assets.RegisterAssetLoader(typeof(StaticModel), loader);
    }

    private static void DisposeGeometry(StaticModel model)
    {
        model.Meshes[0].VertexBuffer?.Dispose();
        model.Meshes[0].IndexBuffer?.Dispose();
    }

    private static Texture2D CreateTexture(GraphicsDevice device)
    {
        var texture = new Texture2D(device, 1, 1);
        texture.SetData(new[] { new Color(255, 128, 255) });
        return texture;
    }

    private static void AssertVector(Vector3 expected, Vector3 actual)
        => Assert.InRange(Vector3.Distance(expected, actual), 0f, 1e-5f);

    private sealed class ModelLoader(StaticModel model) : IAssetLoader
    {
        public int Loads { get; private set; }
        public bool IsFileSupported(string fileName) => true;
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            Loads++;
            return model;
        }
    }
}
