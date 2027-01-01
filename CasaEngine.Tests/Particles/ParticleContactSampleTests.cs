using CasaEngine.EditorServices.Particles;
using System.Security.Cryptography;
using System.Text;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using CasaEngine.Tests.Scene;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Particles;

public sealed class ParticleContactSampleTests(ITestOutputHelper output)
{
    [Fact]
    public void BillboardPivotSampleAnchorsBothNewbornQuadsToTheirContactMarkers()
    {
        var centered = Contact("BillboardPivotCentered", -1.05f);
        var bottom = Contact("BillboardPivotBottom", 1.05f);
        Assert.Equal(centered.Step, bottom.Step);
        Assert.Equal(Vector2.Zero, centered.Pivot);
        Assert.Equal(new Vector2(0f, -0.5f), bottom.Pivot);

        static (int Step, Vector2 Pivot) Contact(string asset, float x)
        {
            var instance = new ParticleRuntimeInstance(Load(asset)) { WorldMatrix = Matrix.CreateTranslation(x, 0.45f, 1.1f) };
            instance.Play();
            for (int step = 1; step <= 15; step++)
            {
                instance.Step(15);
                var quads = instance.Emitters[1];
                var markers = instance.Emitters[2];
                if (quads.AliveCount == 0)
                {
                    Assert.Equal(0, markers.AliveCount);
                    continue;
                }

                ref Particle quad = ref quads.GetParticle(Assert.Single(quads.AliveParticleIndices.ToArray()));
                ref Particle marker = ref markers.GetParticle(Assert.Single(markers.AliveParticleIndices.ToArray()));
                Assert.Equal(0, quad.AgeSteps);
                Assert.Equal(0, marker.AgeSteps);
                Assert.Equal(new Vector3(x, -0.45f, 1.1f), quad.Position);
                Assert.Equal(quad.Position, marker.Position);
                Assert.Equal(0, instance.Emitters[0].AliveCount);
                return (step, quads.Definition.FindModule<DrawModule>().BillboardPivot);
            }
            throw new InvalidOperationException($"No contact in the first second of {asset}.");
        }
    }

