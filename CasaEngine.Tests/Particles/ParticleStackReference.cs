using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// The playback of a <c>.particle</c> document as one 64-bit FNV-1a hash of the raw bits of the living particles and their order,
/// the random state, the bounds and the draw packets after every step, by elapsed time, by whole steps and with the emission
/// rotations an effect gives. Like <see cref="ParticlePlaybackIdentityTests"/>, the hashes are tied to x64 and .NET 9.
/// </summary>
internal sealed class ParticleStackReference
{
    public static readonly Guid ModelId = Guid.Parse("7c1a4b0e-7c1a-4b0e-9a55-0d6b3a2f9c11");

    public const ulong Refused = 0UL;

    private const int Frames = 48;

    private readonly List<ParticleRenderPacket> _packets = new();
    private readonly ParticleExplicitQuadBuffer _quads = new();
    private ulong _hash;

    /// <summary>Gives the emitters that draw a model their resources, for a run that has a graphics device.</summary>
    public Action<ParticleRuntimeInstance> PrepareMeshes { get; set; }

    /// <summary>The number of living particles seen, to tell a case that plays nothing.</summary>
    public long Observations { get; private set; }

    /// <summary>Why the last refused document was refused.</summary>
    public string LastError { get; private set; }

    /// <summary>The hash of a document, or <see cref="Refused"/> when the reader or the runtime does not accept it.</summary>
    public ulong Play(string json)
    {
        _hash = 14695981039346656037UL;
        var asset = new ParticleEffectAsset();
        try
        {
            asset.Load(JObject.Parse(json));
            for (int mode = 0; mode < 3; mode++)
            {
                Play(asset, mode);
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException or FormatException)
        {
            LastError = exception.Message;
            return Refused;
        }

        return _hash;
    }

    private void Play(ParticleEffectAsset asset, int mode)
    {
        var instance = new ParticleRuntimeInstance(asset, 20270101u);
        PrepareMeshes?.Invoke(instance);
        if (mode == 2)
        {
            foreach (ParticleEmitterRuntime emitter in instance.Emitters)
            {
                emitter.WorldEmissionRotation = Quaternion.CreateFromYawPitchRoll(0.4f, 0.9f, -0.2f);
                emitter.WorldInitialVelocityRotation = Quaternion.CreateFromYawPitchRoll(-1.1f, 0.2f, 0.5f);
            }
        }

        var view = new ParticleView(new Vector3(2f, 3f, 7f), Quaternion.CreateFromYawPitchRoll(0.3f, -0.35f, 0.1f), false);
        instance.Play();
        for (int frame = 0; frame < Frames; frame++)
        {
            instance.WorldMatrix = Matrix.CreateScale(1.5f) * Matrix.CreateFromYawPitchRoll(0.7f + frame * 0.01f, -0.4f, 0.3f)
                * Matrix.CreateTranslation(3f + frame * 0.03f, -0.1f, 5f - frame * 0.02f);
            if (mode == 1)
            {
                instance.Step(30);
            }
            else
            {
                instance.Update((frame % 3) switch { 0 => 1f / 60f, 1 => 1f / 30f, _ => 0.05f });
            }

            Mix(instance);
            if (frame % 4 == 3)
            {
                MixPackets(instance, in view);
            }
        }
    }

    private void Mix(ParticleRuntimeInstance instance)
    {
        Mix(instance.HasBounds ? 1 : 0);
        Mix(instance.Bounds);
        Mix((int)instance.RejectedSubEmitterBirthCount);
        foreach (ParticleEmitterRuntime emitter in instance.Emitters)
        {
            Mix(emitter.AliveCount);
            Mix(emitter.RandomState);
            Mix((emitter.HasBounds ? 1 : 0) | (emitter.AlwaysVisible ? 2 : 0));
            Mix(emitter.LocalBounds);
            Mix(emitter.WorldBounds);
            ReadOnlySpan<int> alive = emitter.AliveParticleIndices;
            ParticleMeshState[] meshStates = emitter.MeshStates;
            ParticleHeading[] headings = emitter.Headings;
            for (int slot = 0; slot < alive.Length; slot++)
            {
                int index = alive[slot];
                Mix(index);
                Mix(in emitter.Particles[index]);
                if (meshStates != null)
                {
                    Mix(meshStates[index].Spin);
                    Mix(meshStates[index].AngularVelocity);
                }

                if (headings != null)
                {
                    Mix(headings[index].Velocity);
                    Mix(headings[index].Direction);
                }

                Observations++;
            }
        }
    }

    private void Mix(in Particle particle)
    {
        Mix(particle.Age);
        Mix(particle.Lifetime);
        Mix(particle.Position);
        Mix(particle.InitialVelocity);
        Mix(particle.Velocity);
        Mix(particle.StartSize);
        Mix(particle.Size);
        Mix(particle.Rotation);
        Mix(particle.AngularVelocity);
        Mix(particle.StartColor.PackedValue);
        Mix(particle.Color.PackedValue);
        Mix(particle.Alpha);
        Mix(particle.ColorIntensity);
        Mix(particle.FlipbookStartFrame);
        Mix(particle.FlipbookFrame);
        Mix(particle.FlipbookRow);
        Mix((particle.FlipX ? 1 : 0) | (particle.FlipY ? 2 : 0) | (particle.Grounded ? 4 : 0));
        Mix(particle.AgeSteps);
        Mix(particle.LifeSteps);
        Mix(particle.MeshYawDegrees);
        Mix(particle.WorldMeshOrientation);
        Mix(particle.GroundContactCount);
        Mix(particle.PendingGroundImpactVelocity ?? new Vector3(float.MinValue));
    }

    private void MixPackets(ParticleRuntimeInstance instance, in ParticleView view)
    {
        foreach (ParticleEmitterRuntime emitter in instance.Emitters)
        {
            if (emitter.Definition.FindModule<DrawModule>().RenderMode == ParticleRenderMode.Mesh && emitter.MeshResources == null)
            {
                return;
            }
        }

        _quads.Clear();
        ParticleRenderPacketExtractor.Extract(instance, in view, new Color(220, 180, 250, 200), new Vector3(1.25f, 0.75f, 2f), _packets, _quads);
        Mix(_packets.Count);
        for (int index = 0; index < _packets.Count; index++)
        {
            ParticleRenderPacket packet = _packets[index];
            Mix(packet.MeshOrientation);
            Mix(packet.Position);
            Mix(packet.Size);
            Mix(packet.BillboardPivot);
            Mix(packet.Rotation);
            Mix(packet.Color.PackedValue);
            Mix(packet.Alpha);
            Mix(packet.ColorScale);
            Span<byte> id = stackalloc byte[16];
            packet.TextureAssetId.TryWriteBytes(id);
            for (int i = 0; i < id.Length; i++)
            {
                Mix((int)id[i]);
            }

            Mix(packet.FlipbookColumns);
            Mix(packet.FlipbookRows);
            Mix(packet.FlipbookFrameIndex);
            Mix((packet.FlipX ? 1 : 0) | (packet.FlipY ? 2 : 0) | (packet.DepthTest ? 4 : 0) | (packet.DepthWrite ? 8 : 0)
                | (packet.KeepsFallbackTexture ? 16 : 0) | (packet.WrapsTextureAlong ? 32 : 0));
            Mix((int)packet.BlendMode);
            Mix((int)packet.SortMode);
            Mix((int)packet.RenderMode);
            Mix(packet.RenderQueue);
            Mix(packet.Layer);
            Mix(packet.EmitterIndex);
            Mix(packet.ParticleIndex);
            Mix(packet.DistanceToCameraSquared);
            if (packet.ExplicitQuadIndex < 0)
            {
                continue;
            }

            for (int quad = 0; quad < packet.QuadCount; quad++)
            {
                ReadOnlySpan<VertexPositionColorTexture> vertices = _quads.Get(packet.ExplicitQuadIndex + quad);
                for (int corner = 0; corner < vertices.Length; corner++)
                {
                    Mix(vertices[corner].Position);
                    Mix(vertices[corner].Color.PackedValue);
                    Mix(vertices[corner].TextureCoordinate);
                }
            }
        }
    }

    private void Mix(BoundingBox box)
    {
        Mix(box.Min);
        Mix(box.Max);
    }

    private void Mix(Quaternion value)
    {
        Mix(value.X);
        Mix(value.Y);
        Mix(value.Z);
        Mix(value.W);
    }

    private void Mix(Vector3 value)
    {
        Mix(value.X);
        Mix(value.Y);
        Mix(value.Z);
    }

    private void Mix(Vector2 value)
    {
        Mix(value.X);
        Mix(value.Y);
    }

    private void Mix(float value) => Mix(BitConverter.SingleToUInt32Bits(value));

    private void Mix(int value) => Mix((uint)value);

    private void Mix(uint value) => _hash = (_hash ^ value) * 1099511628211UL;
}
