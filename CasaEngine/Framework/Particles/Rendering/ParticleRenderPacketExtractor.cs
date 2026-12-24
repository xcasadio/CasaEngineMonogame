using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Rendering;

public static class ParticleRenderPacketExtractor
{
    /// <summary>The packets of an instance for a camera at <paramref name="cameraPosition"/> that is not turned.</summary>
    public static int Extract(ParticleRuntimeInstance runtimeInstance, Vector3 cameraPosition, Color colorTint, List<ParticleRenderPacket> destination)
        => Extract(runtimeInstance, cameraPosition, colorTint, Vector3.One, destination);

    /// <summary>As <see cref="Extract(ParticleRuntimeInstance, Vector3, Color, List{ParticleRenderPacket})"/>, each packet carrying <paramref name="colorScale"/> times the intensity of its particle (ADR-0397).</summary>
    /// <param name="cameraRotation">The orientation of the camera of the view, for the models that face it (ADR-0408); null when it is not turned.</param>
    internal static int Extract(ParticleRuntimeInstance runtimeInstance, Vector3 cameraPosition, Color colorTint, Vector3 colorScale, List<ParticleRenderPacket> destination, Quaternion? cameraRotation = null)
    {
        ArgumentNullException.ThrowIfNull(runtimeInstance);
        ArgumentNullException.ThrowIfNull(destination);

        destination.Clear();
        for (int emitterIndex = 0; emitterIndex < runtimeInstance.Emitters.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = runtimeInstance.Emitters[emitterIndex];
            ExtractEmitter(emitter, emitterIndex, emitter.AliveParticleIndices, emitter.Particles, emitter.MeshStates, emitter.Headings, runtimeInstance.WorldMatrix, cameraPosition, cameraRotation ?? Quaternion.Identity, colorTint, colorScale, runtimeInstance.CameraOffsetOverride, destination);
        }

        return destination.Count;
    }

    /// <summary>
    /// Extracts the particles kept in <paramref name="snapshot"/> instead of the living ones of the instance, placed by
    /// <paramref name="worldMatrix"/> instead of the matrix of the instance, which is not written (ADR-0378). The emitters, their
    /// definitions and the camera offset are the instance's; the packets come out in the same order as <see cref="Extract(ParticleRuntimeInstance, Vector3, Color, List{ParticleRenderPacket})"/>.
    /// </summary>
    internal static int Extract(ParticleRuntimeInstance runtimeInstance, ParticleRenderSnapshot snapshot, Matrix worldMatrix, Vector3 cameraPosition, Color colorTint, Vector3 colorScale, List<ParticleRenderPacket> destination, Quaternion? cameraRotation = null)
    {
        ArgumentNullException.ThrowIfNull(runtimeInstance);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(destination);

        destination.Clear();
        for (int emitterIndex = 0; emitterIndex < runtimeInstance.Emitters.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = runtimeInstance.Emitters[emitterIndex];
            ExtractEmitter(emitter, emitterIndex, snapshot.AliveParticleIndices(emitterIndex), snapshot.Particles(emitterIndex), snapshot.MeshStates(emitterIndex), snapshot.Headings(emitterIndex), worldMatrix, cameraPosition, cameraRotation ?? Quaternion.Identity, colorTint, colorScale, runtimeInstance.CameraOffsetOverride, destination);
        }

        return destination.Count;
    }

