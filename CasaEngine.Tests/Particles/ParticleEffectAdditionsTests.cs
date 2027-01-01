using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The additions of ADR-0351 P9 to the particles: a seed, random flips, a camera offset, playback driven by the owner.</summary>
public class ParticleEffectAdditionsTests
{
    [Fact]
    public void Seed_SameSeedGivesTheSameParticles_AnotherSeedDoesNot()
    {
        List<Vector3> first = Run(seed: 11u, flipX: 0.0f);
        List<Vector3> second = Run(seed: 11u, flipX: 0.0f);
        List<Vector3> other = Run(seed: 12u, flipX: 0.0f);

        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void Seed_OfTheAsset_IsTheSeedOfTheComponentRuntime()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 0.0f);
        asset.Seed = 4242u;
        ParticleSystemComponent component = CreateAttachedComponent();

        component.SetParticleEffectAsset(asset);
        component.Emit(6);

        var expected = new ParticleRuntimeInstance(asset, 4242u);
        expected.Emit(6);
        for (int index = 0; index < 6; index++)
        {
            Assert.Equal(
                expected.Emitters[0].Particles[expected.Emitters[0].AliveParticleIndices[index]].Position,
                component.RuntimeInstance!.Emitters[0].Particles[component.RuntimeInstance.Emitters[0].AliveParticleIndices[index]].Position);
        }
    }

    [Fact]
    public void Flip_ProbabilityZero_NeverFlips_AndKeepsTheRandomSequence()
    {
        ParticleEffectAsset withFlipModule = CreateAsset(flipX: 0.0f);
        ParticleEffectAsset withoutFlipModule = CreateAsset(flipX: 0.0f);
        withoutFlipModule.Emitters[0].Modules.RemoveAll(static module => module is FlipModule);
        var first = new ParticleRuntimeInstance(withFlipModule, 3u);
        var second = new ParticleRuntimeInstance(withoutFlipModule, 3u);

        first.Emit(20);
        second.Emit(20);

        for (int index = 0; index < 20; index++)
        {
            Particle a = first.Emitters[0].Particles[first.Emitters[0].AliveParticleIndices[index]];
            Particle b = second.Emitters[0].Particles[second.Emitters[0].AliveParticleIndices[index]];
            Assert.False(a.FlipX);
            Assert.False(a.FlipY);
            Assert.Equal(a.Position, b.Position);
            Assert.Equal(a.Lifetime, b.Lifetime);
        }
    }

    [Fact]
    public void Flip_ProbabilityOne_AlwaysFlips()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 1.0f);
        asset.Emitters[0].GetOrAddModule<FlipModule>().YProbability = 1.0f;
        var instance = new ParticleRuntimeInstance(asset, 9u);

        instance.Emit(50);

        ParticleEmitterRuntime emitter = instance.Emitters[0];
        for (int index = 0; index < 50; index++)
        {
            Particle particle = emitter.Particles[emitter.AliveParticleIndices[index]];
            Assert.True(particle.FlipX);
            Assert.True(particle.FlipY);
        }
    }

    [Fact]
    public void Flip_HalfProbability_FlipsSomeAndNotAll_AndOnlyTheAxisAsked()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 0.5f);
        var instance = new ParticleRuntimeInstance(asset, 21u);

        instance.Emit(200);

        ParticleEmitterRuntime emitter = instance.Emitters[0];
        int flipped = 0;
        for (int index = 0; index < 200; index++)
        {
            Particle particle = emitter.Particles[emitter.AliveParticleIndices[index]];
            Assert.False(particle.FlipY);
            if (particle.FlipX)
            {
                flipped++;
            }
        }

        Assert.InRange(flipped, 60, 140);
    }

    [Fact]
    public void Flip_ReachesThePacketAndMirrorsTheTextureCoordinates()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 1.0f);
        var instance = new ParticleRuntimeInstance(asset, 9u);
        instance.Emit(1);
        var packets = new List<ParticleRenderPacket>();

        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);

        Assert.True(packets[0].FlipX);
        Assert.False(packets[0].FlipY);

        ParticleRenderPacket plain = packets[0];
        plain.FlipX = false;
        ParticleRendererComponent.GetFlipbookTextureCoordinates(plain, out Vector2 plainTopLeft, out Vector2 plainTopRight, out Vector2 plainBottomRight, out Vector2 plainBottomLeft);
        ParticleRendererComponent.GetFlipbookTextureCoordinates(packets[0], out Vector2 topLeft, out Vector2 topRight, out Vector2 bottomRight, out Vector2 bottomLeft);

        Assert.Equal(plainTopRight, topLeft);
        Assert.Equal(plainTopLeft, topRight);
        Assert.Equal(plainBottomLeft, bottomRight);
        Assert.Equal(plainBottomRight, bottomLeft);

        ParticleRenderPacket flippedY = plain;
        flippedY.FlipY = true;
        ParticleRendererComponent.GetFlipbookTextureCoordinates(flippedY, out topLeft, out topRight, out bottomRight, out bottomLeft);
        Assert.Equal(plainBottomLeft, topLeft);
        Assert.Equal(plainTopLeft, bottomLeft);
    }

    [Fact]
    public void CameraOffset_MovesTheDrawnPositionTowardTheEye_OnTheSameLine()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 0.0f);
        asset.Emitters[0].FindModule<DrawModule>().CameraOffset = 0.5f;
        var instance = new ParticleRuntimeInstance(asset);
        instance.Emit(1);
        PlaceFirstParticle(instance, new Vector3(0.0f, 0.0f, 10.0f));
        var packets = new List<ParticleRenderPacket>();

        ParticleRenderPacketExtractor.Extract(instance, new Vector3(0.0f, 0.0f, 0.0f), Color.White, packets);

        Assert.Equal(new Vector3(0.0f, 0.0f, 9.5f), packets[0].Position);
        // The sort distance still comes from the particle itself.
        Assert.Equal(100.0f, packets[0].DistanceToCameraSquared);

        PlaceFirstParticle(instance, new Vector3(3.0f, 4.0f, 0.0f));
        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);
        Assert.Equal(new Vector3(2.7f, 3.6f, 0.0f), packets[0].Position);
    }

    [Fact]
    public void CameraOffset_ZeroLeavesThePositionAlone_AndNegativeMovesAway()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 0.0f);
        var instance = new ParticleRuntimeInstance(asset);
        instance.Emit(1);
        PlaceFirstParticle(instance, new Vector3(0.0f, 0.0f, 10.0f));
        var packets = new List<ParticleRenderPacket>();

        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);
        Assert.Equal(new Vector3(0.0f, 0.0f, 10.0f), packets[0].Position);

        asset.Emitters[0].FindModule<DrawModule>().CameraOffset = -2.0f;
        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);
        Assert.Equal(new Vector3(0.0f, 0.0f, 12.0f), packets[0].Position);
    }

    [Fact]
    public void Extract_LocalSpace_DrawsTheWorldPosition_AndOffsetsAndSortsFromIt()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 0.0f);
        asset.Emitters[0].SimulationSpace = ParticleSimulationSpace.Local;
        asset.Emitters[0].FindModule<DrawModule>().CameraOffset = 1.0f;
        var instance = new ParticleRuntimeInstance(asset) { WorldMatrix = Matrix.CreateTranslation(0.0f, 0.0f, 20.0f) };
        instance.Emit(1);
        PlaceFirstParticle(instance, new Vector3(0.0f, 0.0f, 5.0f));
        var packets = new List<ParticleRenderPacket>();

        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);

        // The particle is at z = 25 in the world: 1 unit toward the eye puts it at 24, and the sort distance is measured to 25.
        Assert.Equal(new Vector3(0.0f, 0.0f, 24.0f), packets[0].Position);
        Assert.Equal(625.0f, packets[0].DistanceToCameraSquared);
    }

    [Fact]
    public void Extract_WorldSpace_IgnoresTheWorldMatrixOfTheInstance()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 0.0f);
        asset.Emitters[0].SimulationSpace = ParticleSimulationSpace.World;
        var instance = new ParticleRuntimeInstance(asset) { WorldMatrix = Matrix.CreateTranslation(0.0f, 0.0f, 20.0f) };
        instance.Emit(1);
        PlaceFirstParticle(instance, new Vector3(0.0f, 0.0f, 5.0f));
        var packets = new List<ParticleRenderPacket>();

        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);

        Assert.Equal(new Vector3(0.0f, 0.0f, 5.0f), packets[0].Position);
        Assert.Equal(25.0f, packets[0].DistanceToCameraSquared);
    }

    [Fact]
    public void CameraOffsetOverride_ReplacesTheOffsetOfTheAsset()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 0.0f);
        asset.Emitters[0].FindModule<DrawModule>().CameraOffset = 0.5f;
        var instance = new ParticleRuntimeInstance(asset) { CameraOffsetOverride = 2.0f };
        instance.Emit(1);
        PlaceFirstParticle(instance, new Vector3(0.0f, 0.0f, 10.0f));
        var packets = new List<ParticleRenderPacket>();

        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);
        Assert.Equal(new Vector3(0.0f, 0.0f, 8.0f), packets[0].Position);

        instance.CameraOffsetOverride = null;
        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);
        Assert.Equal(new Vector3(0.0f, 0.0f, 9.5f), packets[0].Position);
    }

    [Fact]
    public void OwnerDriven_TheWorldNoLongerAdvancesTheInstance_TheOwnerDoes()
    {
        ParticleSystemComponent component = CreateAttachedComponent();
        ParticleEffectAsset asset = CreateAsset(flipX: 0.0f);
        asset.Emitters[0].GetOrAddModule<RateModule>().Rate = 15.0f;
        asset.Emitters[0].Duration = 10.0f;
        component.SetParticleEffectAsset(asset);
        component.OwnerDriven = true;

        component.Update(1.0f);
        Assert.Equal(0, component.RuntimeInstance!.AliveCount);
        Assert.Equal(0, component.LastEmittedCount);

        Assert.Equal(1, component.StepByOwner(15));
        Assert.Equal(1, component.RuntimeInstance.AliveCount);
        component.Update(5.0f);
        Assert.Equal(1, component.RuntimeInstance.AliveCount);

        Assert.Equal(3, component.UpdateByOwner(0.2f));
        Assert.Equal(4, component.RuntimeInstance.AliveCount);
    }

    [Fact]
    public void OwnerDriven_FalseKeepsTheWorldDrivenBehavior()
    {
        ParticleSystemComponent component = CreateAttachedComponent();
        ParticleEffectAsset asset = CreateAsset(flipX: 0.0f);
        asset.Emitters[0].GetOrAddModule<RateModule>().Rate = 1.0f;
        asset.Emitters[0].Duration = 10.0f;
        component.SetParticleEffectAsset(asset);

        component.Update(1.0f);

        Assert.False(component.OwnerDriven);
        Assert.Equal(1, component.LastEmittedCount);
    }

    [Fact]
    public void Serialization_AnEffectWithoutTheAdditionsIsWrittenWithoutTheirKeys()
    {
        var node = new JObject();

        ParticleEffectAssetJsonWriter.Save(CreateAsset(flipX: 0.0f), node);

        Assert.Null(node["seed"]);
        var emitter = (JObject)node["emitters"]![0]!;
        Assert.Null(emitter["flip"]);
        Assert.Null(emitter["renderer"]!["camera_offset"]);
    }

    [Fact]
    public void Serialization_TheAdditionsRoundTrip()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 0.25f);
        asset.Seed = 123456u;
        asset.Emitters[0].GetOrAddModule<FlipModule>().YProbability = 0.75f;
        asset.Emitters[0].FindModule<DrawModule>().CameraOffset = 0.125f;
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);

        var loaded = new ParticleEffectAsset();
        loaded.Load(node);

        Assert.Equal(123456u, loaded.Seed);
        Assert.Equal(0.25f, loaded.Emitters[0].GetOrAddModule<FlipModule>().XProbability);
        Assert.Equal(0.75f, loaded.Emitters[0].GetOrAddModule<FlipModule>().YProbability);
        Assert.Equal(0.125f, loaded.Emitters[0].FindModule<DrawModule>().CameraOffset);
        var again = new JObject();
        ParticleEffectAssetJsonWriter.Save(loaded, again);
        Assert.True(JToken.DeepEquals(node, again));
    }

    [Theory]
    [InlineData("SmokePuff_Minimal.particle")]
    [InlineData("SparkBurst_Additive.particle")]
    [InlineData("FireLoop_Minimal.particle")]
    public void Serialization_ExistingParticleFile_IsReadAndWrittenBackIdentically(string fileName)
    {
        string path = Path.Combine(FindRepositoryRoot(), "Projects", "SampleProject", "Particles", fileName);
        JObject original = JObject.Parse(File.ReadAllText(path));
        var asset = new ParticleEffectAsset();
        asset.Load(original);
        var written = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, written);

        // Nothing the file says changes, nothing of the additions appears, and a second pass writes the same text.
        // (The writer completes what a file leaves out, such as a missing flipbook: that is not new.)
        Assert.Equal(1u, asset.Seed);
        Assert.Null(written["seed"]);
        foreach (JToken emitter in (JArray)written["emitters"]!)
        {
            Assert.Null(emitter["flip"]);
            Assert.Null(emitter["renderer"]!["camera_offset"]);

            // Nor the keys of ADR-0356.
            Assert.Null(emitter["shape"]!["arc_degrees"]);
            Assert.Null(emitter["shape"]!["rotation_degrees"]);
            Assert.Null(emitter["shape"]!["direction_from_angle"]);
            Assert.Null(emitter["initial"]!["velocity_add"]);
            Assert.Null(emitter["initial"]!["uniform_size"]);
            Assert.Null(emitter["simulation"]!["damping"]);
        }

        AssertFileValuesKept(original, JObject.Parse(written.ToString()), "$");
        var reloaded = new ParticleEffectAsset();
        reloaded.Load(JObject.Parse(written.ToString()));
        var rewritten = new JObject();
        ParticleEffectAssetJsonWriter.Save(reloaded, rewritten);
        Assert.True(JToken.DeepEquals(JObject.Parse(written.ToString()), JObject.Parse(rewritten.ToString())));
    }

    [Fact]
    public void Serialization_FileWithTheShapeAndVelocityAdditions_IsReadAndWrittenBackIdentically()
    {
        const string text = """
            {
              "id": "6f1d3b64-6c1e-4d7e-9a6b-0b7a2f1c9d10",
              "name": "Dust Trail",
              "type": "ParticleEffectAsset",
              "version": 2,
              "schema_version": 2,
              "emitters": [
                {
                  "name": "Dust",
                  "enabled": true,
                  "duration": 1.0,
                  "looping": false,
                  "start_delay": 0.0,
                  "max_particles": 64,
                  "emission": { "rate_over_time": 15.0, "bursts": [] },
                  "shape": {
                    "shape_type": "Circle",
                    "size": { "x": 1.0, "y": 1.0, "z": 1.0 },
                    "radius": 0.0,
                    "angle_degrees": 25.0,
                    "emit_from_shell": false,
                    "arc_degrees": 140.0,
                    "rotation_degrees": { "x": 90.0, "y": 0.0, "z": 0.0 },
                    "direction_from_angle": true
                  },
                  "initial": {
                    "lifetime": { "min": 0.5, "max": 0.8 },
                    "speed": { "min": 0.5, "max": 1.0 },
                    "rotation": { "min": 0.0, "max": 0.0 },
                    "angular_velocity": { "min": 0.0, "max": 0.0 },
                    "size": { "min": { "x": 0.2, "y": 0.2 }, "max": { "x": 0.6, "y": 0.6 } },
                    "start_color": { "color_keys": [ { "time": 0.0, "color": { "r": 255, "g": 255, "b": 255, "a": 255 } } ], "alpha_keys": [] },
                    "velocity_add": { "min": { "x": 0.0, "y": 0.5, "z": 0.0 }, "max": { "x": 0.0, "y": 1.5, "z": 0.0 } },
                    "uniform_size": true
                  },
                  "simulation": {
                    "simulation_space": "World",
                    "gravity": { "x": 0.0, "y": -9.81, "z": 0.0 },
                    "gravity_scale": 0.0,
                    "drag": 0.0,
                    "size_over_lifetime": { "keys": [ { "time": 0.0, "value": 1.0 } ] },
                    "alpha_over_lifetime": { "keys": [ { "time": 0.0, "value": 1.0 } ] },
                    "velocity_over_lifetime": { "keys": [ { "time": 0.0, "value": 1.0 } ] },
                    "color_over_lifetime": { "color_keys": [ { "time": 0.0, "color": { "r": 255, "g": 255, "b": 255, "a": 255 } } ], "alpha_keys": [] },
                    "damping": { "x": 2.5, "y": 0.0, "z": 2.5 }
                  },
                  "renderer": {
                    "render_mode": "Billboard",
                    "texture_asset_id": "00000000-0000-0000-0000-000000000000",
                    "flipbook": { "columns": 1, "rows": 1, "frame_count": 1, "random_start_frame": false, "frames_per_second": 0.0, "frame_over_lifetime": { "keys": [ { "time": 0.0, "value": 0.0 } ] } },
                    "blend_mode": "Alpha",
                    "sort_mode": "None",
                    "depth_test": true,
                    "depth_write": false,
                    "render_queue": 3000,
                    "layer": 0,
                    "always_visible": false
                  }
                }
              ]
            }
            """;
        JObject original = JObject.Parse(text);
        var asset = new ParticleEffectAsset();
        asset.Load(original);

        ParticleEmitterDefinition emitter = asset.Emitters[0];
        Assert.Equal(140.0f, emitter.GetOrAddModule<ShapeModule>().ArcDegrees);
        Assert.Equal(new Vector3(90.0f, 0.0f, 0.0f), emitter.GetOrAddModule<ShapeModule>().RotationDegrees);
        Assert.True(emitter.GetOrAddModule<ShapeModule>().DirectionFromAngle);
        Assert.Equal(new Vector3Range(new Vector3(0.0f, 0.5f, 0.0f), new Vector3(0.0f, 1.5f, 0.0f)), emitter.GetOrAddModule<AddVelocityModule>().Velocity);
        Assert.True(emitter.FindModule<ParticleModule>().UniformSize);
        Assert.Equal(new Vector3(2.5f, 0.0f, 2.5f), emitter.GetOrAddModule<DampingModule>().Damping);
        Assert.Empty(asset.Validate());

        var written = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, written);
        AssertFileValuesKept(original, JObject.Parse(written.ToString()), "$");
        foreach (string key in new[] { "arc_degrees", "rotation_degrees", "direction_from_angle" })
        {
            Assert.NotNull(written["emitters"]![0]!["shape"]![key]);
        }

        Assert.NotNull(written["emitters"]![0]!["initial"]!["velocity_add"]);
        Assert.NotNull(written["emitters"]![0]!["initial"]!["uniform_size"]);
        Assert.NotNull(written["emitters"]![0]!["simulation"]!["damping"]);
        var reloaded = new ParticleEffectAsset();
        reloaded.Load(JObject.Parse(written.ToString()));
        var rewritten = new JObject();
        ParticleEffectAssetJsonWriter.Save(reloaded, rewritten);
        Assert.True(JToken.DeepEquals(JObject.Parse(written.ToString()), JObject.Parse(rewritten.ToString())));
    }

    [Fact]
    public void Step_UsingTheShapeAndVelocityAdditions_AllocatesNothing()
    {
        var definition = new ParticleEmitterDefinition { Modules = { new RateModule() }, Looping = true, Duration = 2.0f, MaxParticles = 128 };
        definition.GetOrAddModule<RateModule>().Rate = 30.0f;
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.2f, CountMin = 1, CountMax = 3 });
        definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        definition.GetOrAddModule<ShapeModule>().Radius = 0.0f;
        definition.GetOrAddModule<ShapeModule>().ArcDegrees = 140.0f;
        definition.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(90.0f, 20.0f, 0.0f);
        definition.GetOrAddModule<ShapeModule>().DirectionFromAngle = true;
        definition.FindModule<ParticleModule>().Lifetime = new FloatRange(0.3f, 0.5f);
        definition.FindModule<ParticleModule>().Speed = new FloatRange(0.5f, 1.0f);
        definition.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.2f, 0.2f), new Vector2(0.6f, 0.6f));
        definition.FindModule<ParticleModule>().UniformSize = true;
        definition.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(0.0f, 0.5f, 0.0f), new Vector3(0.0f, 1.5f, 0.0f));
        definition.SimulationSpace = ParticleSimulationSpace.World;
        definition.GetOrAddModule<DampingModule>().Damping = new Vector3(2.5f, 0.0f, 2.5f);
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(definition);
        var instance = new ParticleRuntimeInstance(asset, 5u)
        {
            WorldMatrix = Matrix.CreateScale(2.0f) * Matrix.CreateRotationY(0.7f) * Matrix.CreateTranslation(1.0f, 2.0f, 3.0f),
        };
        instance.Play();

        // The first steps compile the code of every path (births, deaths, bursts); the 100 steps measured then allocate nothing.
        for (int step = 0; step < 40; step++)
        {
            instance.Step(15);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            instance.Step(15);
        }

        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, after - before);
        Assert.True(instance.AliveCount > 0);
    }

    private static void AssertFileValuesKept(JToken fromFile, JToken written, string path)
    {
        if (fromFile is JObject fileObject)
        {
            foreach (JProperty property in fileObject.Properties())
            {
                if (path == "$" && (property.Name == "version" || property.Name == "schema_version"))
                {
                    continue;
                }

                JToken? counterpart = written[property.Name];
                Assert.True(counterpart != null, $"{path}.{property.Name} is missing from the rewrite.");
                AssertFileValuesKept(property.Value, counterpart!, $"{path}.{property.Name}");
            }

            return;
        }

        if (fromFile is JArray fileArray)
        {
            Assert.Equal(fileArray.Count, ((JArray)written).Count);
            for (int index = 0; index < fileArray.Count; index++)
            {
                AssertFileValuesKept(fileArray[index], written[index]!, $"{path}[{index}]");
            }

            return;
        }

        var fileValue = (JValue)fromFile;
        var writtenValue = (JValue)written;
        if (fileValue.Type is JTokenType.Float or JTokenType.Integer)
        {
            Assert.True(
                Math.Abs(Convert.ToDouble(fileValue.Value) - Convert.ToDouble(writtenValue.Value)) < 1e-6,
                $"{path} changed from {fileValue} to {writtenValue}.");
            return;
        }

        Assert.Equal(fileValue.Value, writtenValue.Value);
    }

    [Fact]
    public void Validate_ReportsFlipProbabilitiesOutsideZeroToOneAndANonFiniteCameraOffset()
    {
        ParticleEffectAsset asset = CreateAsset(flipX: 0.0f);
        Assert.Empty(asset.Validate());

        asset.Emitters[0].GetOrAddModule<FlipModule>().XProbability = 1.5f;
        asset.Emitters[0].GetOrAddModule<FlipModule>().YProbability = float.NaN;
        asset.Emitters[0].FindModule<DrawModule>().CameraOffset = float.PositiveInfinity;

        IReadOnlyList<string> errors = asset.Validate();

        Assert.Contains(errors, error => error.Contains("flip X probability"));
        Assert.Contains(errors, error => error.Contains("flip Y probability"));
        Assert.Contains(errors, error => error.Contains("camera offset"));
    }

    private static void PlaceFirstParticle(ParticleRuntimeInstance instance, Vector3 position)
    {
        ParticleEmitterRuntime emitter = instance.Emitters[0];
        emitter.GetParticle(emitter.AliveParticleIndices[0]).Position = position;
    }

    private static List<Vector3> Run(uint seed, float flipX)
    {
        ParticleEffectAsset asset = CreateAsset(flipX);
        var instance = new ParticleRuntimeInstance(asset, seed);
        instance.Emit(8);
        var positions = new List<Vector3>();
        ParticleEmitterRuntime emitter = instance.Emitters[0];
        for (int index = 0; index < emitter.AliveCount; index++)
        {
            positions.Add(emitter.Particles[emitter.AliveParticleIndices[index]].Position);
        }

        return positions;
    }

    private static ParticleSystemComponent CreateAttachedComponent()
    {
        var world = new World();
        var entity = new Entity();
        var component = new ParticleSystemComponent();
        entity.RootComponent = component;
        ManualEntityEntry.Enter(entity, world);
        return component;
    }

    private static ParticleEffectAsset CreateAsset(float flipX)
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Duration = 10.0f,
            MaxParticles = 256,
        };

        emitter.GetOrAddModule<RateModule>().Rate = 0.0f;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().Radius = 1.0f;
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(5.0f, 10.0f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        emitter.GetOrAddModule<FlipModule>().XProbability = flipX;
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate CasaEngineMonogame repository root.");
    }
}
