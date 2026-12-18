using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Tests.Scene;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Particles;

public sealed class ParticleContactSampleTests(ITestOutputHelper output)
{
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
        var second = Play();
        Assert.Equal(first, second);

        Snapshot[] events = first.Where(step => step.ChildCount != 0).ToArray();
        Assert.Equal(3, events.Length);
        Assert.All(events, step => Assert.Equal(8, step.ChildCount));
        Snapshot birth = first.First(step => step.ParentAlive);
        Assert.Equal(birth, events[0]);
        // Variable updates already move the parent during its birth step.
        Assert.Equal(cadence == 0 ? spawnPoint : birth.Position, birth.ChildPosition);
        float height = fixture.Emitters[0].Collision!.GroundHeight;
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