    private static void ExtractEmitter(ParticleEmitterRuntime emitter, int emitterIndex, ReadOnlySpan<int> aliveParticleIndices, Particle[] particles, ParticleMeshState[] meshStates, ParticleHeading[] headings, Matrix worldMatrix, Vector3 cameraPosition, Quaternion cameraRotation, Color colorTint, Vector3 colorScale, float? cameraOffsetOverride, List<ParticleRenderPacket> destination)
    {
        bool localSpace = emitter.Definition.Simulation.SimulationSpace == ParticleSimulationSpace.Local;
        ParticleRendererModule renderer = emitter.Definition.Renderer;
        bool mesh = renderer.RenderMode == ParticleRenderMode.Mesh;
        if (mesh && aliveParticleIndices.Length != 0 && emitter.MeshResources == null)
        {
            throw new InvalidOperationException($"Emitter '{emitter.Definition.Name}': static model {renderer.ModelAssetId} was not prepared for rendering.");
        }
        Quaternion emitterRotation = mesh && localSpace ? ParticleMeshResources.EmitterOrientation(worldMatrix) : Quaternion.Identity;
        for (int aliveIndex = 0; aliveIndex < aliveParticleIndices.Length; aliveIndex++)
        {
            int particleIndex = aliveParticleIndices[aliveIndex];
            Particle particle = particles[particleIndex];
            if (!particle.IsAlive)
            {
                continue;
            }

            // Local-space particles are stored relative to the instance: the drawn position, the distance to the eye and the
            // camera offset all use the world position (the renderer draws with an identity world).
            Vector3 position = localSpace ? Vector3.Transform(particle.Position, worldMatrix) : particle.Position;
            Vector3 cameraDelta = position - cameraPosition;
            float cameraOffset = cameraOffsetOverride ?? renderer.CameraOffset;
            var flipbook = renderer.Flipbook;
            destination.Add(new ParticleRenderPacket
            {
                MeshResources = emitter.MeshResources,
                MeshOrientation = mesh
                    ? meshStates != null ? ParticleMeshMotion.GetOrientation(in meshStates[particleIndex], in particle, renderer.MeshAlignment, localSpace, emitterRotation,
                        headings?[particleIndex].GetWorldDirection(localSpace, worldMatrix) ?? default, cameraRotation)
                    : (localSpace ? Quaternion.Concatenate(ParticleMeshResources.Yaw(particle.MeshYawDegrees), emitterRotation) : particle.WorldMeshOrientation)
                    : default,
                Position = cameraOffset == 0.0f ? position : MoveTowardCamera(position, cameraDelta, cameraOffset),
                Size = particle.Size,
                BillboardPivot = renderer.BillboardPivot,
                Rotation = particle.Rotation,
                Color = ApplyTint(particle.Color, particle.Alpha, colorTint),
                Alpha = particle.Alpha * (colorTint.A / 255.0f),
                ColorScale = particle.ColorIntensity * colorScale,
                TextureAssetId = emitter.Definition.Renderer.TextureAssetId,
                FlipbookColumns = flipbook?.Columns ?? 1,
                FlipbookRows = flipbook?.Rows ?? 1,
                FlipbookFrameIndex = particle.FlipbookFrame,
                FlipX = particle.FlipX,
                FlipY = particle.FlipY,
                BlendMode = emitter.Definition.Renderer.BlendMode,
                SortMode = emitter.Definition.Renderer.SortMode,
                RenderMode = emitter.Definition.Renderer.RenderMode,
                DepthTest = emitter.Definition.Renderer.DepthTest,
                DepthWrite = emitter.Definition.Renderer.DepthWrite,
                RenderQueue = emitter.Definition.Renderer.RenderQueue,
                Layer = emitter.Definition.Renderer.Layer,
                EmitterIndex = emitterIndex,
                ParticleIndex = particleIndex,
                DistanceToCameraSquared = cameraDelta.LengthSquared(),
            });
        }
    }

    /// <summary>The position moved by <paramref name="offset"/> along the line to the eye (a negative offset moves it away). A particle at the eye does not move.</summary>
    private static Vector3 MoveTowardCamera(Vector3 position, Vector3 cameraDelta, float offset)
    {
        float distanceSquared = cameraDelta.LengthSquared();
        if (distanceSquared <= 0.000001f)
        {
            return position;
        }

        return position - cameraDelta * (offset / MathF.Sqrt(distanceSquared));
    }

    private static Color ApplyTint(Color particleColor, float particleAlpha, Color colorTint)
    {
        float alpha = MathHelper.Clamp(particleAlpha * (colorTint.A / 255.0f), 0.0f, 1.0f);
        return new Color(
            (byte)(particleColor.R * colorTint.R / 255),
            (byte)(particleColor.G * colorTint.G / 255),
            (byte)(particleColor.B * colorTint.B / 255),
            (byte)(alpha * 255.0f));
    }
}