    [Fact]
    public void BillboardPivotKeepsLegacySampleBytes()
    {
        (string Name, string Saved, string WithEditorIds)[] samples =
        [
            ("LegacyStar", "BD1B66BF3ED53FFD8243C5420226D9E3F513A0173A12D76B1CF715BAA6E5AA04", "0EBCC681901AFE97189D6DAB59DD2461B22BF48991874038B52B844AA58DB63A"),
            ("CasingContacts", "68E30F758F49456A0A719FB20D2F7CFD171933D56A0EF6853136988BFD94D467", "68E30F758F49456A0A719FB20D2F7CFD171933D56A0EF6853136988BFD94D467"),
            ("WeakBounceExplicit", "698C9EC5259E95094F178D3D3C59CAE30D2A2F2929201053769DCADC6725A493", "698C9EC5259E95094F178D3D3C59CAE30D2A2F2929201053769DCADC6725A493"),
        ];
        foreach (var (name, saved, withEditorIds) in samples)
        {
            var asset = Load(name);
            foreach (bool preserveEditorIds in new[] { false, true })
            {
                var node = new JObject();
                ParticleEffectAssetJsonWriter.Save(asset, node, preserveEditorIds);
                Assert.Equal(preserveEditorIds ? withEditorIds : saved,
                    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(node.ToString(Newtonsoft.Json.Formatting.None)))));
            }
        }
    }

    [Fact]
    public void AutomaticGroundRestKeepsTheLegacyTraceAndSampleBytes()
    {
        var definition = Load("CasingContacts").Emitters[0];
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(1, -1, 0));
        new ParticleEmitterSettings(definition).Gravity = new Vector3(0, -4, 0);
        definition.FindModule<GroundModule>().GroundHeight = 0;
        definition.FindModule<GroundModule>().Restitution = 0.25f;
        definition.FindModule<GroundModule>().TangentialRetention = 1;
        definition.FindModule<GroundModule>().JitterX = new DiscreteFloatRange(-0.25f, 0.25f, 3);
        // Captured on bd9c7e853 with the same emitter, encoding and serializer options.
        string[] expectedTrace =
        [
            "3E800000,00000000,00000000 3F800000,00000000,00000000 True E507B49C Birth:0:00000000,3EE00000,00000000;Contact:1:3E600000,00000000,00000000",
            "3F000000,00000000,00000000 3F800000,00000000,00000000 True E507B49C ",
            "3F400000,00000000,00000000 3F800000,00000000,00000000 True E507B49C ",
        ];

        foreach (bool stepped in new[] { false, true })
        {
            var captured = new ParticleEventBuffer(1);
            var emitter = new ParticleEmitterRuntime(definition, 123u)
            {
                WorldMatrix = Matrix.CreateTranslation(0, 0.4375f, 0),
                CapturedEvents = captured,
            };
            Assert.Equal(1, emitter.Emit(1));
            for (int step = 1; step <= 3; step++)
            {
                if (stepped)
                {
                    emitter.Step(4);
                }
                else
                {
                    emitter.Update(0.25f);
                }

                ref Particle particle = ref emitter.GetParticle(Assert.Single(emitter.AliveParticleIndices.ToArray()));
                string events = string.Join(";", captured.Events.ToArray().Select(e => $"{e.Kind}:{e.ContactOrdinal}:{Bits(e.Position)}"));
                Assert.Equal(expectedTrace[step - 1],
                    $"{Bits(particle.Position)} {Bits(particle.Velocity)} {particle.Grounded} {emitter.RandomState:X8} {events}");
                captured.Clear();
            }
        }

        (string Name, string Sha256)[] expectedSamples =
        [
            ("CasingContacts", "68E30F758F49456A0A719FB20D2F7CFD171933D56A0EF6853136988BFD94D467"),
            ("DirectionStrip1", "BB4F95F75FC0DDD66FDA61D2104CD5113966264D141E9A17DC36082BAA7B5B74"),
            ("DirectionStrip2", "9E2971CFF82DEF04FB3FC583F7C62FF5E5597712DB8EAB26486F3E948F8B1BC9"),
            ("LegacyStar", "BD1B66BF3ED53FFD8243C5420226D9E3F513A0173A12D76B1CF715BAA6E5AA04"),
            ("PreviewSparks", "5D661D406C556F7D59A8C0A396B513EA33B99069D8586D17B612C5B5CDC38A47"),
            ("ProjectedDust", "C0459D5CA0C03A50DAFB0EEFD266B1A707DC11E637A952319D067CCF1AAE0AA5"),
            ("SpawnFrameSpark", "DBEE80D657C880AED7F641FEDBFC8CAFD903797E426FF52DE090301F4BFFB259"),
        ];
        foreach (var (name, sha256) in expectedSamples)
        {
            var node = new JObject();
            ParticleEffectAssetJsonWriter.Save(Load(name), node);
            Assert.Equal(sha256,
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(node.ToString(Newtonsoft.Json.Formatting.None)))));
        }

        static string Bits(Vector3 v) =>
            $"{BitConverter.SingleToInt32Bits(v.X):X8},{BitConverter.SingleToInt32Bits(v.Y):X8},{BitConverter.SingleToInt32Bits(v.Z):X8}";
    }

    [Theory]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(0)]
    public void TheCasingReplaysItsBirthAndBothContactsOnEachClock(int cadence)
    {
        var fixture = Load("CasingContacts");
        var spawnPoint = new Vector3(-0.4f, 0.9f, 0.25f);
        var runtime = new ParticleRuntimeInstance(fixture)
        {
            WorldMatrix = Matrix.CreateTranslation(spawnPoint),
        };
        var first = Play();
        fixture.Emitters[1].FindModule<DrawModule>().BillboardPivot = new Vector2(0.25f, -0.5f);
        var second = Play();
        Assert.Equal(first, second);

        Snapshot[] events = first.Where(step => step.ChildCount != 0).ToArray();
        Assert.Equal(3, events.Length);
        Assert.All(events, step => Assert.Equal(8, step.ChildCount));
        Snapshot birth = first.First(step => step.ParentAlive);
        Assert.Equal(birth, events[0]);
        // Variable updates already move the parent during its birth step.
        Assert.Equal(cadence == 0 ? spawnPoint : birth.Position, birth.ChildPosition);
        float height = fixture.Emitters[0].FindModule<GroundModule>().GroundHeight;
        Assert.Equal(height, events[1].ChildPosition.Y);
        Assert.Equal(height, events[2].ChildPosition.Y);
        Assert.True(events[1].Position.Y >= height);
        Assert.True(events[1].Velocity.Y > 0);
        Assert.True(events[1].ParentAlive);
        Assert.False(events[2].ParentAlive);
        Assert.Equal(0, runtime.RejectedSubEmitterBirthCount);
        output.WriteLine($"Clock {cadence}: {string.Join(" | ", events.Select(step => FormattableString.Invariant(
            $"t={step.Time:F4} sparks={step.ChildCount} at {step.ChildPosition}, parent={step.ParentAlive}, p={step.Position}, v={step.Velocity}, yaw={step.Yaw}")))}");

        Snapshot[] Play()
        {
            runtime.Restart();
            var source = runtime.Emitters[0];
            var target = runtime.Emitters[1];
            float[] deltas = [0.010f, 0.028f, 0.019f, 0.036f];
            double elapsed = 0;
            var result = new List<Snapshot>();
            for (int step = 0; elapsed < 2; step++)
            {
                if (cadence == 0)
                {
                    float dt = deltas[step % deltas.Length];
                    runtime.Update(dt);
                    elapsed += dt;
                }
                else
                {
                    runtime.Step(cadence);
                    elapsed = (step + 1d) / cadence;
                }

                int children = 0;
                Vector3 point = default;
                foreach (int i in target.AliveParticleIndices)
                {
                    ref Particle child = ref target.GetParticle(i);
                    if (child.Age != 0)
                    {
                        continue;
                    }
                    if (children > 0)
                    {
                        Assert.Equal(point, child.Position);
                    }
                    children++;
                    point = child.Position;
                }
                bool alive = source.AliveCount != 0;
                Particle parent = alive ? source.GetParticle(source.AliveParticleIndices[0]) : default;
                result.Add(new Snapshot(elapsed, children, point, alive, parent.Position, parent.Velocity, parent.MeshYawDegrees));
            }
            return result.ToArray();
        }
    }

    [Theory]
    [InlineData(15, 2)]
    [InlineData(60, 6)]
    public void WeakBounceSampleShowsOneAutomaticAndTwoExplicitContacts(int cadence, int firstContact)
    {
        string project = Path.Combine(LegacyCameraEntityDataTests.FindRepositoryRoot(), "Projects", "SkinnedAnimationSample");
        JToken catalogue = JObject.Parse(File.ReadAllText(Path.Combine(project, "AssetInfos.json")))["asset_infos"]!;
        JToken effectEntry = Assert.Single(catalogue, entry => (string)entry["name"]! == "ParticleRestSpeed");
        JToken[] elements = ReadAsset(effectEntry)["elements"]!.ToArray();
        Assert.Equal(2, elements.Length);

        for (int index = 0; index < elements.Length; index++)
        {
            bool explicitSpeed = index == 1;
            JToken element = elements[index];
            JToken entry = Assert.Single(catalogue, asset => (string)asset["id"]! == (string)element["particle"]!);
            var fixture = new ParticleEffectAsset();
            fixture.Load(ReadAsset(entry));
            Assert.Empty(fixture.Validate());
            Assert.Equal(explicitSpeed ? 0.05f : (float?)null, fixture.Emitters[0].FindModule<GroundModule>().RestSpeed);

            JToken position = element["anchor"]!["position"]!;
            var origin = new Vector3((float)position["x"]!, (float)position["y"]!, (float)position["z"]!);
            var runtime = new ParticleRuntimeInstance(fixture) { WorldMatrix = Matrix.CreateTranslation(origin) };
            runtime.Play();
            runtime.Step(cadence);
            var parent = runtime.Emitters[0];
            var sparks = runtime.Emitters[1];
            Assert.Equal(1, parent.AliveCount);
            for (int age = 1; age <= firstContact + 3; age++)
            {
                runtime.Step(cadence);
                bool contact = age == firstContact || (explicitSpeed && age == firstContact + 1);
                Particle[] newborns = sparks.AliveParticleIndices.ToArray().Select(i => sparks.GetParticle(i))
                    .Where(p => p.AgeSteps == 0).ToArray();
                Assert.Equal(contact ? 8 : 0, newborns.Length);
                if (contact)
                {
                    Assert.All(newborns, p =>
                    {
                        Assert.Equal(0.02f, p.Position.Y);
                        Assert.Equal(newborns[0].Position, p.Position);
                    });
                }
                Assert.Equal(explicitSpeed && age > firstContact ? 0 : 1, parent.AliveCount);
                if (!explicitSpeed && age >= firstContact)
                {
                    Assert.True(parent.GetParticle(parent.AliveParticleIndices[0]).Grounded);
                }
            }
        }

        JObject ReadAsset(JToken entry) => JObject.Parse(File.ReadAllText(Path.Combine(project,
            ((string)entry["file_name"]!).Replace('\\', Path.DirectorySeparatorChar))));
    }

    [Fact]
    public void TheTwoStripsKeepTheirDistinctSeededYawWhenTheirEmitterMoves()
    {
        Particle first = SampleStrip("DirectionStrip1");
        Particle second = SampleStrip("DirectionStrip2");
        Assert.InRange(first.MeshYawDegrees, -25, -15);
        Assert.InRange(second.MeshYawDegrees, 55, 65);

        static Particle SampleStrip(string name)
        {
            var runtime = new ParticleRuntimeInstance(Load(name));
            var emitter = runtime.Emitters[0];
            runtime.Restart();
            runtime.Step(60);
            Particle atBirth = emitter.GetParticle(Assert.Single(emitter.AliveParticleIndices.ToArray()));
            runtime.WorldMatrix = Matrix.CreateRotationX(1) * Matrix.CreateTranslation(Vector3.One);
            runtime.Step(60);
            Particle afterMove = emitter.GetParticle(emitter.AliveParticleIndices[0]);
            Assert.Equal(atBirth.Position, afterMove.Position);
            Assert.Equal(atBirth.WorldMeshOrientation, afterMove.WorldMeshOrientation);
            Assert.Equal(Vector3.Up, Vector3.Transform(Vector3.Up, afterMove.WorldMeshOrientation));
            runtime.WorldMatrix = Matrix.Identity;
            runtime.Restart();
            runtime.Step(60);
            Assert.Equal(atBirth, emitter.GetParticle(emitter.AliveParticleIndices[0]));
            return atBirth;
        }
    }

    private static ParticleEffectAsset Load(string name)
    {
        string path = Path.Combine(LegacyCameraEntityDataTests.FindRepositoryRoot(), "Projects", "SkinnedAnimationSample", "Particles", name + ".particle");
        var asset = new ParticleEffectAsset();
        asset.Load(JObject.Parse(File.ReadAllText(path)));
        Assert.Empty(asset.Validate());
        return asset;
    }

    private readonly record struct Snapshot(double Time, int ChildCount, Vector3 ChildPosition, bool ParentAlive,
        Vector3 Position, Vector3 Velocity, float Yaw);
}
